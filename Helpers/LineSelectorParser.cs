using System;
using System.Globalization;
using System.Text.RegularExpressions;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Helpers;

/// <summary>
/// Parses the very flexible "line numbers" specification used by the text-file analyzer.
///
/// <para>Accepted forms (case-insensitive, comma- or semicolon-separated tokens):</para>
/// <list type="bullet">
/// <item><description><c>any</c> — match any line.</description></item>
/// <item><description>Single positive index: <c>5</c>.</description></item>
/// <item><description>Single negative index: <c>-1</c> (last line), <c>-3</c>.</description></item>
/// <item><description>Positive range: <c>5:10</c> or <c>5..10</c> or <c>5_10</c>.</description></item>
/// <item><description>Negative range: <c>-1:-3</c> (any of last 3 lines).</description></item>
/// <item><description>Open positive: <c>5:</c> (line 5 onwards).</description></item>
/// <item><description>Open prefix: <c>:5</c> (lines 1..5) or <c>:-3</c> (any of last 3 lines).</description></item>
/// </list>
/// <para>Anything else (<c>5-10</c>, <c>0</c>, a word, a number out of range) makes the selector invalid
/// (<see cref="LineSelector.IsValid"/>): it then selects nothing and the condition is false.</para>
/// </summary>
public static partial class LineSelectorParser
{
    // [0-9], not \d: \d also matches non-ASCII digits, which int.Parse refuses.
    [GeneratedRegex(@"^\s*([+-]?[0-9]+)?\s*(?:_|:|\.{2,3})\s*([+-]?[0-9]+)?\s*$", RegexOptions.CultureInvariant)]
    private static partial Regex RangeRegex();

    /// <summary>Parse a selector string into a <see cref="LineSelector"/>. Returns an empty selector for null/blank input.</summary>
    public static LineSelector Parse(string? spec)
    {
        var result = new LineSelector();
        // Empty / "any" / "(any)" all mean "match every line". The TextBox shows "(any)" as
        // its placeholder, so an empty value is equivalent to the explicit token.
        if (string.IsNullOrWhiteSpace(spec))
        {
            result.MatchAny = true;
            return result;
        }

        var trimmed = spec.Trim();
        if (string.Equals(trimmed, "any", StringComparison.OrdinalIgnoreCase)
            || string.Equals(trimmed, "(any)", StringComparison.OrdinalIgnoreCase))
        {
            result.MatchAny = true;
            return result;
        }

        var tokens = spec.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        // Only separators (",", ";;"): nothing selected, nothing to read.
        if (tokens.Length == 0) result.IsValid = false;
        foreach (var token in tokens)
        {
            if (!ParseToken(token, result))
                result.IsValid = false;
        }

        return result;
    }

    /// <summary>
    /// Selectors past the last million lines are refused: the ring buffer that keeps the last lines
    /// is sized to the deepest negative selector.
    /// </summary>
    private const int MaxLastLines = 1_000_000;

