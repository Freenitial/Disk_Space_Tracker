using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Services;

/// <summary>Lists the fixed drives and reads their free space.</summary>
public interface IDriveService
{
    /// <summary>The fixed drives that are ready, by letter.</summary>
    IReadOnlyList<DriveItem> GetFixedDrives();

    /// <summary>
    /// The free space of a drive ("C:") in MB, to two decimals; null when it cannot be read (not ready,
    /// unplugged, access denied).
    /// </summary>
    double? GetFreeSpaceMb(string drive);
}
