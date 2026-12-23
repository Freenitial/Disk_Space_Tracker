using System.Diagnostics;
using DiskSpaceTracker.Services;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

public class ProcessConditionServiceTests
{
    private readonly ProcessConditionService _sut = new();

    private static string Self => Process.GetCurrentProcess().ProcessName;

    [Fact]
    public void AName_IsFound_WithOrWithoutExe_WhateverItsCaseAndQuotes()
    {
        _sut.Test(Self, shouldExist: true).Should().BeTrue();
        _sut.Test(Self.ToUpperInvariant() + ".EXE", shouldExist: true).Should().BeTrue();
        _sut.Test($"\"C:\\Any folder\\{Self}.exe\"", shouldExist: true).Should().BeTrue();
        _sut.Test("dst-no-such-process", shouldExist: true).Should().BeFalse();
        _sut.Test("dst-no-such-process", shouldExist: false).Should().BeTrue();
    }

    [Fact]
    public void APattern_MatchesTheNameWithoutExe()
    {
        _sut.Test(Self[..^1] + "?", shouldExist: true).Should().BeTrue();
        _sut.Test(Self[..^1] + "*.exe", shouldExist: true).Should().BeTrue();
        _sut.Test("dst-no-such-*", shouldExist: true).Should().BeFalse();
    }

    [Fact]
    public void ANumber_IsAProcessId()
    {
        _sut.Test(Environment.ProcessId.ToString(), shouldExist: true).Should().BeTrue();
        _sut.Test("999999998", shouldExist: true).Should().BeFalse();
    }

    // "1234.exe" names a program called 1234: it is not the process whose ID is 1234.
    [Fact]
    public void ANumericProgramName_IsNotAProcessId()
    {
        _sut.Test(Environment.ProcessId + ".exe", shouldExist: true).Should().BeFalse();
        _sut.Test($@"C:\Tools\{Environment.ProcessId}.exe", shouldExist: true).Should().BeFalse();
        _sut.Test($@"C:\Tools\{Environment.ProcessId}", shouldExist: true).Should().BeFalse();
    }

    [Theory]
    [InlineData("  ")]
    [InlineData("\"\"")]
    [InlineData(".exe")]
    public void NoName_IsNoProcess(string name)
    {
        _sut.Test(name, shouldExist: true).Should().BeFalse();
        _sut.Test(name, shouldExist: false).Should().BeTrue();
    }
}