    /// <summary>Add one token (<c>5</c>, <c>-1</c>, <c>5:10</c>…) to <paramref name="result"/>; false when it cannot be read.</summary>
    private static bool ParseToken(string token, LineSelector result)
    {
        // "any" among other selectors: every line.
        if (string.Equals(token, "any", StringComparison.OrdinalIgnoreCase)
            || string.Equals(token, "(any)", StringComparison.OrdinalIgnoreCase))
        {
            result.MatchAny = true;
            return true;
        }

        // Plain integer first (avoid regex on simple cases — the hot path for "1" / "-1").
        if (TryPoint(token, out var n))
        {
            if (n == 0) return false;
            return n > 0 ? AddIndex(result, n) : AddLast(result, -n, -n);
        }

        var match = RangeRegex().Match(token);
        if (!match.Success) return false;

        var aText = match.Groups[1].Success ? match.Groups[1].Value : null;
        var bText = match.Groups[2].Success ? match.Groups[2].Value : null;
        int aVal = 0, bVal = 0;
        if (aText is not null && !TryPoint(aText, out aVal)) return false;
        if (bText is not null && !TryPoint(bText, out bVal)) return false;

        // A zero (or missing) endpoint is "absent": "0:5" and ":5" are lines 1-5, "5:0" and "5:" line 5
        // onwards, ":-3" the last three lines.
        if (aVal == 0 && bVal == 0) return false;
        if (aVal == 0 || bVal == 0)
        {
            var end = aVal == 0 ? bVal : aVal;
            if (end < 0) return AddLast(result, 1, -end);
            result.PosRanges.Add(aVal == 0 ? (1, end) : (end, int.MaxValue));
            return true;
        }

        if (aVal > 0 && bVal > 0)
        {
            if (aVal > bVal) (aVal, bVal) = (bVal, aVal);
            result.PosRanges.Add((aVal, bVal));
            return true;
        }
        if (aVal < 0 && bVal < 0)
        {
            var p = -aVal;
            var q = -bVal;
            if (p > q) (p, q) = (q, p);
            return AddLast(result, p, q);
        }

        // Mixed sign: the two endpoints live in different coordinate spaces and can't form a single
        // contiguous range, so treat each independently. Positive -> open forward range; negative ->
        // last-K window.
        result.PosRanges.Add((aVal > 0 ? aVal : bVal, int.MaxValue));
        return AddLast(result, 1, aVal < 0 ? -aVal : -bVal);
    }

    private static bool AddIndex(LineSelector result, int line)
    {
        result.PosIndices.Add(line);
        return true;
    }

    /// <summary>The last lines <paramref name="from"/> to <paramref name="to"/> (1 = the last line).</summary>
    private static bool AddLast(LineSelector result, int from, int to)
    {
        if (to > MaxLastLines) return false;
        if (from == to) result.NegIndices.Add(from);
        else result.NegRanges.Add((from, to));
        if (to > result.NeedLastK) result.NeedLastK = to;
        return true;
    }

    /// <summary>An ASCII integer with an optional sign, within <see cref="int"/> range and not <see cref="int.MinValue"/>.</summary>
    private static bool TryPoint(string text, out int value)
        => int.TryParse(text, NumberStyles.AllowLeadingSign | NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite,
                        CultureInfo.InvariantCulture, out value)
           && value != int.MinValue;

    /// <summary>
    /// Sort and merge overlapping or adjacent ranges. Operates on either positive or negative
    /// range lists (the caller decides the meaning).
    /// </summary>
    public static (int A, int B)[] NormalizeRanges(System.Collections.Generic.List<(int A, int B)> ranges)
    {
        if (ranges.Count == 0) return Array.Empty<(int A, int B)>();
        if (ranges.Count == 1) return new[] { ranges[0] };

        var sorted = ranges.ToArray();
        Array.Sort(sorted, static (x, y) =>
        {
            var c = x.A.CompareTo(y.A);
            return c != 0 ? c : x.B.CompareTo(y.B);
        });

        var merged = new System.Collections.Generic.List<(int A, int B)>(sorted.Length);
        var (curA, curB) = sorted[0];
        for (int i = 1; i < sorted.Length; i++)
        {
            var (a, b) = sorted[i];
            // Guard curB == int.MaxValue overflowing curB + 1 (e.g. an open-ended "5:" range becomes
            // (5, int.MaxValue)); such a range already absorbs everything from curA onward.
            if (curB == int.MaxValue || a <= curB + 1)
            {
                if (b > curB) curB = b;
            }
            else
            {
                merged.Add((curA, curB));
                curA = a; curB = b;
            }
        }
        merged.Add((curA, curB));
        return merged.ToArray();
    }

    /// <summary>True when <paramref name="i"/> falls within any normalized positive range.</summary>
    public static bool InRange((int A, int B)[] ranges, int i)
    {
        for (int idx = 0; idx < ranges.Length; idx++)
        {
            ref readonly var r = ref ranges[idx];
            if (i >= r.A && i <= r.B) return true;
        }
        return false;
    }
}
