using System.Diagnostics;
using DiskSpaceTracker.Helpers;

namespace DiskSpaceTracker.Services;

/// <inheritdoc />
public sealed class ProcessConditionService : IProcessConditionService
{
    public bool Test(string name, bool shouldExist) => Exists(PathNormalizer.Unquote(name)) == shouldExist;

    private static bool Exists(string name)
    {
        // Digits alone are a process ID; "1234.exe" is a program called 1234.
        if (name.Length > 0 && name.All(char.IsAsciiDigit))
            return int.TryParse(name, out var id) && IsRunning(id);

        // A path counts for its file name. ProcessName drops ".exe" and keeps any other extension
        // ("tree.com", "My.Tool"), so only ".exe" is removed.
        name = Path.GetFileName(name);
        if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name[..^4];
        return !string.IsNullOrWhiteSpace(name) && RunningNames().Any(running => WildcardMatcher.IsMatch(running, name));
    }

    private static bool IsRunning(int id)
    {
        try
        {
            using var process = Process.GetProcessById(id);
            return true;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    public IReadOnlyList<ProcessGroup> ListProcesses() =>
        RunningNames()
            .GroupBy(static name => name, StringComparer.OrdinalIgnoreCase)
            .OrderBy(static group => group.Key, StringComparer.OrdinalIgnoreCase)
            .Select(static group => new ProcessGroup(group.Key, group.Count()))
            .ToArray();

    /// <summary>The name of every running process, of every user, without ".exe".</summary>
    private static List<string> RunningNames()
    {
        var names = new List<string>();
        foreach (var process in Process.GetProcesses())
        {
            using (process) names.Add(process.ProcessName);
        }
        return names;
    }
}
