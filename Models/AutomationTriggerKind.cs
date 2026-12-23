namespace DiskSpaceTracker.Models;

/// <summary>The four triggers of the Auto panel, in the order of their tabs. Each acts from one state of the
/// session only (<see cref="AutomationTriggerKindExtensions.IsEligible"/>).</summary>
public enum AutomationTriggerKind
{
    Start = 0,
    Pause = 1,
    Resume = 2,
    Reset = 3,
}

public static class AutomationTriggerKindExtensions
{
    /// <summary>The trigger's name on its tab. The presets are saved under it: keep it.</summary>
    public static string DisplayName(this AutomationTriggerKind kind) => kind switch
    {
        AutomationTriggerKind.Start => "Start (if reset)",
        AutomationTriggerKind.Pause => "Pause (if started)",
        AutomationTriggerKind.Resume => "Resume (if paused)",
        AutomationTriggerKind.Reset => "Reset",
        _ => kind.ToString(),
    };

    /// <summary>Whether the trigger can act from this state: its gate.</summary>
    public static bool IsEligible(this AutomationTriggerKind kind, RunState state) => kind switch
    {
        AutomationTriggerKind.Start => state == RunState.Reset,
        AutomationTriggerKind.Pause => state == RunState.Started,
        AutomationTriggerKind.Resume => state == RunState.Paused,
        AutomationTriggerKind.Reset => state != RunState.Reset,
        _ => true,
    };
}
