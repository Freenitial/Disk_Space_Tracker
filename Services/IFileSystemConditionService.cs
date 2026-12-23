namespace DiskSpaceTracker.Services;

/// <summary>
/// The "File exist" and "File locked" conditions. Both take wildcards in the last part of the path,
/// with the Windows rules.
/// </summary>
public interface IFileSystemConditionService
{
    /// <summary>
    /// Whether the existence of a file or a folder at <paramref name="path"/> is what
    /// <paramref name="shouldExist"/> says. A path that cannot be examined counts as nothing there.
    /// </summary>
    bool TestExistence(string path, bool shouldExist);

    /// <summary>
    /// Whether the use of the file by another program is what <paramref name="shouldBeUsed"/> says;
    /// false either way when the file cannot be examined. With a wildcard: used when any match is, not
    /// used when none is.
    /// </summary>
    bool TestLocked(string path, bool shouldBeUsed);
}
