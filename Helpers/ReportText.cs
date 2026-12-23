using System.Globalization;
using System.Text;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Helpers;

/// <summary>Writes the report: the log in chronological order, each automatic action with its figures, then the figures of now.</summary>
public static class ReportText
{
    /// <param name="entries">The log, the newest entry first.</param>
    /// <param name="now">The figures of now.</param>
    /// <param name="at">The time they were taken.</param>
    public static string Build(IReadOnlyList<LogEntry> entries, DriveSnapshot now, DateTimeOffset at)
    {
        var text = new StringBuilder();
        foreach (var entry in entries.Reverse())
        {
            text.AppendLine($"[{entry.TimeText}] {entry.Mode} - {entry.Message}");
            if (entry.Snapshot is { } figures) Append(text, figures, entry.Timestamp).AppendLine();
        }
        // A blank line before each block of figures: the log has already put one after its own.
        if (entries.Count > 0 && entries[0].Snapshot is null) text.AppendLine();
        return Append(text, now, at).ToString();
    }

    private static StringBuilder Append(StringBuilder text, DriveSnapshot figures, DateTimeOffset at) => text
        .AppendLine(CultureInfo.InvariantCulture, $"{at:HH:mm:ss} ___ Snap :")
        .AppendLine($"Current Drive: {figures.Drive}")
        .AppendLine($"Initial Free Space: {figures.Initial}")
        .AppendLine($"Current Free Space: {figures.Current}")
        .AppendLine($"Current Difference: {UnitFormatter.ExpandFromMb(figures.DiffMb)}")
        .AppendLine($"{(figures.AddedIsPeak ? "Maximum Added" : "Added")}: {UnitFormatter.ExpandFromMb(figures.AddedMb)}")
        .AppendLine($"{(figures.DeletedIsPeak ? "Maximum Deleted" : "Deleted")}: {UnitFormatter.ExpandFromMb(figures.DeletedMb)}")
        .AppendLine($"Elapsed Time: {figures.Elapsed}");
}
