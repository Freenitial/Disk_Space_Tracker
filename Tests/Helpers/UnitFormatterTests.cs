using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;
using FluentAssertions;
using Xunit;
using static DiskSpaceTracker.Models.SpaceUnit;

namespace DiskSpaceTracker.Tests.Helpers;

public class UnitFormatterTests
{
    // ---- Convert ------------------------------------------------------------------------------------

    [Theory]
    [InlineData("1", GB, MB, "1024")]
    [InlineData("1", KB, B, "1024")]
    [InlineData("1", MB, KB, "1024")]
    [InlineData("1", B, B, "1")]
    [InlineData("1.5", GB, MB, "1536")]
    [InlineData("1,5", GB, MB, "1536")]              // a comma starts the decimals too
    [InlineData(" 2 ", MB, KB, "2048")]
    [InlineData("1 234 567", KB, KB, "1234567")]     // spaces between thousands
    [InlineData("1\u00A0234,5", MB, MB, "1234.5")]
    [InlineData("-3", GB, MB, "-3072")]
    [InlineData("1e3", MB, MB, "1000")]
    [InlineData("0", GB, B, "0")]
    [InlineData("0.3", GB, B, "322122547")]          // whole bytes
    [InlineData("3758096384", B, GB, "3.5")]
    public void Convert_WritesTheAmountInTheOtherUnit(string text, SpaceUnit from, SpaceUnit to, string expected) =>
        UnitFormatter.Convert(text, from, to).Should().Be(expected);

    // Small amounts keep their digits, never as "4.66E-07", down to one byte: 9 decimals in GB, 6 in MB, 3 in KB.
    [Theory]
    [InlineData("500", B, GB, "0.000000466")]
    [InlineData("50000", B, GB, "0.000046566")]
    [InlineData("1", B, GB, "0.000000001")]
    [InlineData("0.4", B, GB, "0")]
    [InlineData("-0.4", B, GB, "0")]
    [InlineData("1.7", KB, MB, "0.00166")]
    [InlineData("1741", B, KB, "1.7")]
    [InlineData("0.0001234567899", GB, GB, "0.000123457")]
    [InlineData("0.12345678", GB, GB, "0.1234568")]
    [InlineData("1234567890.5", MB, MB, "1234567890.5")]
    public void Convert_KeepsTheDigitsOfSmallAmounts(string text, SpaceUnit from, SpaceUnit to, string expected) =>
        UnitFormatter.Convert(text, from, to).Should().Be(expected);

    // What is no amount gives nothing: the converter empties the other box. "Infinity" and "NaN" are read as
    // numbers, and so are those that a double cannot hold, once converted too.
    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("abc")]
    [InlineData("1.2.3")]
    [InlineData("Infinity")]
    [InlineData("NaN")]
    [InlineData("1e400")]
    [InlineData("1e306")]
    public void Convert_IsEmptyForWhatIsNoAmount(string text) => UnitFormatter.Convert(text, GB, B).Should().BeEmpty();

    // ---- Amounts in MB ------------------------------------------------------------------------------

    [Theory]
    [InlineData(1536d, "1536")]
    [InlineData(1.5d, "1.5")]
    [InlineData(1.005d, "1")]
    [InlineData(1234.567d, "1234.57")]
    [InlineData(0d, "0")]
    [InlineData(-0.001d, "0")]      // not "-0"
    [InlineData(-0.004d, "0")]
    [InlineData(-12.5d, "-12.5")]
    public void Format_HasTwoDecimalsAtMost(double value, string expected) => UnitFormatter.Format(value).Should().Be(expected);

    [Theory]
    [InlineData(500d, "500 MB")]
    [InlineData(1000d, "1000 MB")]
    [InlineData(1000.01d, "0.98 GB")]
    [InlineData(2048d, "2 GB")]
    [InlineData(-1536d, "-1.5 GB")]
    public void FormatFromMb_SwitchesToGbAbove1000(double mb, string expected) => UnitFormatter.FormatFromMb(mb).Should().Be(expected);

    // The lower units come from the MB, not from the rounded GB: 1530.9 MB shows as 1.5 GB but expands to its
    // own number of bytes.
    [Theory]
    [InlineData(1024d, "1 GB / 1024 MB / 1048576 KB / 1073741824 B")]
    [InlineData(1530.9d, "1.5 GB / 1530.9 MB / 1567641.6 KB / 1605264998 B")]
    [InlineData(474.01d, "474.01 MB / 485386.24 KB / 497035510 B")]
    [InlineData(-25.96d, "-25.96 MB / -26583.04 KB / -27221033 B")]
    [InlineData(0d, "0 MB")]
    [InlineData(-0.001d, "0 MB")]
    [InlineData(null, "")]
    public void ExpandFromMb_WritesEveryLowerUnit(double? mb, string expected) => UnitFormatter.ExpandFromMb(mb).Should().Be(expected);

    [Theory]
    [InlineData(1d, 1_049_000L)]
    [InlineData(-1d, -1_049_000L)]
    [InlineData(0d, 0L)]
    [InlineData(1e15, 9_000_000_000_000_000_000L)]      // within what a long holds
    [InlineData(double.PositiveInfinity, 9_000_000_000_000_000_000L)]
    public void RoundedBytesFromMb_IsToTheNearestThousand(double mb, long expected) => UnitFormatter.RoundedBytesFromMb(mb).Should().Be(expected);
}
