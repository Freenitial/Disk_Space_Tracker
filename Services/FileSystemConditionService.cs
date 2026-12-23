using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Interop;

namespace DiskSpaceTracker.Services;

/// <inheritdoc />
public sealed class FileSystemConditionService : IFileSystemConditionService
{
    public bool TestExistence(string path, bool shouldExist)
    {
        var norm = PathNormalizer.Normalize(path);
        return (WildcardMatcher.HasWildcard(norm) ? AnyMatch(norm) : Path.Exists(norm)) == shouldExist;
    }

    /// <summary>Whether something matches the pattern (folders only when it ends with '\').</summary>
    private static bool AnyMatch(string pattern)
    {
        var foldersOnly = Path.EndsInDirectorySeparator(pattern);
        var (folder, leaf) = Split(pattern);
        try
        {
            return (foldersOnly
                ? Directory.EnumerateDirectories(folder, leaf)
                : Directory.EnumerateFileSystemEntries(folder, leaf)).Any();
        }
        catch
        {
            return false;
        }
    }

    public bool TestLocked(string path, bool shouldBeUsed)
    {
        var norm = PathNormalizer.Normalize(path);
        // No path, no file: none is in use (as File exist reads an empty path: nothing is there).
        if (norm.Length == 0) return !shouldBeUsed;
        return (WildcardMatcher.HasWildcard(norm) ? IsAnyInUse(norm) : IsInUse(norm)) == shouldBeUsed;
    }

    /// <summary>
    /// Whether a file matching the pattern is in use; null when none is known to be and one could not
    /// be examined.
    /// </summary>
    private static bool? IsAnyInUse(string pattern)
    {
        // A pattern that names folders: they are not files.
        if (Path.EndsInDirectorySeparator(pattern)) return null;

        var (folder, leaf) = Split(pattern);
        bool? result = false;
        try
        {
            foreach (var file in Directory.EnumerateFiles(folder, leaf))
            {
                switch (IsInUse(file))
                {
                    case true: return true;
                    case null: result = null; break;
                }
            }
        }
        catch (DirectoryNotFoundException)
        {
            // No folder, no file: none is in use, as for a single missing file.
        }
        catch
        {
            return null;
        }
        return result;
    }

    /// <summary>The folder and the last part of a pattern ("." for a pattern without a folder).</summary>
    private static (string Folder, string Leaf) Split(string pattern)
    {
        pattern = Path.TrimEndingDirectorySeparator(pattern);
        var folder = Path.GetDirectoryName(pattern);
        return (string.IsNullOrEmpty(folder) ? "." : folder, Path.GetFileName(pattern));
    }

    /// <summary>
    /// Whether another program uses the file: opening it with no sharing then fails with a sharing (or
    /// lock) violation, whatever access the other program asked for. The probe asks for read access
    /// only: a write open is refused on a read-only file or where the user may not write, which says
    /// nothing about another program, and a read-only file nobody uses is free. A program file ("MZ": a
    /// running .exe, a loaded .dll) is mapped by Windows without any handle: a read-write probe meets
    /// that mapping (on a network share too), and where writing is refused (Program Files, Windows)
    /// Windows is asked which processes use the file (<see cref="FileUsers"/>), which takes some 30 ms.
    /// A missing file is not in use. Null when the file cannot be examined (not readable, a folder, an
    /// invalid name, a drive or network error).
    /// </summary>
    private static bool? IsInUse(string path)
    {
        using var turn = FileTurns.Take(path, alone: true);
        var probe = OpenExclusively(path, FileAccess.Read, out var isProgram);
        if (probe == Probe.Free && isProgram)
        {
            var write = OpenExclusively(path, FileAccess.ReadWrite, out _);
            return write == Probe.InUse || (write == Probe.Denied && FileUsers.AnyOther(path) == true);
        }
        return probe switch
        {
            Probe.Free => false,
            Probe.InUse => true,
            // "C:\Folder\" reads as a missing file: it is a folder, not a file.
            Probe.Missing => Path.EndsInDirectorySeparator(path) && Directory.Exists(path) ? null : false,
            _ => null,
        };
    }

    private enum Probe { Free, InUse, Missing, Denied, Unknown }

    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;

    /// <summary>Open the file with no sharing, and close it at once. <paramref name="isProgram"/>: it starts with
    /// "MZ" (read through the same handle).</summary>
    private static Probe OpenExclusively(string path, FileAccess access, out bool isProgram)
    {
        isProgram = false;
        try
        {
            using var file = new FileStream(path, FileMode.Open, access, FileShare.None, bufferSize: 0);
            Span<byte> head = stackalloc byte[2];
            isProgram = file.ReadAtLeast(head, 2, throwOnEndOfStream: false) == 2 && head[0] == 'M' && head[1] == 'Z';
            return Probe.Free;
        }
        catch (FileNotFoundException) { return Probe.Missing; }
        catch (DirectoryNotFoundException) { return Probe.Missing; }
        catch (UnauthorizedAccessException) { return Probe.Denied; }
        catch (IOException ex) when ((ex.HResult & 0xFFFF) is ErrorSharingViolation or ErrorLockViolation) { return Probe.InUse; }
        catch { return Probe.Unknown; }
    }
}
