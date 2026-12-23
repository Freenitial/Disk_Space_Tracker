namespace DiskSpaceTracker.Models;

/// <summary>
/// The figures of the window at a given moment: a log entry keeps those of an automatic action, for the
/// report. The difference and the Added and Deleted amounts are in MB, so that the report writes them in
/// every unit; null outside a session.
/// </summary>
/// <param name="Drive">The drive, "C:".</param>
/// <param name="Initial">The initial free space, as shown.</param>
/// <param name="Current">The current free space, as shown.</param>
/// <param name="DiffMb">The current difference: above zero, space was taken.</param>
/// <param name="AddedMb">The space taken.</param>
/// <param name="DeletedMb">The space freed.</param>
/// <param name="Elapsed">The time of the session, as shown.</param>
/// <param name="AddedIsPeak">Whether <paramref name="AddedMb"/> is the most of the session (its Max box).</param>
/// <param name="DeletedIsPeak">Whether <paramref name="DeletedMb"/> is the most of the session (its Max box).</param>
public sealed record DriveSnapshot(
    string Drive,
    string Initial,
    string Current,
    double? DiffMb,
    double? AddedMb,
    double? DeletedMb,
    string Elapsed,
    bool AddedIsPeak,
    bool DeletedIsPeak);
