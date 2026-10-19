using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Input.Platform;
using Microsoft.Extensions.Logging;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Clipboard wrapper. Avalonia's clipboard is reachable from any <see cref="TopLevel"/>; we
/// pick the main window from the desktop lifetime so view-models can copy without holding
/// a reference to a specific view.
/// </summary>
public sealed class ClipboardService : IClipboardService
{
    private readonly ILogger<ClipboardService> _logger;

    public ClipboardService(ILogger<ClipboardService> logger) => _logger = logger;

    public async Task SetTextAsync(string text)
    {
        var clipboard = ResolveClipboard();
        if (clipboard is null) return;
        try
        {
            // No ConfigureAwait(false): the clipboard is UI-thread-affine, so the continuation must
            // stay on the captured (UI) synchronization context.
            await clipboard.SetTextAsync(text);
        }
        catch (Exception ex)
        {
            // Another program holding the clipboard makes Avalonia give up after a few attempts: a
            // copy that fails must not end the application (the copy commands are async void).
            _logger.LogWarning(ex, "Copy to the clipboard failed");
        }
    }

    private static IClipboard? ResolveClipboard()
    {
        if (Application.Current?.ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = desktop.MainWindow;
            if (window is null) return null;
            return TopLevel.GetTopLevel(window)?.Clipboard;
        }
        return null;
    }
}
