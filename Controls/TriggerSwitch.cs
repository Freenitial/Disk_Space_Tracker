using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls.Primitives;

namespace DiskSpaceTracker.Controls;

/// <summary>A switch with a caption at its left (<c>Styles/ControlStyles.axaml</c> draws it).</summary>
public sealed class TriggerSwitch : ToggleButton
{
    public static readonly StyledProperty<string> CaptionProperty =
        AvaloniaProperty.Register<TriggerSwitch, string>(nameof(Caption), string.Empty);

    public string Caption
    {
        get => GetValue(CaptionProperty);
        set => SetValue(CaptionProperty, value);
    }

    // Not the ToggleButton of the theme.
    protected override Type StyleKeyOverride => typeof(TriggerSwitch);

    // The caption is not the content: a screen reader takes the name.
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == CaptionProperty)
            AutomationProperties.SetName(this, Caption);
    }
}
