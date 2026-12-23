using DiskSpaceTracker.Services;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

public sealed class FileSystemConditionServiceTests : IDisposable
{
    private readonly FileSystemConditionService _sut = new();
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "dst fs " + Guid.NewGuid().ToString("N"));

    public FileSystemConditionServiceTests() => Directory.CreateDirectory(_dir);

    public void Dispose()
    {
        try
        {
            foreach (var file in Directory.EnumerateFiles(_dir))
                File.SetAttributes(file, FileAttributes.Normal);
            Directory.Delete(_dir, recursive: true);
        }
        catch
        {
            // best effort
        }
    }

    private string NewFile(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void Existence_LiteralFileAndFolder()
    {
        var file = NewFile("a.txt");
        _sut.TestExistence(file, shouldExist: true).Should().BeTrue();
        _sut.TestExistence(_dir, shouldExist: true).Should().BeTrue();
        _sut.TestExistence(Path.Combine(_dir, "missing.txt"), shouldExist: true).Should().BeFalse();
        _sut.TestExistence(Path.Combine(_dir, "missing.txt"), shouldExist: false).Should().BeTrue();
    }

    [Fact]
    public void Existence_WildcardOnTheLastSegment()
    {
        NewFile("report 2026.log");
        _sut.TestExistence(Path.Combine(_dir, "report*.log"), shouldExist: true).Should().BeTrue();
        _sut.TestExistence(Path.Combine(_dir, "*.tmp"), shouldExist: true).Should().BeFalse();
        _sut.TestExistence(Path.Combine(_dir, "*.tmp"), shouldExist: false).Should().BeTrue();
    }

    [Fact]
    public void Locked_FileNobodyUses_IsFree()
    {
        var file = NewFile("free.txt");
        _sut.TestLocked(file, shouldBeUsed: true).Should().BeFalse();
        _sut.TestLocked(file, shouldBeUsed: false).Should().BeTrue();
    }

    // Another handle, even one that shares read and write, makes the exclusive open fail.
    [Fact]
    public void Locked_FileHeldOpen_IsInUse()
    {
        var file = NewFile("held.txt");
        using var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        _sut.TestLocked(file, shouldBeUsed: true).Should().BeTrue();
    }

    // What Analyze text file reads is not in use by another program: the end of the reading is waited for. Another
    // file is not held up meanwhile.
    [Fact]
    public async Task Locked_FileBeingReadHere_IsLookedAtAfterwards()
    {
        var (file, other) = (NewFile("read here.txt"), NewFile("other.txt"));
        Task<bool> look;
        using (FileTurns.Take(file, alone: false))
        using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
        {
            look = Task.Run(() => _sut.TestLocked(file, shouldBeUsed: false));
            _sut.TestLocked(other, shouldBeUsed: false).Should().BeTrue();
            (await Task.WhenAny(look, Task.Delay(200))).Should().NotBe(look);
        }
        (await look).Should().BeTrue();
    }

    // Write access is refused on a read-only file: that alone must not count as "in use".
    [Fact]
    public void Locked_ReadOnlyFileNobodyUses_IsFree()
    {
        var file = NewFile("readonly.txt");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        _sut.TestLocked(file, shouldBeUsed: true).Should().BeFalse();
    }

    [Fact]
    public void Locked_ReadOnlyFileHeldOpen_IsInUse()
    {
        var file = NewFile("readonly held.txt");
        File.SetAttributes(file, FileAttributes.ReadOnly);
        using var held = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.Read);
        _sut.TestLocked(file, shouldBeUsed: true).Should().BeTrue();
    }

    // A running program is mapped without any handle on its file: Windows says which processes use
    // it, in a folder the user may write to and in one the user may not (System32).
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Locked_RunningProgram_IsInUse_UntilItEnds(bool copy)
    {
        var system = Path.Combine(Environment.SystemDirectory, "PING.EXE");
        var exe = system;
        if (copy)
        {
            exe = Path.Combine(_dir, "running.exe");
            File.Copy(system, exe);
        }
        if (!copy && System.Diagnostics.Process.GetProcessesByName("PING").Length > 0) return;

        using var running = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-n 30 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        try
        {
            _sut.TestLocked(exe, shouldBeUsed: true).Should().BeTrue();
        }
        finally
        {
            running.Kill();
            running.WaitForExit();
        }
        _sut.TestLocked(exe, shouldBeUsed: false).Should().BeTrue();
    }

    // On a network share, a program running on the server that holds the share: Windows lists no
    // process for it there, the write open meets it.
    [Fact]
    public void Locked_RunningProgram_ThroughANetworkShare_IsInUse()
    {
        var exe = Path.Combine(_dir, "shared.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
        var unc = @"\\localhost\" + exe[0] + "$" + exe[2..];
        if (!File.Exists(unc)) return;

        using var running = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-n 30 127.0.0.1")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
        })!;
        try
        {
            _sut.TestLocked(unc, shouldBeUsed: true).Should().BeTrue();
        }
        finally
        {
            running.Kill();
            running.WaitForExit();
        }
        _sut.TestLocked(unc, shouldBeUsed: false).Should().BeTrue();
    }

    [Fact]
    public void Locked_ReadOnlyProgramNobodyUses_IsFree()
    {
        var exe = Path.Combine(_dir, "readonly.exe");
        File.WriteAllText(exe, "MZ and the rest");
        File.SetAttributes(exe, FileAttributes.ReadOnly);
        _sut.TestLocked(exe, shouldBeUsed: true).Should().BeFalse();
    }

    [Fact]
    public void Locked_MissingFile_IsNotInUse()
    {
        var file = Path.Combine(_dir, "missing.txt");
        _sut.TestLocked(file, shouldBeUsed: true).Should().BeFalse();
        _sut.TestLocked(file, shouldBeUsed: false).Should().BeTrue();
    }

    // A wildcard in a folder that does not exist: no file, so none is in use.
    [Fact]
    public void Locked_WildcardInMissingFolder_IsNotInUse()
    {
        var pattern = Path.Combine(_dir, "missing folder", "*.dat");
        _sut.TestLocked(pattern, shouldBeUsed: false).Should().BeTrue();
        _sut.TestLocked(pattern, shouldBeUsed: true).Should().BeFalse();
    }

    // A path that cannot be examined (an invalid name) is neither in use nor free.
    [Fact]
    public void Locked_InvalidName_IsUnknown()
    {
        var path = Path.Combine(_dir, "a|b.txt");
        _sut.TestLocked(path, shouldBeUsed: true).Should().BeFalse();
        _sut.TestLocked(path, shouldBeUsed: false).Should().BeFalse();
    }

    // A folder is not a file: neither in use nor free, with or without a trailing backslash.
    [Fact]
    public void Locked_Folder_IsUnknown()
    {
        foreach (var path in new[] { _dir, _dir + "\\" })
        {
            _sut.TestLocked(path, shouldBeUsed: true).Should().BeFalse();
            _sut.TestLocked(path, shouldBeUsed: false).Should().BeFalse();
        }
    }

    // An empty path names no file: none is in use (as File exist reads it: nothing exists).
    [Fact]
    public void Locked_EmptyPath_IsNotInUse()
    {
        _sut.TestLocked("", shouldBeUsed: true).Should().BeFalse();
        _sut.TestLocked("  ", shouldBeUsed: false).Should().BeTrue();
    }

    // Wildcards: "in use" when any match is in use; "not in use" only when none is.
    [Fact]
    public void Locked_Wildcard_AnyMatchInUse()
    {
        NewFile("one.dat");
        var two = NewFile("two.dat");
        var pattern = Path.Combine(_dir, "*.dat");
        _sut.TestLocked(pattern, shouldBeUsed: true).Should().BeFalse();
        _sut.TestLocked(pattern, shouldBeUsed: false).Should().BeTrue();

        using var held = new FileStream(two, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        _sut.TestLocked(pattern, shouldBeUsed: true).Should().BeTrue();
        _sut.TestLocked(pattern, shouldBeUsed: false).Should().BeFalse();
    }
}
