using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Helpers;

public class LineSelectorParserTests
{
    /// <summary>The selection as text: "1-5 9- | 1-3" is lines 1 to 5, line 9 to the end, and the last three.</summary>
    private static string Read(string? text)
    {
        var selector = LineSelectorParser.Parse(text);
        if (!selector.IsValid)
        {
            selector.Lines.Should().BeEmpty();
            selector.LastLines.Should().BeEmpty();
            return "unreadable";
        }
        var parts = new[] { selector.Lines, selector.LastLines }.Select(static ranges => string.Join(' ', ranges.Select(static range =>
            range.First == range.Last ? $"{range.First}" : range.Last == LineSelector.Open ? $"{range.First}-" : $"{range.First}-{range.Last}")));
        return string.Join(" | ", parts).Trim();
    }

    [Theory]
    // Every line.
    [InlineData(null, "1- |")]
    [InlineData("  ", "1- |")]
    [InlineData("any", "1- |")]
    [InlineData("(ANY)", "1- |")]
    [InlineData("any, 1", "1- |")]
    // One line.
    [InlineData("5", "5 |")]
    [InlineData(" +5 ", "5 |")]
    [InlineData("-1", "| 1")]
    [InlineData("-3", "| 3")]
    // Ranges, in any order, with each separator.
    [InlineData("5:10", "5-10 |")]
    [InlineData("10:5", "5-10 |")]
    [InlineData("5..10", "5-10 |")]
    [InlineData("5...10", "5-10 |")]
    [InlineData("5_10", "5-10 |")]
    [InlineData("5 : 10", "5-10 |")]
    [InlineData("7:7", "7 |")]
    [InlineData("-1:-3", "| 1-3")]
    [InlineData("-3:-1", "| 1-3")]
    // Open ranges; a bound of 0 is a missing one.
    [InlineData("5:", "5- |")]
    [InlineData("5:0", "5- |")]
    [InlineData(":5", "1-5 |")]
    [InlineData("0:5", "1-5 |")]
    [InlineData("..5", "1-5 |")]
    [InlineData(":-3", "| 1-3")]
    [InlineData("-3:", "| 1-3")]
    // Two parts.
    [InlineData("5:-3", "5- | 1-3")]
    [InlineData("-3:5", "5- | 1-3")]
    // Several selections, sorted and joined.
    [InlineData("1,2,3", "1-3 |")]
    [InlineData("9; 1 ;5:7,6:8", "1 5-9 |")]
    [InlineData("1,-1", "1 | 1")]
    [InlineData("-1,-5,-2", "| 1-2 5")]
    [InlineData("100:200,5:", "5- |")]
    public void ASelection_IsRead(string? text, string expected) => Read(text).Should().Be(expected.Trim());

    // What cannot be read chooses nothing, and says so: the condition is then false, rather than "no chosen
    // line matches" making != and !* true.
    [Theory]
    [InlineData("5-10")]
    [InlineData("0")]
    [InlineData("-0")]
    [InlineData("0:0")]
    [InlineData(":")]
    [InlineData("word")]
    [InlineData("1,word")]
    [InlineData(",")]
    [InlineData(" ; , ")]
    [InlineData("5.10")]
    [InlineData("5....10")]
    [InlineData("5:6:7")]
    [InlineData("5. .10")]
    [InlineData("99999999999")]
    [InlineData("٥")]
    [InlineData("-1000001")]
    [InlineData("-2147483648")]
    [InlineData("1:-1000001")]
    public void AnythingElse_IsUnreadable(string text) => Read(text).Should().Be("unreadable");

    [Fact]
    public void AMillionLastLines_IsTheMost() => Read("-1000000").Should().Be("| 1000000");
}
