using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using DiskSpaceTracker.Models.Presets;
using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels;

/// <summary>
/// The "Presets" menu: the names of the presets, applying and deleting one, and "Save current…", whose name is
/// typed in the menu itself. presets.json is read again before each change: another instance may have written it.
/// </summary>
public sealed partial class PresetSelectorViewModel(IPresetStore store, IDialogService dialogs, IReadOnlyList<AutomationTabViewModel> tabs) : ViewModelBase
{
    public ObservableCollection<string> PresetNames { get; } = [];

    /// <summary>
    /// List the presets again, in alphabetical order. A file that cannot be read gives none (the log says why):
    /// applying, saving or deleting a preset tells the user.
    /// </summary>
    public void Reload()
    {
        PresetNames.Clear();
        try
        {
            foreach (var name in store.Load().Items.Keys.Where(static name => !string.IsNullOrWhiteSpace(name)).Order(StringComparer.OrdinalIgnoreCase))
                PresetNames.Add(name);
        }
        catch
        {
            // None.
        }
        OnPropertyChanged(nameof(NameExists));
        OnPropertyChanged(nameof(SaveLabel));
    }

    /// <summary>Apply a preset to the tabs.</summary>
    [RelayCommand]
    public async Task ApplyAsync(string name)
    {
        if (await LoadOrTellAsync($"Preset '{name}' could not be applied") is not { } data) return;
        if (data.Items.TryGetValue(name, out var entry))
        {
            PresetMapping.Apply(entry, tabs);
            return;
        }
        // Deleted from presets.json meanwhile (another instance, a hand edit): say so, show the file's list.
        Reload();
        await dialogs.ShowMessageAsync("Presets", $"Preset '{name}' is no longer in presets.json.");
    }

    /// <summary>Delete a preset (the menu asks for a second click first).</summary>
    [RelayCommand]
    public async Task DeleteAsync(string name)
    {
        var failure = $"Preset '{name}' could not be deleted";
        if (await LoadOrTellAsync(failure) is not { } data) return;
        data.Items.Remove(name);
        await SaveOrTellAsync(data, failure);
        Reload();
    }

    // ---- Save current… ------------------------------------------------------------------------------

    /// <summary>Whether the menu shows the name box in place of the "Save current…" button.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameExists), nameof(SaveLabel))]
    public partial bool IsNaming { get; set; }

    /// <summary>The name typed for the preset to save.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NameExists), nameof(SaveLabel))]
    [NotifyCanExecuteChangedFor(nameof(ConfirmSaveCommand))]
    public partial string NewName { get; set; } = string.Empty;

    /// <summary>Whether saving replaces a preset: the button then says so.</summary>
    public bool NameExists => IsNaming && PresetNames.Contains(NewName.Trim(), StringComparer.OrdinalIgnoreCase);

    public string SaveLabel => NameExists ? "Overwrite" : "Save";

    /// <summary>Show the name box, empty.</summary>
    [RelayCommand]
    private void BeginSave() => (NewName, IsNaming) = (string.Empty, true);

    /// <summary>Show the button again.</summary>
    public void CancelSave() => (IsNaming, NewName) = (false, string.Empty);

    private bool CanConfirmSave() => !string.IsNullOrWhiteSpace(NewName);

    /// <summary>Save the tabs under the name typed (without the spaces around it), over the preset that has it if any.</summary>
    [RelayCommand(CanExecute = nameof(CanConfirmSave))]
    private async Task ConfirmSaveAsync()
    {
        var name = NewName.Trim();
        var failure = $"Preset '{name}' could not be saved";
        if (await LoadOrTellAsync(failure) is not { } data) return;
        // Over a preset whose name differs only by case, the name takes the new spelling.
        data.Items.Remove(name);
        data.Items[name] = PresetMapping.Capture(tabs);
        // A save that failed leaves the name in place, to try again.
        if (await SaveOrTellAsync(data, failure)) CancelSave();
        Reload();
    }

    // ---- The file -----------------------------------------------------------------------------------

    /// <summary>
    /// Read the presets; when the file cannot be read, say so and give null: saving over it would lose the
    /// presets it holds.
    /// </summary>
    private async Task<PresetData?> LoadOrTellAsync(string failure)
    {
        try
        {
            return store.Load();
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Presets", $"{failure}: presets.json could not be read ({ex.Message})");
            return null;
        }
    }

    /// <summary>
    /// Write the presets; false, once said so, when they cannot be written (presets.json is next to the
    /// executable, which may be in a read-only folder).
    /// </summary>
    private async Task<bool> SaveOrTellAsync(PresetData data, string failure)
    {
        try
        {
            store.Save(data);
            return true;
        }
        catch (Exception ex)
        {
            await dialogs.ShowMessageAsync("Presets", $"{failure}: {ex.Message}");
            return false;
        }
    }
}
