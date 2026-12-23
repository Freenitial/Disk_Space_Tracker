using CommunityToolkit.Mvvm.ComponentModel;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"Registry entry": whether a key is there, with a value name and its data if need be.</summary>
public sealed partial class RegistryConditionViewModel : ConditionViewModelBase
{
    [ObservableProperty]
    public partial string Key { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Value { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string Data { get; set; } = string.Empty;

    /// <summary>✓: it should be there; ✗: it should not.</summary>
    [ObservableProperty]
    public partial bool ShouldExist { get; set; } = true;
}
