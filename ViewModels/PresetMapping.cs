using DiskSpaceTracker.Models.Presets;

namespace DiskSpaceTracker.ViewModels;

/// <summary>Turns the tabs of the Auto panel into a preset, and back.</summary>
internal static class PresetMapping
{
    public static PresetEntry Capture(IReadOnlyList<AutomationTabViewModel> tabs)
    {
        var entry = new PresetEntry();
        foreach (var tab in tabs)
        {
            var c = tab.Conditions;
            entry.Toggles[tab.Kind] = tab.IsActive;
            entry.Tabs[tab.Header] = new PresetTabData
            {
                AllConditions = tab.AllConditions,
                After = new() { Loop = tab.AfterActions.Loop, Bip = tab.AfterActions.Bip, Restart = tab.AfterActions.Restart },
                Conditions = new()
                {
                    WaitTime = new() { Enabled = c.WaitTime.IsEnabled, Time = c.WaitTime.Time },
                    Execute = new() { Enabled = c.Execute.IsEnabled, Path = c.Execute.Path },
                    FileExist = new() { Enabled = c.FileExist.IsEnabled, ShouldExist = c.FileExist.ShouldExist, Path = c.FileExist.Path },
                    FileLocked = new() { Enabled = c.FileLocked.IsEnabled, ShouldBeUsed = c.FileLocked.ShouldBeUsed, Path = c.FileLocked.Path },
                    ProcessExist = new() { Enabled = c.ProcessExist.IsEnabled, ShouldExist = c.ProcessExist.ShouldExist, Name = c.ProcessExist.Name },
                    RegEntry = new()
                    {
                        Enabled = c.Registry.IsEnabled,
                        ShouldExist = c.Registry.ShouldExist,
                        Key = c.Registry.Key,
                        Value = c.Registry.Value,
                        Data = c.Registry.Data,
                    },
                    TextFile = new()
                    {
                        Enabled = c.TextFile.IsEnabled,
                        Path = c.TextFile.Path,
                        Content = c.TextFile.Content,
                        LineNumber = c.TextFile.LineNumber,
                        Comparison = c.TextFile.Comparison,
                    },
                },
            };
        }
        return entry;
    }

    public static void Apply(PresetEntry entry, IReadOnlyList<AutomationTabViewModel> tabs)
    {
        foreach (var tab in tabs)
        {
            // A tab the preset lacks (a hand-edited file) takes the defaults, not whatever it held.
            var data = entry.Tabs.GetValueOrDefault(tab.Header) ?? new PresetTabData();
            var (c, from) = (tab.Conditions, data.Conditions);

            tab.AllConditions = data.AllConditions;
            (tab.AfterActions.Loop, tab.AfterActions.Bip, tab.AfterActions.Restart) = (data.After.Loop, data.After.Bip, data.After.Restart);

            (c.WaitTime.IsEnabled, c.WaitTime.Time) = (from.WaitTime.Enabled, from.WaitTime.Time);
            (c.Execute.IsEnabled, c.Execute.Path) = (from.Execute.Enabled, from.Execute.Path);
            (c.FileExist.IsEnabled, c.FileExist.ShouldExist, c.FileExist.Path) = (from.FileExist.Enabled, from.FileExist.ShouldExist, from.FileExist.Path);
            (c.FileLocked.IsEnabled, c.FileLocked.ShouldBeUsed, c.FileLocked.Path) = (from.FileLocked.Enabled, from.FileLocked.ShouldBeUsed, from.FileLocked.Path);
            (c.ProcessExist.IsEnabled, c.ProcessExist.ShouldExist, c.ProcessExist.Name) = (from.ProcessExist.Enabled, from.ProcessExist.ShouldExist, from.ProcessExist.Name);

            (c.Registry.IsEnabled, c.Registry.ShouldExist) = (from.RegEntry.Enabled, from.RegEntry.ShouldExist);
            (c.Registry.Key, c.Registry.Value, c.Registry.Data) = (from.RegEntry.Key, from.RegEntry.Value, from.RegEntry.Data);

            (c.TextFile.IsEnabled, c.TextFile.Path, c.TextFile.Content) = (from.TextFile.Enabled, from.TextFile.Path, from.TextFile.Content);
            (c.TextFile.LineNumber, c.TextFile.Comparison) = (from.TextFile.LineNumber, from.TextFile.Comparison);
        }

        // Once every field is in place: a trigger may act at once.
        foreach (var tab in tabs) tab.Arm(entry.Toggles[tab.Kind]);
    }
}
