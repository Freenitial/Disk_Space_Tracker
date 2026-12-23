using CommunityToolkit.Mvvm.ComponentModel;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"File exist": whether a file or a folder is there. Wildcards are supported in the last part.</summary>
public sealed partial class FileExistConditionViewModel(IDialogService dialogs) : PathConditionViewModel(dialogs)
{
    /// <summary>✓: it should be there; ✗: it should not.</summary>
    [ObservableProperty]
    public partial bool ShouldExist { get; set; } = true;
}
