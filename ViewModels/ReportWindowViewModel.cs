using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels;

/// <summary>The report window: its text, and the button that copies it.</summary>
public sealed partial class ReportWindowViewModel(IClipboardService clipboard, string content) : ViewModelBase
{
    public string Content { get; } = content;

    [RelayCommand]
    private Task CopyAsync() => clipboard.SetTextAsync(Content);
}
