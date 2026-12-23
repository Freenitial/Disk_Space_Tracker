namespace DiskSpaceTracker.Services;

/// <summary>Copies text, for view-models that know no window.</summary>
public interface IClipboardService
{
    /// <summary>Copy the text; a copy that fails says so in the log.</summary>
    Task SetTextAsync(string text);
}
