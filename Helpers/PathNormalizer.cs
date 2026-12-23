namespace DiskSpaceTracker.Helpers;

/// <summary>
/// Reads a path as the user types it, without touching the disk (no Path.GetFullPath). Long paths need no
/// "\\?\" prefix: .NET handles them, and the manifest declares long-path awareness.
/// </summary>
public static class PathNormalizer
{
    /// <summary>The path to use: without the quotes and spaces around it, its %VARIABLES% replaced, its '/' turned into '\'.</summary>
    public static string Normalize(string path) => Environment.ExpandEnvironmentVariables(Unquote(path)).Replace('/', '\\');

    /// <summary>
    /// Drop the spaces and the quotes around a typed text. Double quotes go from either end, even alone (no
    /// path holds one); single ones only as a pair, since a name may begin or end with an apostrophe.
    /// </summary>
    public static string Unquote(string text)
    {
        text = text.Trim().Trim('"').Trim();
        return text is ['\'', .., '\''] ? text[1..^1].Trim() : text;
    }
}
