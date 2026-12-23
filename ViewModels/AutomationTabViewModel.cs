using CommunityToolkit.Mvvm.ComponentModel;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels.Conditions;

namespace DiskSpaceTracker.ViewModels;

/// <summary>A trigger, one tab of the Auto panel: its conditions, how they combine, what follows its firing, and
/// whether it is armed.</summary>
public sealed partial class AutomationTabViewModel(AutomationTriggerKind kind, IDialogService dialogs) : ViewModelBase
{
    public AutomationTriggerKind Kind { get; } = kind;

    public string Header => Kind.DisplayName();

    public ConditionsCollectionViewModel Conditions { get; } = new(dialogs);

    public AfterActionsViewModel AfterActions { get; } = new(kind);

    /// <summary>"All (and)" when true, "Any (or)" when false.</summary>
    [ObservableProperty]
    public partial bool AllConditions { get; set; } = true;

    /// <summary>Whether the trigger is armed (its switch at the top of the panel).</summary>
    [ObservableProperty]
    public partial bool IsActive { get; set; }

    /// <summary>The trigger was armed or disarmed, or armed again: it starts afresh.</summary>
    public event Action? Toggled;

    partial void OnIsActiveChanged(bool value) => Toggled?.Invoke();

    /// <summary>Arm or disarm the trigger. One that was armed already starts afresh.</summary>
    public void Arm(bool armed)
    {
        if (armed && IsActive) Toggled?.Invoke();
        else IsActive = armed;
    }
}
