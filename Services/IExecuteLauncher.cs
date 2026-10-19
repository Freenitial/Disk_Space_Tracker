using System.Diagnostics;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Launches an external command line, returning the live <see cref="Process"/>. Implementation
/// handles .exe / .com / .bat / .cmd / .ps1 / .msi, opens any other file through the shell, and falls
/// back to <c>cmd /c</c> for arbitrary commands.
/// </summary>
public interface IExecuteLauncher
{
    /// <summary>
    /// Start the payload and return the live <see cref="Process"/> to wait for. The caller OWNS the
    /// returned process and must dispose it. Returning the live object instead of a bare PID avoids
    /// the PID-reuse TOCTOU when later polling for exit.
    /// </summary>
    /// <param name="payload">The command line.</param>
    /// <param name="error">Why the launch failed (the return value is then <c>null</c>). <c>null</c>
    /// with a <c>null</c> return means the shell opened the file in a program already running: there
    /// is no process to wait for.</param>
    Process? Launch(string payload, out string? error);

    /// <summary>True when <paramref name="process"/> is non-null and has not yet exited.</summary>
    bool IsRunning(Process? process);
}
