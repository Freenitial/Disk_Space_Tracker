using DiskSpaceTracker.Helpers;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Helpers;

public class WildcardMatcherTests
{
    [Theory]
    [InlineData("hello", "hello", true)]
    [InlineData("hello", "h*o", true)]
    [InlineData("hello", "h?llo", true)]
    [InlineData("hello", "*", true)]
    [InlineData("", "*", true)]
    [InlineData("", "", true)]
    [InlineData("hello", "H*O", true)]      // case-insensitive
    [InlineData("HELLO", "h*o", true)]
    [InlineData("hello", "h*x", false)]
    [InlineData("hello", "hell", false)]
    [InlineData("hello", "?ello", true)]
    [InlineData("a*bc", "a*", true)]        // a '*' in the text: the pattern's '*' is still a wildcard
    [InlineData("a?c", "a?", false)]
    [InlineData("ab", "a?c", false)]
    [InlineData("abc", "a*c", true)]
    [InlineData("aXXXc", "a*c", true)]
    [InlineData("a", "??", false)]
    [InlineData("HELLO", "hello", true)]    // no wildcard: the same text, whatever its case
    [InlineData("hello", "", false)]
    [InlineData("a.b.c.log", "a*.c*g", true)]   // each '*' takes what the rest leaves it
    [InlineData("aab", "*ab", true)]
    [InlineData("abab", "*ab", true)]
    [InlineData("abab", "a*b**", true)]
    [InlineData("abab", "a*b?", false)]
    public void IsMatch_ReadsTheWholeText(string text, string pattern, bool expected) =>
        WildcardMatcher.IsMatch(text, pattern).Should().Be(expected);

    // The same answers as a pattern read by hand: every short text of a, b against every short pattern.
    [Fact]
    public void IsMatch_AgreesWithTheDefinition()
    {
        static bool Matches(string text, string pattern)
        {
            if (pattern.Length == 0) return text.Length == 0;
            var (first, rest) = (pattern[0], pattern[1..]);
            if (first == '*') return Enumerable.Range(0, text.Length + 1).Any(taken => Matches(text[taken..], rest));
            return text.Length > 0 && (first == '?' || char.ToUpperInvariant(first) == char.ToUpperInvariant(text[0])) && Matches(text[1..], rest);
        }
        static IEnumerable<string> Texts(string letters, int length) => Enumerable.Range(0, length + 1)
            .SelectMany(n => Enumerable.Range(0, n).Aggregate(new[] { "" }.AsEnumerable(), (texts, _) => texts.SelectMany(text => letters.Select(c => text + c))));

        var patterns = Texts("aB*?", 5).ToList();
        foreach (var text in Texts("ab", 6))
        {
            foreach (var pattern in patterns)
            {
                if (WildcardMatcher.IsMatch(text, pattern) != Matches(text, pattern)) Assert.Fail($"'{text}' against '{pattern}'");
            }
        }
    }

    [Theory]
    [InlineData("a*", true)]
    [InlineData("a?b", true)]
    [InlineData("abc", false)]
    [InlineData("", false)]
    public void HasWildcard_FindsStarsAndQuestionMarks(string text, bool expected) =>
        WildcardMatcher.HasWildcard(text).Should().Be(expected);
}
