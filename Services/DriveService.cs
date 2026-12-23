using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Services;

/// <summary>Reads the drives through <see cref="DriveInfo"/> (WMI is slower, and does not work with Native AOT).</summary>
public sealed class DriveService : IDriveService
{
    private const string NoLabel = "Local Disk";

    public IReadOnlyList<DriveItem> GetFixedDrives() =>
        DriveInfo.GetDrives()
            .Where(static drive => drive is { DriveType: DriveType.Fixed, IsReady: true })
            .Select(static drive => new DriveItem(drive.Name[..2], LabelOf(drive)))
            .OrderBy(static drive => drive.DriveLetter, StringComparer.Ordinal)
            .ToArray();

    private static string LabelOf(DriveInfo drive)
    {
        try { return string.IsNullOrWhiteSpace(drive.VolumeLabel) ? NoLabel : drive.VolumeLabel; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return NoLabel; }
    }

    public double? GetFreeSpaceMb(string drive)
    {
        // The space left to this user: disk quotas count. A drive that cannot be read gives nothing, rather
        // than a zero that would make its whole free space a change.
        try { return Math.Round(new DriveInfo(drive).AvailableFreeSpace / (1024d * 1024d), 2); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return null; }
    }
}
