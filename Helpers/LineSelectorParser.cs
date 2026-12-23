using System.Globalization;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Helpers;

/// <summary>
/// Reads "At line n°": selections separated by commas or semicolons.
/// <list type="bullet">
/// <item><c>any</c>, <c>(any)</c> or an empty text: every line.</item>
/// <item><c>5</c>: line 5. <c>-1</c>: the last line, <c>-3</c> the third from the end.</item>
/// <item><c>5:10</c> (or <c>5..10</c>, <c>5...10</c>, <c>5_10</c>): lines 5 to 10, in either order.</item>
/// <item><c>5:</c>: line 5 to the end. <c>:5</c>: lines 1 to 5.</item>
/// <item><c>-1:-3</c> or <c>:-3</c>: the last three lines.</item>
/// <item><c>5:-3</c>: two parts, line 5 to the end and the last three lines.</item>
/// </list>
/// A bound of 0 reads as a missing one (<c>0:5</c> is <c>:5</c>). Anything else (<c>5-10</c>, <c>0</c>, a
/// word) cannot be read: the condition is then false, rather than "no chosen line matches" making
/// <c>!=</c> and <c>!*</c> true.
/// </summary>
public static class LineSelectorParser
{
    /// <summary>How far back a selection may reach: that many results are kept while a file is read.</summary>
    private const int MaxLastLines = 1_000_000;

    private static readonly LineSelector Unreadable = new(false, [], []);

    public static LineSelector Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return new LineSelector(true, [(1, LineSelector.Open)], []);

        var lines = new List<(int First, int Last)>();
        var lastLines = new List<(int First, int Last)>();
        foreach (var part in text.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!Add(part, lines, lastLines)) return Unreadable;
        }
        // Separators alone choose nothing.
        return lines.Count + lastLines.Count == 0 ? Unreadable : new LineSelector(true, Merge(lines), Merge(lastLines));
    }

    /// <summary>Add one selection; false when it cannot be read.</summary>
    private static bool Add(string part, List<(int First, int Last)> lines, List<(int First, int Last)> lastLines)
    {
        if (part.Equals("any", StringComparison.OrdinalIgnoreCase) || part.Equals("(any)", StringComparison.OrdinalIgnoreCase))
            return AddRange(1, LineSelector.Open);

        // One separator at most: ':', '_', ".." or "...".
        var at = part.AsSpan().IndexOfAny(':', '_', '.');
        if (at < 0) return TryBound(part, out var line) && line != 0 && AddRange(line, line);
        var length = part[at] == '.' ? part.AsSpan(at).IndexOfAnyExcept('.') is var dots and >= 0 ? dots : part.Length - at : 1;
        if (part[at] == '.' && length is not (2 or 3)) return false;

        if (!TryBound(part.AsSpan(0, at), out var from) || !TryBound(part.AsSpan(at + length), out var to)) return false;
        return (from, to) switch
        {
            (0, 0) => false,
            (0, > 0) => AddRange(1, to),
            ( > 0, 0) => AddRange(from, LineSelector.Open),
            (0, < 0) => AddRange(-1, to),
            ( < 0, 0) => AddRange(-1, from),
            ( > 0, < 0) => AddRange(from, LineSelector.Open) && AddRange(-1, to),
            ( < 0, > 0) => AddRange(to, LineSelector.Open) && AddRange(-1, from),
            _ => AddRange(from, to),
        };

        // Two bounds of the same sign, in either order.
        bool AddRange(int a, int b)
        {
            if (a > 0)
            {
                lines.Add((Math.Min(a, b), Math.Max(a, b)));
                return true;
            }
            if (Math.Min(a, b) < -MaxLastLines) return false;
            lastLines.Add((-Math.Max(a, b), -Math.Min(a, b)));
            return true;
        }
    }

    /// <summary>A whole number with an optional sign, or 0 for a missing bound.</summary>
    private static bool TryBound(ReadOnlySpan<char> text, out int value)
    {
        value = 0;
        text = text.Trim();
        return text.IsEmpty || int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>Sort the ranges and join those that overlap or follow one another.</summary>
    private static List<(int First, int Last)> Merge(List<(int First, int Last)> ranges)
    {
        ranges.Sort();
        var merged = new List<(int First, int Last)>(ranges.Count);
        foreach (var range in ranges)
        {
            // "First - 1", not "Last + 1": an open range ends at int.MaxValue.
            if (merged.Count > 0 && range.First - 1 <= merged[^1].Last)
                merged[^1] = (merged[^1].First, Math.Max(merged[^1].Last, range.Last));
            else
                merged.Add(range);
        }
        return merged;
    }
}
