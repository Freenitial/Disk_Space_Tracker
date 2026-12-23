using System.Globalization;
using Avalonia.Data.Converters;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Converters;

/// <summary>The color of the state in the title bar: green while a session runs, yellow while it is paused, gray otherwise.</summary>
public sealed class StatusColorConverter : IValueConverter
{
    private static readonly IBrush Started = new ImmutableSolidColorBrush(Color.FromRgb(46, 204, 113));
    private static readonly IBrush Paused = new ImmutableSolidColorBrush(Color.FromRgb(241, 196, 15));
    private static readonly IBrush Reset = new ImmutableSolidColorBrush(Color.FromRgb(190, 190, 190));

    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => value switch
    {
        RunState.Started => Started,
        RunState.Paused => Paused,
        _ => Reset,
    };

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) => throw new NotSupportedException();
}
