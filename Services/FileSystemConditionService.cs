using System;
using System.IO;
using System.Threading;
using DiskSpaceTracker.Helpers;

namespace DiskSpaceTracker.Services;

/// <summary>
/// File-existence and file-locked condition evaluators. Wildcards are supported on the leaf
/// segment via
/// <see cref="Directory.EnumerateFiles(string, string, SearchOption)"/> /
/// <see cref="Directory.EnumerateDirectories(string, string, SearchOption)"/> (lazy enumeration,
/// short-circuits on first match).
/// </summary>
public sealed class FileSystemConditionService : IFileSystemConditionService
{
    public bool TestExistence(string path, bool shouldExist, bool fileOnly = false, bool directoryOnly = false)
    {
        if (fileOnly && directoryOnly)
        {
            fileOnly = false;
            directoryOnly = false;
        }

        var norm = PathNormalizer.Normalize(path);

        if (!PathNormalizer.HasWildcard(norm))
        {
            bool exists = (fileOnly, directoryOnly) switch
            {
                (true, _) => File.Exists(norm),
                (_, true) => Directory.Exists(norm),
                _ => File.Exists(norm) || Directory.Exists(norm),
            };
            return exists == shouldExist;
        }

        var any = HasMatch(norm,
            checkFiles: fileOnly || !directoryOnly,
            checkDirs: directoryOnly || !fileOnly);
        return any == shouldExist;
    }

    public bool TestLocked(string path, bool shouldBeUsed, int retries = 1, int retryDelayMs = 100)
    {
        var norm = PathNormalizer.Normalize(path);
        // No path, no file: none is in use (as File exist reads an empty path: nothing exists).
        if (norm.Length == 0) return !shouldBeUsed;

        if (!PathNormalizer.HasWildcard(norm))
        {
            // Unknown (the file could not be examined): neither "in use" nor "not in use" is true.
            return IsFileLocked(norm, retries, retryDelayMs) is { } locked && locked == shouldBeUsed;
        }

        var dir = Path.GetDirectoryName(norm);
        var leaf = Path.GetFileName(norm);
        if (string.IsNullOrEmpty(dir)) dir = ".";

        var unknown = false;
        try
        {
            foreach (var match in Directory.EnumerateFiles(dir, leaf, SearchOption.TopDirectoryOnly))
            {
                switch (IsFileLocked(match, retries, retryDelayMs))
                {
                    case true: return shouldBeUsed;   // one in use: ✓ true, ✗ false
                    case null: unknown = true; break;
                }
            }
        }
        catch (DirectoryNotFoundException)
        {
            // No folder, no file: none is in use (as for a single missing file).
            return !shouldBeUsed;
        }
        catch
        {
            return false;
        }

        // No match in use: ✗ is true, unless a match could not be examined.
        return !shouldBeUsed && !unknown;
    }

    private static bool HasMatch(string normPattern, bool checkFiles, bool checkDirs)
    {
        var dir = Path.GetDirectoryName(normPattern);
        var leaf = Path.GetFileName(normPattern);
        if (string.IsNullOrEmpty(dir)) dir = ".";

        try
        {
            if (checkFiles)
            {
                foreach (var _ in Directory.EnumerateFiles(dir, leaf, SearchOption.TopDirectoryOnly))
                    return true;
                if (!checkDirs) return false;
            }
            if (checkDirs)
            {
                foreach (var _ in Directory.EnumerateDirectories(dir, leaf, SearchOption.TopDirectoryOnly))
                    return true;
            }
        }
        catch
        {
            return false;
        }
        return false;
    }

    /// <summary>
    /// True when another program holds the file open: opening it with no sharing then fails with a
    /// sharing (or lock) violation. Read-write access first; when write access is refused (read-only
    /// attribute, ACL), read access, which detects another program's handle just as well, so a
    /// read-only file nobody uses is not taken for one in use. A missing file is not in use. Null
    /// (unknown) when the file cannot be examined at all: not even readable, a folder, an invalid
    /// name, a drive or network error. The probe's own handle is closed at once.
    /// </summary>
    private static bool? IsFileLocked(string path, int retries, int retryDelayMs)
    {
        // A folder (with or without a trailing '\') is not a file: unknown.
        if (Directory.Exists(path)) return null;

        for (int attempt = 0; ; attempt++)
        {
            var probe = OpenExclusively(path, FileAccess.ReadWrite);
            if (probe == Probe.Denied) probe = OpenExclusively(path, FileAccess.Read);
            switch (probe)
            {
                case Probe.InUse when attempt < retries:
                    Thread.Sleep(retryDelayMs);
                    continue;
                case Probe.InUse:
                    return true;
                case Probe.Free:
                case Probe.Missing:
                    return false;
                default:
                    return null;
            }
        }
    }

    private enum Probe { Free, InUse, Missing, Denied, Unknown }

    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;

    private static Probe OpenExclusively(string path, FileAccess access)
    {
        try
        {
            using var fs = new FileStream(path, FileMode.Open, access, FileShare.None);
            return Probe.Free;
        }
        catch (FileNotFoundException) { return Probe.Missing; }
        catch (DirectoryNotFoundException) { return Probe.Missing; }
        catch (UnauthorizedAccessException) { return Probe.Denied; }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation) { return Probe.InUse; }
        catch { return Probe.Unknown; }
    }
}
