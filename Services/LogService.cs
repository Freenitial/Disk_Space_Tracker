using DiskSpaceTracker.Models;
using DiskSpaceTracker.ViewModels;

namespace DiskSpaceTracker.Services;

/// <inheritdoc />
public sealed class LogService(LogsViewModel logs, TimeProvider clock) : ILogService
{
    public void Log(LogMode mode, string message, DriveSnapshot? snapshot = null) =>
        logs.Append(new LogEntry(clock.GetLocalNow(), mode, message, snapshot));
}
