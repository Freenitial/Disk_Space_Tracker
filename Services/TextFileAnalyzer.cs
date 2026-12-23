using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Reads the file up to the first line that settles the condition. When only last lines are chosen, the
/// reading starts near the end of the file; when only first ones are, it stops after them.
/// </summary>
public sealed class TextFileAnalyzer : ITextFileAnalyzer
{
    public bool Test(string filePath, string text, string lines, ComparisonOperator comparison)
    {
        var selector = LineSelectorParser.Parse(lines);
        if (!selector.IsValid) return false;

        // != and !* are = and * inverted: true when no chosen line matches.
        var negated = comparison is ComparisonOperator.NotEqual or ComparisonOperator.NotContains;
        // Lines are compared without the white space at their end: so is the text where its end matters.
        if (comparison is ComparisonOperator.Equal or ComparisonOperator.NotEqual or ComparisonOperator.EndsWith) text = text.TrimEnd();

        var path = PathNormalizer.Normalize(filePath);
        try
        {
            using var turn = FileTurns.Take(path, alone: false);
            using var reader = new LineReader(path, selector.Lines.Count == 0 ? Furthest(selector.LastLines) : 0);
            return AnyLine(reader, selector, comparison, text) != negated;
        }
        catch
        {
            // Missing, unreadable, or not a path: false, whatever the operator.
            return false;
        }
    }

    private static int Furthest(IReadOnlyList<(int First, int Last)> lastLines) => lastLines.Count == 0 ? 0 : lastLines[^1].Last;

    /// <summary>Whether one of the chosen lines matches (!= and !* being read as = and *).</summary>
    private static bool AnyLine(LineReader reader, LineSelector selector, ComparisonOperator comparison, string text)
    {
        // Which lines are the last ones is known at the end only: until then, what counts is kept, whether
        // each of them matches.
        var recent = new bool[Furthest(selector.LastLines)];
        var count = 0L;
        var range = 0;
        while (range < selector.Lines.Count || recent.Length > 0)
        {
            if (!reader.TryRead(out var line)) break;
            count++;
            var chosen = range < selector.Lines.Count && count >= selector.Lines[range].First;
            if (chosen || recent.Length > 0)
            {
                var matches = Matches(line, comparison, text);
                if (matches && chosen) return true;
                if (recent.Length > 0) recent[count % recent.Length] = matches;
            }
            if (chosen && selector.Lines[range].Last != LineSelector.Open && count >= selector.Lines[range].Last) range++;
        }

        foreach (var (first, last) in selector.LastLines)
        {
            for (var fromEnd = first; fromEnd <= last && fromEnd <= count; fromEnd++)
            {
                if (recent[(count + 1 - fromEnd) % recent.Length]) return true;
            }
        }
        return false;
    }

    private static bool Matches(ReadOnlySpan<char> line, ComparisonOperator comparison, string text)
    {
        line = line.TrimEnd();
        return comparison switch
        {
            ComparisonOperator.Contains or ComparisonOperator.NotContains => line.Contains(text, StringComparison.OrdinalIgnoreCase),
            ComparisonOperator.StartsWith => line.StartsWith(text, StringComparison.OrdinalIgnoreCase),
            ComparisonOperator.EndsWith => line.EndsWith(text, StringComparison.OrdinalIgnoreCase),
            _ => line.Equals(text, StringComparison.OrdinalIgnoreCase),
        };
    }
}
