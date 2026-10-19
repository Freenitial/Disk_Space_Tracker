using System;
using System.IO;
using System.Runtime.Versioning;
using DiskSpaceTracker.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

[SupportedOSPlatform("windows")]
public class ExecuteLauncherTests
{
    private static readonly string Cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
    private readonly ExecuteLauncher _sut = new(NullLogger<ExecuteLauncher>.Instance);

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void Launch_EmptyPayload_FailsWithAReason(string payload)
    {
        _sut.Launch(payload, out var error).Should().BeNull();
        error.Should().NotBeNullOrEmpty();
    }

    // A program that cannot start reports why, instead of a bare null.
    [Fact]
    public void Launch_FileThatIsNotAProgram_FailsWithAReason()
    {
        var file = Path.Combine(Path.GetTempPath(), "dst not a program " + System.Guid.NewGuid().ToString("N") + ".exe");
        File.WriteAllText(file, "not a program");
        try
        {
            _sut.Launch($"\"{file}\"", out var error).Should().BeNull();
            error.Should().NotBeNullOrEmpty();
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void IsRunning_Null_ReturnsFalse() =>
        _sut.IsRunning(null).Should().BeFalse();

    [Fact]
    public void Launch_ReturnsLiveProcess_AndDetectsExit()
    {
        using var p = _sut.Launch($"\"{Cmd}\" /c exit 0", out _);
        p.Should().NotBeNull();
        p!.WaitForExit(5000).Should().BeTrue();
        _sut.IsRunning(p).Should().BeFalse(); // polled on the SAME object — no PID re-resolution
    }

    [Fact]
    public void IsRunning_TracksTheLaunchedProcessUntilKilled()
    {
        using var p = _sut.Launch($"\"{Cmd}\" /c ping 127.0.0.1 -n 6 -w 1000", out _);
        p.Should().NotBeNull();
        _sut.IsRunning(p).Should().BeTrue();
        p!.Kill();
        p.WaitForExit(5000);
        _sut.IsRunning(p).Should().BeFalse();
    }

    // cmd /s /c quoting must handle a .bat whose path (and the redirect target) contain spaces.
    // The bat writes a marker file; with incorrect quoting cmd would fail to find the script.
    [Fact]
    public void Launch_BatWithSpacesInPath_ExecutesAndQuotesCorrectly()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dst exec " + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var marker = Path.Combine(dir, "ran marker.txt");
            var bat = Path.Combine(dir, "do it.bat");
            // Relative redirect target so the bat content stays pure ASCII (the temp dir may contain
            // non-ASCII characters that cmd would misread under its OEM codepage). The bat runs with
            // WorkingDirectory = its own folder, so "ran marker.txt" lands next to it.
            File.WriteAllText(bat, "@echo done> \"ran marker.txt\"\r\n");

            using var p = _sut.Launch($"\"{bat}\"", out _);
            p.Should().NotBeNull();
            p!.WaitForExit(5000).Should().BeTrue();
            File.Exists(marker).Should().BeTrue();
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }

    // An unquoted path with spaces (as Browse writes it) is still the file to run, its arguments after it.
    [Fact]
    public void Launch_UnquotedPathWithSpaces_RunsTheFileWithItsArguments()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dst exec " + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var bat = Path.Combine(dir, "do it.bat");
            File.WriteAllText(bat, "@echo %~1> \"ran marker.txt\"\r\n");

            using var p = _sut.Launch($"{bat} first", out _);
            p.Should().NotBeNull();
            p!.WaitForExit(5000).Should().BeTrue();
            File.ReadAllText(Path.Combine(dir, "ran marker.txt")).Trim().Should().Be("first");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }

    // A .ps1 runs through powershell -File with its path quoted and its arguments as typed: a quoted
    // argument arrives as one argument, without its quotes.
    [Fact]
    public void Launch_Ps1WithSpacesAndQuotedArgument_RunsTheScriptWithItsArguments()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dst exec " + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var script = Path.Combine(dir, "my script.ps1");
            File.WriteAllText(script, "Set-Content -LiteralPath (Join-Path $PSScriptRoot 'out.txt') -Value ($args -join '|')");

            using var p = _sut.Launch($"\"{script}\" \"hello world\" second", out _);
            p.Should().NotBeNull();
            p!.WaitForExit(60000).Should().BeTrue();
            File.ReadAllText(Path.Combine(dir, "out.txt")).Trim().Should().Be("hello world|second");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }

    // An .exe gets the rest of the line verbatim: here powershell.exe must run the quoted -Command
    // (with its quotes escaped into it, it would only print the text).
    [Fact]
    public void Launch_ExeWithQuotedArgument_PassesTheArgumentsVerbatim()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dst exec " + System.Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var powershell = Path.Combine(Environment.SystemDirectory, @"WindowsPowerShell\v1.0\powershell.exe");
            var marker = Path.Combine(dir, "marker.txt");

            using var p = _sut.Launch($"\"{powershell}\" -NoProfile -Command \"Set-Content -LiteralPath '{marker}' -Value 'a b'\"", out _);
            p.Should().NotBeNull();
            p!.WaitForExit(60000).Should().BeTrue();
            File.ReadAllText(marker).Trim().Should().Be("a b");
        }
        finally
        {
            try { Directory.Delete(dir, recursive: true); } catch { /* best effort */ }
        }
    }
}
