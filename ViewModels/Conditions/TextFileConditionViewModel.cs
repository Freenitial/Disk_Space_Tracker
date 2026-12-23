using CommunityToolkit.Mvvm.ComponentModel;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"Analyze text file": whether lines of a file compare with a text.</summary>
public sealed partial class TextFileConditionViewModel(IDialogService dialogs) : PathConditionViewModel(dialogs)
{
    /// <summary>The text to look for.</summary>
    [ObservableProperty]
    public partial string Content { get; set; } = string.Empty;

    /// <summary>The lines to look at (see <see cref="Helpers.LineSelectorParser"/>); every line when empty.</summary>
    [ObservableProperty]
    public partial string LineNumber { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ComparisonOperator Comparison { get; set; } = ComparisonOperator.Equal;
}
