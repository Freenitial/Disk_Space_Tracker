using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels;

/// <summary>
/// Backing for the "Presets" menu button. Provides the list of saved presets, the name editor of
/// "Save current…" (typed in the menu itself), the "Delete" command, and translates between the live
/// <see cref="AutomationPanelViewModel"/> and the on-disk <see cref="PresetEntry"/> DTO.
/// </summary>
public sealed partial class PresetSelectorViewModel : ViewModelBase
{
    private readonly IPresetStore _store;
    private readonly IDialogService _dialogs;

    private AutomationPanelViewModel? _panel;

    public PresetSelectorViewModel(IPresetStore store, IDialogService dialogs)
    {
        _store = store;
        _dialogs = dialogs;
    }

    public ObservableCollection<string> PresetNames { get; } = new();

    /// <summary>Bind the selector to the live panel — wire-up done after both view-models exist.</summary>
    public void BindPanel(AutomationPanelViewModel panel)
    {
        _panel = panel;
        Reload();
    }

    /// <summary>
    /// Refresh the preset list from disk. A file that cannot be read gives an empty list (the store
    /// logs why); applying, saving or deleting a preset reads it again and tells the user.
    /// </summary>
    public void Reload()
    {
        PresetNames.Clear();
        try
        {
            var data = _store.Load();
            foreach (var name in data.Items.Keys.Where(static n => !string.IsNullOrWhiteSpace(n))
                         .OrderBy(static n => n, StringComparer.OrdinalIgnoreCase))
                PresetNames.Add(name);
        }
        catch (Exception)
        {
            // An empty list.
        }
        finally
        {
            OnPropertyChanged(nameof(NameExists));
            OnPropertyChanged(nameof(SaveLabel));
        }
    }

    /// <summary>
    /// Read the presets; when the file cannot be read, say so and give null (saving over it would lose
    /// the presets it holds).
    /// </summary>
    private async Task<PresetData?> LoadOrTellAsync(string failure)
    {
        try
        {
            return _store.Load();
        }
        catch (Exception ex)
        {
            await _dialogs.ShowMessageAsync("Presets", $"{failure}: presets.json could not be read ({ex.Message})");
            return null;
        }
    }

    /// <summary>Apply a named preset to the live panel.</summary>
    [RelayCommand]
    public async Task ApplyAsync(string? name)
    {
        if (_panel is null || string.IsNullOrEmpty(name)) return;
        if (await LoadOrTellAsync($"Preset '{name}' could not be applied") is not { } data) return;
        if (!data.Items.TryGetValue(name, out var entry))
        {
            // Deleted from presets.json meanwhile (another instance, a hand edit): say so, show the file's list.
            Reload();
            await _dialogs.ShowMessageAsync("Presets", $"Preset '{name}' is no longer in presets.json.");
            return;
        }
        ApplyEntry(_panel, entry);
    }

    /// <summary>True while the menu shows the name editor of "Save current…" in place of the button.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameExists))]
    [NotifyPropertyChangedFor(nameof(SaveLabel))]
    public partial bool IsNaming { get; set; }

