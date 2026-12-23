namespace DiskSpaceTracker.Services;

/// <summary>Average throughput of a drive, in bytes per second.</summary>
public readonly record struct DiskThroughputSample(double ReadBytesPerSec, double WriteBytesPerSec);

/// <summary>Measures how fast a drive is read and written.</summary>
public interface IDiskPerformanceService
{
    /// <summary>Measure this drive ("C:"), from now on.</summary>
    void Start(string drive);

    /// <summary>The throughput since the last sample, or since <see cref="Start"/>; 0 when the drive has no counters.</summary>
    DiskThroughputSample Sample();
}
