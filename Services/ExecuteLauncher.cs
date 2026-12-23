using System.ComponentModel;
using System.Diagnostics;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Starts the command line of an "Execute" condition. It begins with the file to run when that names an
/// existing one (see <see cref="Split"/>); the rest is its arguments, passed on exactly as typed. What is
/// started depends on the file:
/// <list type="bullet">
/// <item>.exe, .com: the program itself; one that asks for administrator rights goes through the shell, which
/// shows the UAC prompt.</item>
/// <item>.bat, .cmd: <c>cmd.exe /s /c ""&lt;path&gt;" &lt;args&gt;"</c>.</item>
/// <item>.ps1: <c>powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "&lt;path&gt;" &lt;args&gt;</c>.</item>
/// <item>.msi: <c>msiexec.exe /i "&lt;path&gt;" &lt;args&gt;</c>.</item>
/// <item>any other (.lnk, .vbs, a document…): its associated program, through the shell.</item>
/// <item>no file: <c>cmd.exe /s /c "&lt;command&gt;"</c>.</item>
/// </list>
/// cmd, PowerShell and msiexec are those of the system folder, never looked up elsewhere. The working
/// directory is the folder of the file, or the current one for a command.
/// </summary>
public sealed class ExecuteLauncher : IExecuteLauncher
{
    private const int ERROR_ELEVATION_REQUIRED = 740;

    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
    private static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
    private static readonly string MsiExec = Path.Combine(Environment.SystemDirectory, "msiexec.exe");

    public Process? Launch(string line, out string? error)
    {
        error = null;
        try
        {
            var command = Environment.ExpandEnvironmentVariables(line).Trim();
            if (command.Length == 0) throw new ArgumentException("no command");

            var (file, arguments) = Split(command);
            if (file is null) return StartCmd(command, Environment.CurrentDirectory);

            // The full path: from the folder of the file, where it runs, a relative one would lead elsewhere.
            file = Path.GetFullPath(file);
            var folder = Path.GetDirectoryName(file)!;
            // The arguments go on as one text: split into a list, a quoted one would reach the program with
            // its quotes escaped into it.
            return Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".exe" or ".com" => StartProgram(file, arguments, folder),
                ".bat" or ".cmd" => StartCmd($"\"{file}\" {arguments}".TrimEnd(), folder),
                ".ps1" => Start(PowerShell, $"-NoLogo -NoProfile -ExecutionPolicy Bypass -File \"{file}\" {arguments}", folder),
                ".msi" => Start(MsiExec, $"/i \"{file}\" {arguments}", folder),
                _ => Start(file, arguments, folder, shell: true),
            };
        }
        catch (Exception ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public bool IsRunning(Process process)
    {
        try { return !process.HasExited; }
        // Nothing to ask it about any more.
        catch (InvalidOperationException) { return false; }
    }

    public int? ExitCodeOf(Process process)
    {
        try { return process.ExitCode; }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>
    /// The file that a command line begins with, and the rest; no file for a command. The file is in quotes, or
    /// it is the shortest part of the line, cut at a space or whole, that names an existing one, as Windows
    /// reads an unquoted path with spaces: "C:\Program Files\app.exe --x" runs C:\Program Files\app.exe with
    /// --x. A path chosen with Browse thus needs no quotes.
    /// </summary>
    private static (string? File, string Arguments) Split(string command)
    {
        if (command.StartsWith('"') && command.IndexOf('"', 1) is var end and > 1 && File.Exists(command[1..end]))
            return (command[1..end], command[(end + 1)..].Trim());

        for (var space = command.IndexOf(' '); space > 0; space = command.IndexOf(' ', space + 1))
        {
            if (File.Exists(command[..space])) return (command[..space], command[(space + 1)..]);
        }
        return File.Exists(command) ? (command, string.Empty) : (null, command);
    }

    /// <summary>
    /// A program, directly. One whose manifest asks for administrator rights cannot be started that way: the
    /// shell starts it, after the UAC prompt.
    /// </summary>
    private static Process? StartProgram(string file, string arguments, string folder)
    {
        try { return Start(file, arguments, folder); }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ERROR_ELEVATION_REQUIRED) { return Start(file, arguments, folder, shell: true); }
    }

    /// <summary>
    /// A command, through cmd. With <c>/s</c>, it takes off the outermost quotes and runs the rest as it is,
    /// quoted path included.
    /// </summary>
    private static Process? StartCmd(string command, string folder)
    {
        if (!folder.StartsWith(@"\\", StringComparison.Ordinal)) return Start(Cmd, $"/s /c \"{command}\"", folder);

        // cmd refuses a network folder as its current one and falls back to that of Windows, where the relative
        // paths of a script would then act: pushd gives the folder a drive letter first, popd frees it. No
        // parentheses around the command: a ')' in its arguments would close them. cmd reads "a && b & c" as
        // "(a && b) & c", and popd does nothing after a failed pushd.
        return Start(Cmd, $"/s /c \"pushd \"{folder}\" && {command} & popd\"", Environment.SystemDirectory);
    }

    /// <summary>
    /// Start a program or, through the shell, open a file. Null when the shell gave the file to a program that
    /// was running: there is no process to wait for. Throws when nothing could be started.
    /// </summary>
    private static Process? Start(string file, string arguments, string folder, bool shell = false) =>
        Process.Start(new ProcessStartInfo(file, arguments) { WorkingDirectory = folder, UseShellExecute = shell });
}
