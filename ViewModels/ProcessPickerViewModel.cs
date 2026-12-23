using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels;

/// <summary>The process picker: the running programs, and those of them whose name holds the text searched.</summary>
public sealed partial class ProcessPickerViewModel : ViewModelBase
{
    private readonly IProcessConditionService _processes;

    /// <summary>The programs when they were last listed: a search looks here, not at the processes again.</summary>
    private IReadOnlyList<ProcessGroup> _all = [];

    public ProcessPickerViewModel(IProcessConditionService processes)
    {
        _processes = processes;
        Refresh();
    }

    public ObservableCollection<ProcessGroup> Items { get; } = [];

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ProcessGroup? SelectedItem { get; set; }

    /// <summary>List the running programs again.</summary>
    [RelayCommand]
    public void Refresh()
    {
        _all = _processes.ListProcesses();
        Filter();
    }

    partial void OnSearchChanged(string value) => Filter();

    private void Filter()
    {
        var search = Search.Trim();
        Items.Clear();
        foreach (var item in _all.Where(item => item.Name.Contains(search, StringComparison.OrdinalIgnoreCase))) Items.Add(item);
        // The first match is ready for Enter.
        SelectedItem = search.Length > 0 ? Items.FirstOrDefault() : null;
    }
}
