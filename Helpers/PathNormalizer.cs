using System;

namespace DiskSpaceTracker.Helpers;

/// <summary>
/// Fast path normalization that does NOT touch the disk (no Path.GetFullPath which resolves
/// symlinks, hits the working directory, etc.): trim quotes, expand environment variables and
/// normalize slashes. Long paths need no "\\?\" prefix: .NET handles them, and the manifest declares
/// long-path awareness. Designed to be called inside hot loops.
/// </summary>
public static class PathNormalizer
{
    /// <summary>
    /// Normalize a user-provided path. Returns an empty string for null or whitespace inputs.
    /// </summary>
    public static string Normalize(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return string.Empty;

        // Fast path for already-clean paths: no env vars to expand, no forward slashes to flip, no
        // surrounding quotes/whitespace to trim. This is the common case in the per-tick hot loop and
        // avoids all the allocations below.
        if (path.IndexOf('%') < 0
            && path.IndexOf('/') < 0
            && !char.IsWhiteSpace(path[0]) && !char.IsWhiteSpace(path[^1])
            && path[0] is not ('"' or '\'') && path[^1] is not ('"' or '\''))
        {
            return path;
        }

        return Environment.ExpandEnvironmentVariables(path.Trim().Trim('"', '\''))
            .Replace('/', '\\');
    }

    /// <summary>True when the path contains an unescaped wildcard '*' or '?'.</summary>
    public static bool HasWildcard(string? s)
    {
        if (string.IsNullOrEmpty(s)) return false;
        return s.IndexOfAny(['*', '?']) >= 0;
    }
}
