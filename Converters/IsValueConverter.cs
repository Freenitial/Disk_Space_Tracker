using System.Globalization;
using Avalonia.Data;
using Avalonia.Data.Converters;

namespace DiskSpaceTracker.Converters;

/// <summary>
/// For a group of radio buttons bound to one property: each is checked when the property has the value given
/// as its parameter, and gives it that value when it becomes checked.
/// </summary>
public sealed class IsValueConverter : IValueConverter
{
    public object Convert(object? value, Type targetType, object? parameter, CultureInfo culture) => Equals(value, parameter);

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is true ? parameter : BindingOperations.DoNothing;
}
