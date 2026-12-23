using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>"Execute, then wait closing": a command line, started once, and its exit waited for. Its path is the
/// whole line: a file, with its arguments, or any command.</summary>
public sealed class ExecuteConditionViewModel(IDialogService dialogs) : PathConditionViewModel(dialogs);
