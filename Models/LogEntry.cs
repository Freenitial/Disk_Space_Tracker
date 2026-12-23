using System.Globalization;

namespace DiskSpaceTracker.Models;

/// <summary>What an entry of the log is about. The log and the report show its name.</summary>
public enum LogMode
{
    /// <summary>The automation starts, stops, or goes on.</summary>
    Engine,

    /// <summary>A trigger fires; a command starts or ends.</summary>
    Action,

    /// <summary>What a trigger did to the session. The entry holds the figures at that moment.</summary>
    Run,

    /// <summary>What the user did to the session.</summary>
    Manual,

    /// <summary>Another drive is selected.</summary>
    Config,

    Error,
}

/// <summary>An entry of the log; those of <see cref="LogMode.Run"/> hold a snapshot, which the report prints.</summary>
public sealed record LogEntry(DateTimeOffset Timestamp, LogMode Mode, string Message, DriveSnapshot? Snapshot = null)
{
    /// <summary>The time as shown. Invariant: ':' is otherwise the separator of the culture, a '.' in some.</summary>
    public string TimeText => Timestamp.ToString("HH:mm:ss", CultureInfo.InvariantCulture);

    /// <summary>What a screen reader says of its row.</summary>
    public override string ToString() => $"{TimeText} {Mode}: {Message}";
}
