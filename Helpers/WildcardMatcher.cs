namespace DiskSpaceTracker.Helpers;

/// <summary>Compares texts with patterns, without regard to case: '*' is any characters or none, '?' any one character.</summary>
public static class WildcardMatcher
{
    /// <summary>Whether a text is a pattern: it holds a '*' or a '?'.</summary>
    public static bool HasWildcard(ReadOnlySpan<char> text) => text.ContainsAny('*', '?');

    /// <summary>Whether the whole text matches; without a wildcard, the pattern is the text to find.</summary>
    public static bool IsMatch(ReadOnlySpan<char> text, ReadOnlySpan<char> pattern)
    {
        if (!HasWildcard(pattern)) return text.Equals(pattern, StringComparison.OrdinalIgnoreCase);

        // Both are read once. After a mismatch, the last '*' takes one character more.
        int t = 0, p = 0, star = -1, taken = 0;
        while (t < text.Length)
        {
            // '*' first: one in the text (the data of a registry value) is not the pattern's.
            if (p < pattern.Length && pattern[p] == '*')
            {
                star = p++;
                taken = t;
            }
            else if (p < pattern.Length && (pattern[p] == '?' || char.ToUpperInvariant(pattern[p]) == char.ToUpperInvariant(text[t])))
            {
                t++;
                p++;
            }
            else if (star >= 0)
            {
                p = star + 1;
                t = ++taken;
            }
            else
            {
                return false;
            }
        }
        return pattern[p..].Trim('*').IsEmpty;
    }
}
