namespace DiskSpaceTracker.Services;

/// <summary>The windows a view-model can open over the main one, without knowing any.</summary>
public interface IDialogService
{
    /// <summary>Choose a file; null when cancelled (a folder's path is typed by hand).</summary>
    Task<string?> PickFileAsync();

    /// <summary>Choose a running process; its name without ".exe", or null when cancelled.</summary>
    Task<string?> PickProcessAsync();

    /// <summary>Show a message until it is closed.</summary>
    Task ShowMessageAsync(string title, string message);

    /// <summary>Show the report until it is closed.</summary>
    Task ShowReportAsync(string content);
}
