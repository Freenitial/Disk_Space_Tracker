using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Platform.Storage;
using DiskSpaceTracker.ViewModels;
using DiskSpaceTracker.Views;

namespace DiskSpaceTracker.Services;

/// <summary>Opens the dialogs over the main window.</summary>
public sealed class DialogService(IProcessConditionService processes, IClipboardService clipboard) : IDialogService
{
    private static Window? MainWindow => (Application.Current?.ApplicationLifetime as IClassicDesktopStyleApplicationLifetime)?.MainWindow;

    public async Task<string?> PickFileAsync()
    {
        if (MainWindow is not { } window) return null;
        try
        {
            var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions { Title = "Select a file" });
            return files.Count > 0 ? files[0].TryGetLocalPath() : null;
        }
        catch (Exception ex)
        {
            // Windows refused to show its dialog: the path can still be typed.
            await ShowMessageAsync("Browse", $"The file dialog could not be opened: {ex.Message}");
            return null;
        }
    }

    public async Task<string?> PickProcessAsync()
    {
        if (MainWindow is not { } window) return null;
        return await new ProcessPickerWindow { DataContext = new ProcessPickerViewModel(processes) }.ShowDialog<string?>(window);
    }

    public async Task ShowMessageAsync(string title, string message)
    {
        if (MainWindow is { } window) await new MessageWindow(title, message).ShowDialog(window);
    }

    public async Task ShowReportAsync(string content)
    {
        if (MainWindow is { } window) await new ReportWindow { DataContext = new ReportWindowViewModel(clipboard, content) }.ShowDialog(window);
    }
}
