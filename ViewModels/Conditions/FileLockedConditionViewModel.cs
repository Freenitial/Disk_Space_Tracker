using CommunityToolkit.Mvvm.ComponentModel;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"File locked": whether another program uses a file. Wildcards are supported in the last part.</summary>
public sealed partial class FileLockedConditionViewModel(IDialogService dialogs) : PathConditionViewModel(dialogs)
{
    /// <summary>✓: it should be in use; ✗: it should not.</summary>
    [ObservableProperty]
    public partial bool ShouldBeUsed { get; set; } = true;
}
