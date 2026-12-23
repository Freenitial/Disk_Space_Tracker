using System.Text.Json.Serialization;
using DiskSpaceTracker.Json;

namespace DiskSpaceTracker.Models.Presets;

/// <summary>
/// What presets.json holds. Every property has a default, for a file edited by hand or written by another
/// version: a missing or null one takes it.
/// </summary>
public sealed class PresetData
{
    /// <summary>The presets by name. Names ignore case, as the menu lists them: "Backup" and "backup"
    /// are one preset (of two in a hand-edited file, the later one is kept).</summary>
    public Dictionary<string, PresetEntry> Items { get; set => field = IgnoringCase(value); } = IgnoringCase<PresetEntry>(null);

    /// <summary>
    /// Drop the entries a hand-edited file left null (<c>"name": null</c>). Every other null becomes
    /// its property's default through the setters, so a loaded preset never holds a null.
    /// </summary>
    public PresetData WithoutNullEntries()
    {
        foreach (var name in Items.Where(static p => p.Value is null).Select(static p => p.Key).ToList())
            Items.Remove(name);
        foreach (var entry in Items.Values)
        {
            foreach (var tab in entry.Tabs.Where(static p => p.Value is null).Select(static p => p.Key).ToList())
                entry.Tabs.Remove(tab);
        }
        return this;
    }

    /// <summary>A copy of <paramref name="source"/> whose keys ignore case (the later of two keys that
    /// differ only by case wins), or an empty one.</summary>
    internal static Dictionary<string, T> IgnoringCase<T>(Dictionary<string, T>? source)
    {
        var result = new Dictionary<string, T>(StringComparer.OrdinalIgnoreCase);
        if (source is null) return result;
        foreach (var (key, value) in source)
        {
            result.Remove(key);
            result[key] = value;
        }
        return result;
    }
}

/// <summary>A preset: which triggers it arms, and their settings by the name of their tab.</summary>
public sealed class PresetEntry
{
    public PresetTriggerToggles Toggles { get; set => field = value ?? new(); } = new();
    public Dictionary<string, PresetTabData> Tabs { get; set => field = PresetData.IgnoringCase(value); } = PresetData.IgnoringCase<PresetTabData>(null);
}

/// <summary>The four "Auto-Trigger" switches.</summary>
public sealed class PresetTriggerToggles
{
    public bool Start { get; set; }
    public bool Pause { get; set; }
    public bool Resume { get; set; }
    public bool Reset { get; set; }

    /// <summary>The switch of a trigger (an indexer is not written to the file).</summary>
    public bool this[AutomationTriggerKind kind]
    {
        get => kind switch
        {
            AutomationTriggerKind.Start => Start,
            AutomationTriggerKind.Pause => Pause,
            AutomationTriggerKind.Resume => Resume,
            _ => Reset,
        };
        set
        {
            switch (kind)
            {
                case AutomationTriggerKind.Start: Start = value; break;
                case AutomationTriggerKind.Pause: Pause = value; break;
                case AutomationTriggerKind.Resume: Resume = value; break;
                default: Reset = value; break;
            }
        }
    }
}

/// <summary>The settings of a trigger, as its tab has them.</summary>
public sealed class PresetTabData
{
    public bool AllConditions { get; set; } = true;
    public PresetAfterActions After { get; set => field = value ?? new(); } = new();
    public PresetConditions Conditions { get; set => field = value ?? new(); } = new();
}

public sealed class PresetAfterActions
{
    public bool Loop { get; set; }
    public bool Bip { get; set; }
    public bool Restart { get; set; }
}

public sealed class PresetConditions
{
    public PresetWaitTime WaitTime { get; set => field = value ?? new(); } = new();
    public PresetExecute Execute { get; set => field = value ?? new(); } = new();
    public PresetFileExist FileExist { get; set => field = value ?? new(); } = new();
    public PresetFileLocked FileLocked { get; set => field = value ?? new(); } = new();
    public PresetProcessExist ProcessExist { get; set => field = value ?? new(); } = new();
    public PresetRegEntry RegEntry { get; set => field = value ?? new(); } = new();
    public PresetTextFile TextFile { get; set => field = value ?? new(); } = new();
}

public sealed class PresetWaitTime
{
    public bool Enabled { get; set; }
    public string Time { get; set => field = value ?? string.Empty; } = string.Empty;
}

public sealed class PresetExecute
{
    public bool Enabled { get; set; }
    public string Path { get; set => field = value ?? string.Empty; } = string.Empty;
}

public sealed class PresetFileExist
{
    public bool Enabled { get; set; }
    public bool ShouldExist { get; set; } = true;
    public string Path { get; set => field = value ?? string.Empty; } = string.Empty;
}

public sealed class PresetFileLocked
{
    public bool Enabled { get; set; }
    public bool ShouldBeUsed { get; set; } = true;
    public string Path { get; set => field = value ?? string.Empty; } = string.Empty;
}

public sealed class PresetProcessExist
{
    public bool Enabled { get; set; }
    public bool ShouldExist { get; set; } = true;
    public string Name { get; set => field = value ?? string.Empty; } = string.Empty;
}

public sealed class PresetRegEntry
{
    public bool Enabled { get; set; }
    public bool ShouldExist { get; set; } = true;
    public string Key { get; set => field = value ?? string.Empty; } = string.Empty;
    public string Value { get; set => field = value ?? string.Empty; } = string.Empty;
    public string Data { get; set => field = value ?? string.Empty; } = string.Empty;
}

public sealed class PresetTextFile
{
    public bool Enabled { get; set; }
    public string Path { get; set => field = value ?? string.Empty; } = string.Empty;
    public string Content { get; set => field = value ?? string.Empty; } = string.Empty;
    public string LineNumber { get; set => field = value ?? string.Empty; } = string.Empty;
    [JsonConverter(typeof(ComparisonOperatorJsonConverter))]
    public ComparisonOperator Comparison { get; set; } = ComparisonOperator.Equal;
}
