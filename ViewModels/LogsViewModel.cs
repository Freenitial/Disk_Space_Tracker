using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.ViewModels;

/// <summary>The log: its last <see cref="MaxEntries"/> entries, the newest first, and whether the sidebar shows.</summary>
public sealed partial class LogsViewModel : ViewModelBase
{
    public const int MaxEntries = 1000;

    public ObservableCollection<LogEntry> Entries { get; } = [];

    [ObservableProperty]
    public partial bool IsVisible { get; set; }

    /// <summary>Add an entry; the oldest one goes when there are too many.</summary>
    public void Append(LogEntry entry)
    {
        Entries.Insert(0, entry);
        if (Entries.Count > MaxEntries) Entries.RemoveAt(MaxEntries);
    }

    /// <summary>The "Logs" button.</summary>
    [RelayCommand]
    private void Toggle() => IsVisible = !IsVisible;
}
