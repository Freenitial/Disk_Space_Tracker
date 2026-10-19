namespace DiskSpaceTracker.Models;

/// <summary>
/// Frozen snapshot of the disk-space tracker UI state at the moment of an event (typically a
/// "Run" log entry). Used by the report generator so older runs can be reconstructed accurately
/// even after the live values have moved on. The difference and the Added / Deleted values are kept
/// in MB (null outside a session), so the report can write them exactly in every unit;
/// <see cref="AddedIsPeak"/> / <see cref="DeletedIsPeak"/> say whether they were the session's peak
/// (the Max boxes) or the current value.
/// </summary>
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
