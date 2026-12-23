using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.Services;

/// <summary>Copies through the main window: Avalonia's clipboard belongs to one.</summary>
public sealed class ClipboardService(ILogService log) : IClipboardService
{
    public async Task SetTextAsync(string text)
    {
        if (Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime { MainWindow.Clipboard: { } clipboard }) return;
        try
        {
            await clipboard.SetTextAsync(text);
        }
        catch (Exception ex)
        {
            // Another program holds the clipboard: Avalonia gives up after a few attempts.
            log.Log(LogMode.Error, $"Copy failed: {ex.Message}");
        }
    }
}
