namespace DiskSpaceTracker.Services;

/// <summary>One line of the process picker: a program and how many of its processes run.</summary>
public sealed record ProcessGroup(string Name, int Count)
{
    /// <summary>What the line shows: "chrome", or "chrome (x14)" for several. The name is as Process exist
    /// matches it (some, such as System or Registry, have no ".exe").</summary>
    public override string ToString() => Count > 1 ? $"{Name} (x{Count})" : Name;
}

/// <summary>The "Process exist" condition, and the list its picker shows.</summary>
public interface IProcessConditionService
{
    /// <summary>
    /// Whether the existence of a process called <paramref name="name"/> is what
    /// <paramref name="shouldExist"/> says. The name comes with or without ".exe", as a path (its file
    /// name counts), a pattern, or a process ID.
    /// </summary>
    bool Test(string name, bool shouldExist);

    /// <summary>The running processes grouped by name, in alphabetical order.</summary>
    IReadOnlyList<ProcessGroup> ListProcesses();
}
