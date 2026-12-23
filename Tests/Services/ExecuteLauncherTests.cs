using DiskSpaceTracker.Services;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

/// <summary>Real commands. The scripts have ASCII texts only and write beside themselves: the path of their folder
/// may have accents, which cmd would misread in one.</summary>
public sealed class ExecuteLauncherTests : IDisposable
{
    private const string Marker = "ran marker.txt";

    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
    private static readonly string PowerShell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");

    private readonly ExecuteLauncher _sut = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dst exec " + Guid.NewGuid().ToString("N"));

    public ExecuteLauncherTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try { Directory.Delete(_dir, recursive: true); } catch { /* best effort */ }
    }

    private string NewFile(string name, string text)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>Run a line to its end, and give what it wrote in the marker file.</summary>
    private string Run(string line)
    {
        using var process = _sut.Launch(line, out var error);
        error.Should().BeNull();
        process!.WaitForExit(60_000).Should().BeTrue();
        return File.ReadAllText(Path.Combine(_dir, Marker)).Trim();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void NoCommand_FailsWithAReason(string line)
    {
        _sut.Launch(line, out var error).Should().BeNull();
        error.Should().NotBeNullOrEmpty();
    }

    // A program that cannot start says why, instead of a bare null.
    [Fact]
    public void AFileThatIsNoProgram_FailsWithAReason()
    {
        var file = NewFile("not a program.exe", "not a program");
        _sut.Launch($"\"{file}\"", out var error).Should().BeNull();
        error.Should().NotBeNullOrEmpty();
    }

    [Fact]
    public void ACommand_RunsUntilItsProcessEnds()
    {
        using var process = _sut.Launch($"\"{Cmd}\" /c ping 127.0.0.1 -n 6 -w 1000", out _)!;
        _sut.IsRunning(process).Should().BeTrue();
        _sut.ExitCodeOf(process).Should().BeNull();
        process.Kill();
        process.WaitForExit(5000);
        _sut.IsRunning(process).Should().BeFalse();
    }

    // A path that leads to no file goes to cmd, as any command: it fails, and its exit code tells so.
    [Theory]
    [InlineData("exit 0", 0)]
    [InlineData("exit 3", 3)]
    [InlineData(@"C:\dst no such folder\job.cmd", 1)]
    public void AnEndedCommand_HasAnExitCode(string line, int code)
    {
        using var process = _sut.Launch(line, out _)!;
        process.WaitForExit(60_000).Should().BeTrue();
        _sut.ExitCodeOf(process).Should().Be(code);
    }

    // The path of a batch file has spaces, and so has the file it writes to: cmd must find both.
    [Fact]
    public void ABatchFile_WithSpacesInItsPath_Runs()
    {
        var bat = NewFile("do it.bat", $"@echo done> \"{Marker}\"\r\n");
        Run($"\"{bat}\"").Should().Be("done");
    }

    // An unquoted path with spaces (as Browse writes it) is still the file to run, its arguments after it.
    [Fact]
    public void AnUnquotedPathWithSpaces_IsTheFileToRun()
    {
        var bat = NewFile("do it.bat", $"@echo %~1> \"{Marker}\"\r\n");
        Run($"{bat} first").Should().Be("first");
    }

    // A relative path starts from the current directory. The file runs in its own folder: the path does not start
    // from there too.
    [Theory]
    [InlineData("do it.bat", $"@echo %~1> \"{Marker}\"\r\n")]
    [InlineData("do it.ps1", $"Set-Content -LiteralPath '{Marker}' -Value $args[0]")]
    public void ARelativePath_StartsFromTheCurrentDirectory(string name, string script)
    {
        var file = Path.GetRelativePath(Environment.CurrentDirectory, NewFile(name, script));
        Run($"\"{file}\" first").Should().Be("first");
    }

    // A .ps1 runs through powershell -File with its path quoted and its arguments as typed: a quoted one arrives
    // as one argument, without its quotes.
    [Fact]
    public void AScriptOfPowerShell_TakesItsArguments()
    {
        var script = NewFile("my script.ps1", $"Set-Content -LiteralPath (Join-Path $PSScriptRoot '{Marker}') -Value ($args -join '|')");
        Run($"\"{script}\" \"hello world\" second").Should().Be("hello world|second");
    }

    // A program gets the rest of the line verbatim: here PowerShell must run the quoted -Command (with its quotes
    // escaped into it, it would only print the text).
    [Fact]
    public void AProgram_TakesItsArgumentsVerbatim() =>
        Run($"\"{PowerShell}\" -NoProfile -Command \"Set-Content -LiteralPath '{Path.Combine(_dir, Marker)}' -Value 'a b'\"").Should().Be("a b");
}
