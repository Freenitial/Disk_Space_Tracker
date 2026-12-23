using DiskSpaceTracker.Helpers;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Helpers;

public class PathNormalizerTests
{
    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\"\"")]
    public void Normalize_Blank_IsEmpty(string typed) => PathNormalizer.Normalize(typed).Should().BeEmpty();

    [Fact]
    public void Normalize_AlreadyClean_ReturnedUnchanged()
    {
        const string p = @"C:\already\clean\file.txt";
        PathNormalizer.Normalize(p).Should().Be(p);
    }

    [Fact]
    public void Normalize_FlipsForwardSlashes() =>
        PathNormalizer.Normalize("C:/temp/file").Should().Be(@"C:\temp\file");

    [Fact]
    public void Normalize_TrimsSurroundingQuotes() =>
        PathNormalizer.Normalize("\"C:\\temp\\file\"").Should().Be(@"C:\temp\file");

    // Single quotes count as a pair only: a name may begin or end with an apostrophe.
    [Theory]
    [InlineData(@"'C:\temp\file'", @"C:\temp\file")]
    [InlineData(@"'C:\temp\Bob's file'", @"C:\temp\Bob's file")]
    [InlineData(@"C:\temp\the boys'", @"C:\temp\the boys'")]
    [InlineData(@"'90s.txt", @"'90s.txt")]
    [InlineData("  \" C:\\temp\\file \" ", @"C:\temp\file")]
    [InlineData("'", "'")]
    public void Normalize_TakesSingleQuotesAsAPair(string typed, string path) =>
        PathNormalizer.Normalize(typed).Should().Be(path);

    [Fact]
    public void Normalize_ExpandsEnvironmentVariables()
    {
        var expanded = PathNormalizer.Normalize(@"%SystemRoot%\x");
        expanded.Should().NotContain("%");
        expanded.Should().EndWith(@"\x");
    }

    // No "\\?\" prefix on long paths: .NET handles them, and the prefix would break network paths
    // and ".." segments (and its "?" would read as a wildcard).
    [Theory]
    [InlineData(@"C:\")]
    [InlineData(@"\\server\share\")]
    public void Normalize_LongPath_IsLeftAsIs(string root)
    {
        var longPath = root + new string('a', 300);
        PathNormalizer.Normalize(longPath).Should().Be(longPath);
        WildcardMatcher.HasWildcard(PathNormalizer.Normalize(longPath)).Should().BeFalse();
    }
}
