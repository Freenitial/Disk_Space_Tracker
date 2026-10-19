using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using Microsoft.Extensions.Logging;

namespace DiskSpaceTracker.Services;

/// <summary>
/// Launches an external command line. The line starts with the file to run when that names an
/// existing file (quoted or not, see <see cref="SplitFirstToken"/>); the rest of the line is its
/// arguments, passed on exactly as typed. Routing rules:
/// <list type="bullet">
/// <item>.exe / .com → started directly with its arguments; a program that asks for administrator
/// rights (error 740) goes through the shell, which shows the UAC prompt.</item>
/// <item>.bat / .cmd → <c>cmd.exe /s /c ""&lt;path&gt;" &lt;args&gt;"</c></item>
/// <item>.ps1 → <c>powershell.exe -NoLogo -NoProfile -ExecutionPolicy Bypass -File "&lt;path&gt;" &lt;args&gt;</c></item>
/// <item>.msi → <c>msiexec.exe /i "&lt;path&gt;" &lt;args&gt;</c></item>
/// <item>any other file (.lnk, .vbs, a document…) → opened by the shell with its associated program.</item>
/// <item>anything else (no existing file first) → <c>cmd.exe /s /c "&lt;command&gt;"</c>.</item>
/// </list>
/// cmd, PowerShell and msiexec are started from the system folder, never looked up elsewhere. The
/// working directory is the file's folder, or the current directory for a raw command.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ExecuteLauncher : IExecuteLauncher
{
    private const int ErrorElevationRequired = 740;

    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
    private static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
    private static readonly string MsiExec = Path.Combine(Environment.SystemDirectory, "msiexec.exe");

    private readonly ILogger<ExecuteLauncher> _logger;

    public ExecuteLauncher(ILogger<ExecuteLauncher> logger) => _logger = logger;

    public Process? Launch(string payload, out string? error)
    {
        error = null;
        try
        {
            var command = Environment.ExpandEnvironmentVariables(payload ?? string.Empty).Trim();
            if (command.Length == 0)
            {
                error = "no command";
                return null;
            }

            var (file, arguments) = SplitFirstToken(command);
            if (file is null) return StartCmd(null, command, Environment.CurrentDirectory);

            var parent = Path.GetDirectoryName(file);
            var workingDirectory = !string.IsNullOrEmpty(parent) && Directory.Exists(parent)
                ? parent
                : Environment.CurrentDirectory;

            // The arguments go on as one raw string: split into ArgumentList items, a quoted
            // argument would reach the program with its quotes escaped into it.
            return Path.GetExtension(file).ToLowerInvariant() switch
            {
                ".exe" or ".com" => StartProgram(file, arguments, workingDirectory),
                ".bat" or ".cmd" => StartCmd(file, arguments, workingDirectory),
                ".ps1" => StartProcessRaw(PowerShell, Join($"-NoLogo -NoProfile -ExecutionPolicy Bypass -File \"{file}\"", arguments), workingDirectory),
                ".msi" => StartProcessRaw(MsiExec, Join($"/i \"{file}\"", arguments), workingDirectory),
                _ => StartShellExecute(file, arguments, workingDirectory),
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "ExecuteLauncher failed for payload: {Payload}", payload);
            error = ex.Message;
            return null;
        }
    }

    public bool IsRunning(Process? process)
    {
        if (process is null) return false;
        try
        {
            return !process.HasExited;
        }
        catch (InvalidOperationException)
        {
            // Process object no longer associated with a running process.
            return false;
        }
    }

    private static (string? exe, string arguments) SplitFirstToken(string command)
    {
        if (command.StartsWith('"'))
        {
            var end = command.IndexOf('"', 1);
            if (end > 1)
            {
                var candidate = command[1..end];
                var rest = command[(end + 1)..].Trim();
                if (File.Exists(candidate)) return (candidate, rest);
            }
        }

        // Unquoted: the shortest part of the line, cut at a space or whole, that names an existing file,
        // as CreateProcess reads an unquoted path with spaces ("C:\Program Files\app.exe --x" runs
        // C:\Program Files\app.exe with --x). A path picked with Browse needs no quotes.
        for (var space = command.IndexOf(' '); ; space = command.IndexOf(' ', space + 1))
        {
            var head = space < 0 ? command : command[..space];
            if (head.Length > 0 && File.Exists(head))
                return (head, space < 0 ? string.Empty : command[(space + 1)..]);
            if (space < 0) break;
        }

        return (null, command);
    }

    private static string Join(string head, string arguments)
        => string.IsNullOrWhiteSpace(arguments) ? head : $"{head} {arguments}";

    /// <summary>
    /// A program, started directly. One whose manifest asks for administrator rights cannot be
    /// started that way (error 740): the shell starts it instead, after the UAC prompt.
    /// </summary>
    private static Process? StartProgram(string file, string arguments, string workingDirectory)
    {
        try
        {
            return StartProcessRaw(file, arguments, workingDirectory);
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == ErrorElevationRequired)
        {
            return StartShellExecute(file, arguments, workingDirectory);
        }
    }

    /// <summary>
    /// Launch through <c>cmd.exe</c> using the robust <c>/s /c "&lt;command&gt;"</c> form: with
    /// <c>/s</c>, cmd strips exactly the outermost pair of quotes and runs the rest verbatim, which
    /// correctly handles a quoted executable path that contains spaces (the plain ArgumentList form
    /// collides with cmd's own quote parsing). <paramref name="exe"/> is null for a raw arbitrary
    /// command (already a full command line); otherwise it is the script/exe path to quote.
    /// </summary>
    private static Process? StartCmd(string? exe, string arguments, string workingDirectory)
    {
        string inner = exe is null
            ? arguments
            : string.IsNullOrWhiteSpace(arguments) ? $"\"{exe}\"" : $"\"{exe}\" {arguments}";
        // cmd refuses a network (UNC) current directory and falls back to the Windows folder, where a
        // script's relative paths would then act: pushd maps the folder to a drive letter first (and
        // popd frees it afterwards). No parentheses around the command: a ')' in its arguments would
        // end them. cmd reads "a && b & c" as "(a && b) & c", and popd does nothing after a failed pushd.
        if (workingDirectory.StartsWith(@"\\", StringComparison.Ordinal))
            return StartProcessRaw(Cmd, $"/s /c \"pushd \"{workingDirectory}\" && {inner} & popd\"", Environment.SystemDirectory);
        return StartProcessRaw(Cmd, $"/s /c \"{inner}\"", workingDirectory);
    }

    private static Process? StartProcessRaw(string fileName, string rawArguments, string workingDirectory)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            Arguments = rawArguments,
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = false,
            WindowStyle = ProcessWindowStyle.Normal,
        };
        // Let Process.Start exceptions bubble to Launch's catch, which reports them.
        return Process.Start(psi);
    }

    /// <summary>
    /// Open through the shell (ShellExecuteEx): shortcuts, documents and scripts with their associated
    /// program, programs that need elevation. Returns null when the shell started no new process (the
    /// file went to a program already running): there is then nothing to wait for.
    /// </summary>
    private static Process? StartShellExecute(string fileName, string arguments, string workingDirectory)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Normal,
        };
        if (!string.IsNullOrWhiteSpace(arguments))
            psi.Arguments = arguments;

        // Let Process.Start exceptions bubble to Launch's catch, which reports them.
        return Process.Start(psi);
    }
}
