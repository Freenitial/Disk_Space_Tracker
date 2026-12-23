using System.Globalization;

namespace DiskSpaceTracker.Helpers;

/// <summary>Reads and writes durations.</summary>
public static class HmsParser
{
    /// <summary>The longest duration read, 1,000 years: beyond it, a number is a mistake.</summary>
    private const long MaxSeconds = 1000L * 365 * 24 * 3600;

    /// <summary>
    /// Read "HH:MM:SS", "MM:SS" or a number of seconds, each part a whole number that may go past 59; null
    /// when the text is none of these. The full-width colon and the ratio sign read as ':', and white space
    /// around a part (no-break spaces too) is ignored.
    /// </summary>
    public static TimeSpan? Parse(string? text)
    {
        var parts = (text ?? string.Empty).Replace('\uFF1A', ':').Replace('\u2236', ':').Split(':');
        if (parts.Length > 3) return null;

        var seconds = 0L;
        foreach (var part in parts)
        {
            if (!long.TryParse(part.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var value) || value > MaxSeconds) return null;
            seconds = seconds * 60 + value;
            if (seconds > MaxSeconds) return null;
        }
        return TimeSpan.FromSeconds(seconds);
    }

    /// <summary>Write whole seconds as HH:MM:SS (the hours go past 99 if need be); 00:00:00 for a negative span.</summary>
    public static string Format(TimeSpan span)
    {
        var seconds = Math.Max(0L, (long)Math.Floor(span.TotalSeconds));
        return string.Create(CultureInfo.InvariantCulture, $"{seconds / 3600:00}:{seconds % 3600 / 60:00}:{seconds % 60:00}");
    }
}
