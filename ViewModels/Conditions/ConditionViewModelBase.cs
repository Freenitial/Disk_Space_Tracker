using CommunityToolkit.Mvvm.ComponentModel;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>Base of the seven conditions.</summary>
public abstract partial class ConditionViewModelBase : ViewModelBase
{
    /// <summary>The box that ticks the condition: the others are not looked at.</summary>
    [ObservableProperty]
    public partial bool IsEnabled { get; set; }
}
