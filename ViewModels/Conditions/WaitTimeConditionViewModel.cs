using CommunityToolkit.Mvvm.ComponentModel;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"Wait time": a duration, and the countdown shown next to it.</summary>
public sealed partial class WaitTimeConditionViewModel : ConditionViewModelBase
{
    [ObservableProperty]
    public partial string Time { get; set; } = string.Empty;

    /// <summary>The time left, written by the engine.</summary>
    [ObservableProperty]
    public partial string Countdown { get; set; } = string.Empty;
}
