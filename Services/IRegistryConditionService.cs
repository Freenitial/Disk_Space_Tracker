namespace DiskSpaceTracker.Services;

/// <summary>The "Registry entry" condition.</summary>
public interface IRegistryConditionService
{
    /// <summary>
    /// Whether the existence of the entry is what <paramref name="shouldExist"/> says. Wildcards work in
    /// the parts of the key, the value name and the data; what cannot be read counts as missing.
    /// </summary>
    /// <param name="key">The key with its hive, short (HKLM) or full (HKEY_LOCAL_MACHINE).</param>
    /// <param name="value">
    /// The value's name, "(Default)" or "@" for the default one. Null: the key alone, or its default
    /// value when <paramref name="data"/> is given.
    /// </param>
    /// <param name="data">The value's data; null: any.</param>
    /// <param name="shouldExist">What to expect: the entry (true) or its absence (false).</param>
    bool Test(string key, string? value, string? data, bool shouldExist);
}
