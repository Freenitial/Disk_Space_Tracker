using System.Diagnostics;

namespace DiskSpaceTracker.Services;

/// <summary>Starts the command line of an "Execute" condition, for its exit to be waited for.</summary>
public interface IExecuteLauncher
{
    /// <summary>Start a command line. Never throws.</summary>
    /// <param name="line">The command line, as typed.</param>
    /// <param name="error">Why nothing could be started; null otherwise.</param>
    /// <returns>
    /// The process, to be disposed of by the caller. It is asked itself whether it has exited: its ID could be
    /// given to another one meanwhile. Null when nothing was started and, without an <paramref name="error"/>,
    /// when the file was opened by a program that was running: there is no process to wait for.
    /// </returns>
    Process? Launch(string line, out string? error);

    /// <summary>Whether the process has not exited yet.</summary>
    bool IsRunning(Process process);

    /// <summary>The exit code of a process that has exited; null when it is not known.</summary>
    int? ExitCodeOf(Process process);
}
