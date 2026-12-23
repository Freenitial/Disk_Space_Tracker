using System.Globalization;
using System.Security;
using DiskSpaceTracker.Helpers;
using Microsoft.Win32;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Reads the 64-bit registry. A path is walked one match at a time, up to the first that fits: only the
/// levels with a wildcard are listed, the parts between them are opened directly (which asks for no
/// right on the keys above). A key that cannot be opened is skipped like a missing one.
/// </summary>
public sealed class RegistryConditionService : IRegistryConditionService
{
    private static readonly Dictionary<string, RegistryHive> Hives = new(StringComparer.OrdinalIgnoreCase)
    {
        ["HKLM"] = RegistryHive.LocalMachine,
        ["HKEY_LOCAL_MACHINE"] = RegistryHive.LocalMachine,
        ["HKCU"] = RegistryHive.CurrentUser,
        ["HKEY_CURRENT_USER"] = RegistryHive.CurrentUser,
        ["HKCR"] = RegistryHive.ClassesRoot,
        ["HKEY_CLASSES_ROOT"] = RegistryHive.ClassesRoot,
        ["HKU"] = RegistryHive.Users,
        ["HKEY_USERS"] = RegistryHive.Users,
        ["HKCC"] = RegistryHive.CurrentConfig,
        ["HKEY_CURRENT_CONFIG"] = RegistryHive.CurrentConfig,
    };

    public bool Test(string key, string? value, string? data, bool shouldExist) => Exists(key, value, data) == shouldExist;

    private static bool Exists(string key, string? value, string? data)
    {
        // '/' is an ordinary character of key names ("Content Type\text/html"). A path written with '/'
        // alone ("HKLM/SOFTWARE/Microsoft") names no hive that way: it is read again with '\'.
        var path = Environment.ExpandEnvironmentVariables(PathNormalizer.Unquote(key));
        if (!TrySplit(path, out var hive, out var parts) && !TrySplit(path.Replace('/', '\\'), out hive, out parts)) return false;

        // Data without a value name is the default value's.
        value = value?.Trim();
        if (value is "@" || (value is null && data is not null) || string.Equals(value, "(Default)", StringComparison.OrdinalIgnoreCase))
            value = string.Empty;

        using var root = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
        return AnyKey(root, string.Empty, parts, value, data);
    }

    /// <summary>
    /// The hive and what follows it. Anything before the hive is ignored ("Computer\HKEY_…", as Registry
    /// Editor copies it, in any language), and so is the ':' of PowerShell ("HKLM:\…").
    /// </summary>
    private static bool TrySplit(string path, out RegistryHive hive, out string[] parts)
    {
        parts = path.Split('\\', StringSplitOptions.RemoveEmptyEntries);
        for (var i = 0; i < parts.Length; i++)
        {
            if (!Hives.TryGetValue(parts[i].Trim().TrimEnd(':'), out hive)) continue;
            parts = parts[(i + 1)..];
            return true;
        }
        hive = default;
        return false;
    }

    /// <summary>
    /// Whether a key at <paramref name="path"/> + <paramref name="rest"/> under <paramref name="parent"/>
    /// holds the value and the data asked for.
    /// </summary>
    private static bool AnyKey(RegistryKey parent, string path, ReadOnlySpan<string> rest, string? value, string? data)
    {
        while (rest.Length > 0 && !WildcardMatcher.HasWildcard(rest[0]))
        {
            path = path.Length == 0 ? rest[0] : $@"{path}\{rest[0]}";
            rest = rest[1..];
        }

        using var key = Open(parent, path);
        if (key is null) return false;
        if (rest.Length == 0) return value is null || HasValue(key, value, data);

        foreach (var name in Names(key, static k => k.GetSubKeyNames()))
        {
            // A listed key exists, even one that cannot be opened: nothing more to ask for a key alone.
            if (WildcardMatcher.IsMatch(name, rest[0])
                && ((rest.Length == 1 && value is null) || AnyKey(key, name, rest[1..], value, data)))
                return true;
        }
        return false;
    }

    /// <summary>Whether the key has a value of that name (or pattern) holding that data (or any).</summary>
    private static bool HasValue(RegistryKey key, string name, string? data)
    {
        if (!WildcardMatcher.HasWildcard(name)) return Fits(name);
        foreach (var candidate in Names(key, static k => k.GetValueNames()))
        {
            if (WildcardMatcher.IsMatch(candidate, name) && Fits(candidate)) return true;
        }
        return false;

        bool Fits(string name) =>
            Attempt(() => key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames)) is { } found
            && (data is null || Texts(found).Any(text => WildcardMatcher.IsMatch(text, data)) || IsHexadecimalOf(found, data));
    }

    /// <summary>
    /// The texts a value's data is compared as: a string as stored, a multi-string joined with commas,
    /// binary data as "01-AF-3C", and a number as Registry Editor shows it (0x0000000a, 10) or signed (-1).
    /// </summary>
    private static IEnumerable<string> Texts(object data) => data switch
    {
        byte[] bytes => [BitConverter.ToString(bytes)],
        string[] strings => [string.Join(',', strings)],
        int number => [Invariant($"{number}"), Invariant($"{(uint)number}"), Invariant($"0x{number:x8}")],
        long number => [Invariant($"{number}"), Invariant($"{(ulong)number}"), Invariant($"0x{number:x16}")],
        _ => [data.ToString() ?? string.Empty],
    };

    private static string Invariant(FormattableString text) => FormattableString.Invariant(text);

    /// <summary>Whether <paramref name="text"/> is the number in hexadecimal, however many zeros lead it ("0xA").</summary>
    private static bool IsHexadecimalOf(object data, string text) =>
        text.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
        && ulong.TryParse(text.AsSpan(2), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var typed)
        && data switch { int number => typed == (uint)number, long number => typed == (ulong)number, _ => false };

    /// <summary>The key at <paramref name="path"/>, or null when it is missing or cannot be opened.</summary>
    private static RegistryKey? Open(RegistryKey parent, string path) => Attempt(() => parent.OpenSubKey(path));

    private static string[] Names(RegistryKey key, Func<RegistryKey, string[]> list) => Attempt(() => list(key)) ?? [];

    /// <summary>What the registry answers, or null when it refuses (HKLM\SECURITY, HKU\S-1-5-19…, a name
    /// too long to be one).</summary>
    private static T? Attempt<T>(Func<T?> read) where T : class
    {
        try { return read(); }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException or ArgumentException) { return null; }
    }
}
