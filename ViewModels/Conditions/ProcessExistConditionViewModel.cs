using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"Process exist": whether a program runs, by its name (wildcards are supported) or its process ID.</summary>
public sealed partial class ProcessExistConditionViewModel(IDialogService dialogs) : ConditionViewModelBase
{
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>✓: it should run; ✗: it should not.</summary>
    [ObservableProperty]
    public partial bool ShouldExist { get; set; } = true;

    [RelayCommand]
    private async Task BrowseAsync() => Name = await dialogs.PickProcessAsync() ?? Name;
}
