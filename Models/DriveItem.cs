namespace DiskSpaceTracker.Models;

/// <summary>A drive of the list: its letter ("C:") and its name.</summary>
public sealed record DriveItem(string DriveLetter, string Label)
{
    /// <summary>What the list shows: "C: (Local Disk)".</summary>
    public override string ToString() => $"{DriveLetter} ({Label})";
}
