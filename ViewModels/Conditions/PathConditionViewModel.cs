using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>Base of the conditions about a file: its path, typed or chosen with Browse.</summary>
public abstract partial class PathConditionViewModel(IDialogService dialogs) : ConditionViewModelBase
{
    [ObservableProperty]
    public partial string Path { get; set; } = string.Empty;

    [RelayCommand]
    private async Task BrowseAsync() => Path = await dialogs.PickFileAsync() ?? Path;
}
