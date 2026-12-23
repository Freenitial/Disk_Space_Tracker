using DiskSpaceTracker.Models;

namespace DiskSpaceTracker.ViewModels;

/// <summary>The Auto panel: the four triggers (together for the tabs, by name for their switches), the preset
/// menu, and the log that its button shows and hides.</summary>
public sealed class AutomationPanelViewModel(IReadOnlyList<AutomationTabViewModel> tabs, PresetSelectorViewModel presets, LogsViewModel logs) : ViewModelBase
{
    /// <summary>In the order of the tabs: Start, Pause, Resume, Reset.</summary>
    public IReadOnlyList<AutomationTabViewModel> Tabs { get; } = tabs;

    public AutomationTabViewModel StartTab => TabOf(AutomationTriggerKind.Start);
    public AutomationTabViewModel PauseTab => TabOf(AutomationTriggerKind.Pause);
    public AutomationTabViewModel ResumeTab => TabOf(AutomationTriggerKind.Resume);
    public AutomationTabViewModel ResetTab => TabOf(AutomationTriggerKind.Reset);

    private AutomationTabViewModel TabOf(AutomationTriggerKind kind) => Tabs.First(tab => tab.Kind == kind);

    public PresetSelectorViewModel Presets { get; } = presets;

    public LogsViewModel Logs { get; } = logs;
}
