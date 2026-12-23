using CommunityToolkit.Mvvm.ComponentModel;
using DiskSpaceTracker.Helpers;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.ViewModels;

/// <summary>
/// The unit converter: two boxes with a unit each, one the conversion of the other. The box typed in, or
/// focused, last is the source; the other one follows it and the units.
/// </summary>
public sealed partial class UnitConverterViewModel : ViewModelBase
{
    private bool _fromLeft = true;
    private bool _converting;

    public SpaceUnit[] Units { get; } = Enum.GetValues<SpaceUnit>();

    [ObservableProperty]
    public partial string Left { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Right { get; set; } = string.Empty;

    [ObservableProperty]
    public partial SpaceUnit LeftUnit { get; set; } = SpaceUnit.MB;

    [ObservableProperty]
    public partial SpaceUnit RightUnit { get; set; } = SpaceUnit.GB;

    /// <summary>A box took the focus: a change of unit then keeps its number.</summary>
    public void SetSource(bool left) => _fromLeft = left;

    // The text tells which box is typed in, not the focus: Paste, from the menu, does not give it.
    partial void OnLeftChanged(string value) => OnTyped(left: true);
    partial void OnRightChanged(string value) => OnTyped(left: false);
    partial void OnLeftUnitChanged(SpaceUnit value) => Convert();
    partial void OnRightUnitChanged(SpaceUnit value) => Convert();

    private void OnTyped(bool left)
    {
        if (_converting) return;
        _fromLeft = left;
        Convert();
    }

    private void Convert()
    {
        _converting = true;
        try
        {
            if (_fromLeft) Right = UnitFormatter.Convert(Left, LeftUnit, RightUnit);
            else Left = UnitFormatter.Convert(Right, RightUnit, LeftUnit);
        }
        finally
        {
            _converting = false;
        }
    }
}
