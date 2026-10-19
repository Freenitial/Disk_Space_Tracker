using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls.Primitives;

namespace DiskSpaceTracker.Controls;

/// <summary>
/// Caption followed by a pill-shaped switch. The visual is fully described by the control template
/// (see <c>Styles/ControlStyles.axaml</c>): a green track with the knob on the right when checked, a
/// dark track with the knob on the left when unchecked.
/// </summary>
public sealed class TriggerSwitch : ToggleButton
{
    /// <summary>Text rendered to the left of the glyphs.</summary>
    public static readonly StyledProperty<string> CaptionProperty =
        AvaloniaProperty.Register<TriggerSwitch, string>(nameof(Caption), string.Empty);

    public string Caption
    {
        get => GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    protected override Type StyleKeyOverride => typeof(TriggerSwitch);

    // The caption is not the content: give it to screen readers and UI automation as the name.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CaptionProperty)
            AutomationProperties.SetName(this, Caption);
    }
}
