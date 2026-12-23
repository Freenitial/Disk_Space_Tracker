using CommunityToolkit.Mvvm.ComponentModel;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.ViewModels;

/// <summary>What follows the firing of a trigger.</summary>
public sealed partial class AfterActionsViewModel(AutomationTriggerKind kind) : ViewModelBase
{
    /// <summary>Stay armed.</summary>
    [ObservableProperty]
    public partial bool Loop { get; set; }

    /// <summary>Play a sound.</summary>
    [ObservableProperty]
    public partial bool Bip { get; set; }

    /// <summary>Start a session after the reset.</summary>
    [ObservableProperty]
    public partial bool Restart { get; set; }

    /// <summary>Whether the tab has the Restart box: that of Reset only.</summary>
    public bool ShowRestart { get; } = kind == AutomationTriggerKind.Reset;
}
