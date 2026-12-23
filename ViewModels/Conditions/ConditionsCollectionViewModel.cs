using DiskSpaceTracker.Services;

namespace DiskSpaceTracker.ViewModels.Conditions;

/// <summary>The seven conditions of a trigger, by name and together.</summary>
public sealed class ConditionsCollectionViewModel(IDialogService dialogs)
{
    public WaitTimeConditionViewModel WaitTime { get; } = new();
    public ExecuteConditionViewModel Execute { get; } = new(dialogs);
    public FileExistConditionViewModel FileExist { get; } = new(dialogs);
    public FileLockedConditionViewModel FileLocked { get; } = new(dialogs);
    public ProcessExistConditionViewModel ProcessExist { get; } = new(dialogs);
    public RegistryConditionViewModel Registry { get; } = new();
    public TextFileConditionViewModel TextFile { get; } = new(dialogs);

    public IEnumerable<ConditionViewModelBase> All => [WaitTime, Execute, FileExist, FileLocked, ProcessExist, Registry, TextFile];
}
