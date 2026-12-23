using System.Globalization;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Helpers;

/// <summary>Writes amounts of space, given in MB, and converts typed ones. Numbers have a decimal point, whatever the culture.</summary>
public static class UnitFormatter
{
    private const double Kilo = 1024d;

    /// <summary>An amount in MB, or in GB above 1,000 MB.</summary>
    public static string FormatFromMb(double mb) => Math.Abs(mb) > 1000d ? $"{Format(mb / Kilo)} GB" : $"{Format(mb)} MB";

    /// <summary>A number with two decimals at most, without trailing zeros.</summary>
    public static string Format(double value)
    {
        var rounded = Math.Round(value, 2);
        // A small negative number rounds to -0, which would be written so.
        return rounded == 0d ? "0" : rounded.ToString("0.##", CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// An amount in MB as the window shows it, followed by the same in every lower unit: "1.5 GB / 1530.9 MB /
    /// 1567641.6 KB / 1605264998 B". Each is computed from the MB, not from the text before it; empty when
    /// there is no amount.
    /// </summary>
    public static string ExpandFromMb(double? mb)
    {
        if (mb is not { } value) return string.Empty;
        if (Math.Round(value, 2) == 0d) return "0 MB";

        var inMb = Math.Abs(value) > 1000d ? $" / {Format(value)} MB" : string.Empty;
        return $"{FormatFromMb(value)}{inMb} / {Format(value * Kilo)} KB / {Format(Math.Round(value * Kilo * Kilo))} B";
    }

    /// <summary>An amount in MB as bytes, rounded to the nearest thousand (within what a long holds: 9 EB).</summary>
    public static long RoundedBytesFromMb(double mb) =>
        (long)Math.Clamp(Math.Round(mb * Kilo * Kilo / 1000d), -9e15, 9e15) * 1000L;

    /// <summary>
    /// Convert a typed amount (a comma or a point starts its decimals; spaces may separate its thousands).
    /// The result is in plain digits, never "4.66E-07": a small one keeps seven of them, down to one byte.
    /// Empty when the text is no amount.
    /// </summary>
    public static string Convert(string text, SpaceUnit from, SpaceUnit to)
    {
        var typed = string.Concat(text.Where(static c => !char.IsWhiteSpace(c))).Replace(',', '.');
        if (!double.TryParse(typed, NumberStyles.Float, CultureInfo.InvariantCulture, out var amount)) return string.Empty;

        var value = amount * Math.Pow(Kilo, from - to);
        // "Infinity", "NaN" and 1e400 are read as numbers, too.
        if (!double.IsFinite(value)) return string.Empty;
        if (value == 0d) return "0";

        // One byte is 0.001 KB, 0.000001 MB or 0.000000001 GB: more decimals would mean nothing.
        var finest = 3 * (int)to;
        var size = Math.Abs(value);
        var decimals = Math.Min(finest, size >= 1d ? 6 : 7 + (int)Math.Floor(-Math.Log10(size)));
        var result = value.ToString($"F{decimals}", CultureInfo.InvariantCulture);
        if (decimals > 0) result = result.TrimEnd('0').TrimEnd('.');
        return result is "-0" ? "0" : result;
    }
}
