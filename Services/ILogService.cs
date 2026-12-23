using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Services;

/// <summary>The log: the sidebar shows it, the report prints it. Written on the UI thread only.</summary>
public interface ILogService
{
    /// <summary>Add an entry, dated now.</summary>
    void Log(LogMode mode, string message, DriveSnapshot? snapshot = null);
}
