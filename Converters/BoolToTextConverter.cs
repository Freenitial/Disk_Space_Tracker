using System.Globalization;
using Avalonia.Data.Converters;

namespace DiskSpaceTracker.Converters;

/// <summary>One text or another: the caption of a button that opens and closes a panel.</summary>
public sealed class BoolToTextConverter : IValueConverter
{
    public string True { get; set; } = string.Empty;
    public string False { get; set; } = string.Empty;

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value is true ? True : False;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
