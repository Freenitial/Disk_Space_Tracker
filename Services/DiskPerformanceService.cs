using DiskSpaceTracker.Interop;

namespace DiskSpaceTracker.Services;

/// <inheritdoc />
public sealed class DiskPerformanceService(TimeProvider clock) : IDiskPerformanceService
{
    private string _drive = string.Empty;

    /// <summary>The counters at the last sample, and when they were read.</summary>
    private (long Read, long Written)? _bytes;
    private long _time;

    public void Start(string drive)
    {
        _drive = drive;
        _bytes = DiskCounters.Read(drive);
        _time = clock.GetTimestamp();
    }

    public DiskThroughputSample Sample()
    {
        var (before, since) = (_bytes, _time);
        Start(_drive);

        var seconds = clock.GetElapsedTime(since, _time).TotalSeconds;
        if (before is not { } from || _bytes is not { } to || seconds <= 0d) return default;
        // A drive unplugged and plugged in again counts from zero: no negative rate.
        return new DiskThroughputSample(
            Math.Max(0L, to.Read - from.Read) / seconds,
            Math.Max(0L, to.Written - from.Written) / seconds);
    }
}