    /// <summary>The name typed in the menu for the preset to save.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameExists))]
    [NotifyPropertyChangedFor(nameof(SaveLabel))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmSaveCommand))]
    public partial string NewName { get; set; } = string.Empty;

    /// <summary>True when saving under <see cref="NewName"/> replaces a preset: the menu says so.</summary>
    public bool NameExists
    {
        get
        {
            if (!IsNaming) return false;
            var name = NewName.Trim();
            return PresetNames.Any(n => string.Equals(n, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    /// <summary>The caption of the menu's save button: "Overwrite" over an existing preset.</summary>
    public string SaveLabel => NameExists ? "Overwrite" : "Save";

    /// <summary>Show the name editor in the menu.</summary>
    [RelayCommand]
    private void BeginSave()
    {
        NewName = string.Empty;
        IsNaming = true;
    }

    /// <summary>Close the name editor without saving.</summary>
    [RelayCommand]
    public void CancelSave()
    {
        IsNaming = false;
        NewName = string.Empty;
    }

    private bool CanConfirmSave() => !string.IsNullOrWhiteSpace(NewName);

    /// <summary>
    /// Save the current panel state under the typed name (spaces around it dropped). A preset of that
    /// name is replaced: the button said "Overwrite".
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanConfirmSave))]
    private async Task ConfirmSaveAsync()
    {
        var name = NewName.Trim();
        if (_panel is null || name.Length == 0) return;

        if (await LoadOrTellAsync($"Preset '{name}' could not be saved") is not { } data) return;
        // Over a preset whose name differs only by case, the name takes the new spelling.
        data.Items.Remove(name);
        data.Items[name] = SnapshotEntry(_panel);
        await SaveAsync(data, $"Preset '{name}' could not be saved");
        Reload();
        CancelSave();
    }

    /// <summary>Delete a named preset (the menu asks for a second click first).</summary>
    [RelayCommand]
    public async Task DeleteAsync(string? name)
    {
        if (string.IsNullOrEmpty(name)) return;
        if (await LoadOrTellAsync($"Preset '{name}' could not be deleted") is not { } data) return;
        data.Items.Remove(name);
        await SaveAsync(data, $"Preset '{name}' could not be deleted");
        Reload();
    }

    /// <summary>
    /// Write the presets, telling the user when that fails (presets.json sits next to the executable,
    /// which may be in a read-only folder) instead of letting the exception end the application.
    /// </summary>
    private async Task SaveAsync(PresetData data, string failure)
    {
        try
        {
            _store.Save(data);
        }
        catch (Exception ex)
        {
            await _dialogs.ShowMessageAsync("Presets", $"{failure}: {ex.Message}");
        }
    }

    private static PresetEntry SnapshotEntry(AutomationPanelViewModel panel)
    {
        var entry = new PresetEntry
        {
            Toggles = new PresetTriggerToggles
            {
                Start = panel.TabFor(AutomationTriggerKind.Start).IsActive,
                Pause = panel.TabFor(AutomationTriggerKind.Pause).IsActive,
                Resume = panel.TabFor(AutomationTriggerKind.Resume).IsActive,
                Reset = panel.TabFor(AutomationTriggerKind.Reset).IsActive,
            },
        };

        foreach (var tab in panel.Tabs)
        {
            entry.Tabs[tab.Kind.DisplayName()] = new PresetTabData
            {
                AllConditions = tab.AllConditions,
                After = new PresetAfterActions
                {
                    Loop = tab.AfterActions.Loop,
                    Bip = tab.AfterActions.Bip,
                    Restart = tab.AfterActions.Restart,
                },
                Conditions = new PresetConditions
                {
                    WaitTime = new PresetWaitTime
                    {
                        Enabled = tab.Conditions.WaitTime.IsEnabled,
                        Time = tab.Conditions.WaitTime.Time,
                    },
                    Execute = new PresetExecute
                    {
                        Enabled = tab.Conditions.Execute.IsEnabled,
                        Path = tab.Conditions.Execute.Path,
                    },
                    FileExist = new PresetFileExist
                    {
                        Enabled = tab.Conditions.FileExist.IsEnabled,
                        ShouldExist = tab.Conditions.FileExist.ShouldExist,
                        Path = tab.Conditions.FileExist.Path,
                    },
                    FileLocked = new PresetFileLocked
                    {
                        Enabled = tab.Conditions.FileLocked.IsEnabled,
                        ShouldBeUsed = tab.Conditions.FileLocked.ShouldBeUsed,
                        Path = tab.Conditions.FileLocked.Path,
                    },
                    ProcessExist = new PresetProcessExist
                    {
                        Enabled = tab.Conditions.ProcessExist.IsEnabled,
                        ShouldExist = tab.Conditions.ProcessExist.ShouldExist,
                        Name = tab.Conditions.ProcessExist.Name,
                    },
                    RegEntry = new PresetRegEntry
                    {
                        Enabled = tab.Conditions.Registry.IsEnabled,
                        ShouldExist = tab.Conditions.Registry.ShouldExist,
                        Key = tab.Conditions.Registry.Key,
                        Value = tab.Conditions.Registry.Value,
                        Data = tab.Conditions.Registry.Data,
                    },
                    TextFile = new PresetTextFile
                    {
                        Enabled = tab.Conditions.TextFile.IsEnabled,
                        Path = tab.Conditions.TextFile.Path,
                        Content = tab.Conditions.TextFile.Content,
                        LineNumber = tab.Conditions.TextFile.LineNumber,
                        Comparison = tab.Conditions.TextFile.Comparison,
                    },
                },
            };
        }
        return entry;
    }

    private static void ApplyEntry(AutomationPanelViewModel panel, PresetEntry entry)
    {
        panel.TabFor(AutomationTriggerKind.Start).IsActive = entry.Toggles.Start;
        panel.TabFor(AutomationTriggerKind.Pause).IsActive = entry.Toggles.Pause;
        panel.TabFor(AutomationTriggerKind.Resume).IsActive = entry.Toggles.Resume;
        panel.TabFor(AutomationTriggerKind.Reset).IsActive = entry.Toggles.Reset;

        foreach (var tab in panel.Tabs)
        {
            // A tab the preset lacks (a hand-edited file) takes the defaults, not whatever it held.
            if (!entry.Tabs.TryGetValue(tab.Kind.DisplayName(), out var t)) t = new PresetTabData();

            tab.AllConditions = t.AllConditions;
            tab.AfterActions.Loop = t.After.Loop;
            tab.AfterActions.Bip = t.After.Bip;
            tab.AfterActions.Restart = t.After.Restart;

            tab.Conditions.WaitTime.IsEnabled = t.Conditions.WaitTime.Enabled;
            tab.Conditions.WaitTime.Time = t.Conditions.WaitTime.Time;

            tab.Conditions.Execute.IsEnabled = t.Conditions.Execute.Enabled;
            tab.Conditions.Execute.Path = t.Conditions.Execute.Path;

            tab.Conditions.FileExist.IsEnabled = t.Conditions.FileExist.Enabled;
            tab.Conditions.FileExist.ShouldExist = t.Conditions.FileExist.ShouldExist;
            tab.Conditions.FileExist.Path = t.Conditions.FileExist.Path;

            tab.Conditions.FileLocked.IsEnabled = t.Conditions.FileLocked.Enabled;
            tab.Conditions.FileLocked.ShouldBeUsed = t.Conditions.FileLocked.ShouldBeUsed;
            tab.Conditions.FileLocked.Path = t.Conditions.FileLocked.Path;

            tab.Conditions.ProcessExist.IsEnabled = t.Conditions.ProcessExist.Enabled;
            tab.Conditions.ProcessExist.ShouldExist = t.Conditions.ProcessExist.ShouldExist;
            tab.Conditions.ProcessExist.Name = t.Conditions.ProcessExist.Name;

            tab.Conditions.Registry.IsEnabled = t.Conditions.RegEntry.Enabled;
            tab.Conditions.Registry.ShouldExist = t.Conditions.RegEntry.ShouldExist;
            tab.Conditions.Registry.Key = t.Conditions.RegEntry.Key;
            tab.Conditions.Registry.Value = t.Conditions.RegEntry.Value;
            tab.Conditions.Registry.Data = t.Conditions.RegEntry.Data;

            tab.Conditions.TextFile.IsEnabled = t.Conditions.TextFile.Enabled;
            tab.Conditions.TextFile.Path = t.Conditions.TextFile.Path;
            tab.Conditions.TextFile.Content = t.Conditions.TextFile.Content;
            tab.Conditions.TextFile.LineNumber = t.Conditions.TextFile.LineNumber;
            tab.Conditions.TextFile.Comparison = t.Conditions.TextFile.Comparison;
        }

        // Every trigger the preset arms starts afresh, one that was armed already too (its wait, its
        // latch, a finished command): the switches were set before the fields they check.
        foreach (var tab in panel.Tabs)
        {
            if (tab.IsActive) tab.Rearm();
        }
    }
}
