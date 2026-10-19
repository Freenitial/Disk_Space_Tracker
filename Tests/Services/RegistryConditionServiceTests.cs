using System.Runtime.Versioning;
using DiskSpaceTracker.Services;
using FluentAssertions;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace DiskSpaceTracker.Tests.Services;

[SupportedOSPlatform("windows")]
public class RegistryConditionServiceTests
{
    private readonly RegistryConditionService _sut = new(NullLogger<RegistryConditionService>.Instance);

    [Fact]
    public void ExistingMultiSegmentKey_IsFound() =>
        _sut.Test(@"HKLM\SOFTWARE\Microsoft", null, null, shouldExist: true).Should().BeTrue();

    [Fact]
    public void MissingKey_IsNotFound() =>
        _sut.Test(@"HKLM\SOFTWARE\__DST_DoesNotExist__zzz", null, null, shouldExist: true).Should().BeFalse();

    [Fact]
    public void ShouldExistFalse_OnExistingKey_IsFalse() =>
        _sut.Test(@"HKLM\SOFTWARE\Microsoft", null, null, shouldExist: false).Should().BeFalse();

    // A multi-segment WILDCARD path must resolve correctly: the shared base key stays valid for the
    // whole walk in ExpandKeyPaths rather than being disposed mid-walk and swallowed to "not found".
    [Fact]
    public void MultiSegmentWildcardKey_IsFound() =>
        _sut.Test(@"HKLM\SOFTWARE\Micro*", null, null, shouldExist: true).Should().BeTrue();

    [Fact]
    public void HiveRootOnly_IsFound() =>
        _sut.Test("HKLM", null, null, shouldExist: true).Should().BeTrue();

    [Fact]
    public void ExistingValue_IsFound() =>
        _sut.Test(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", null, shouldExist: true)
            .Should().BeTrue();

    [Fact]
    public void MissingValue_IsNotFound() =>
        _sut.Test(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "__Dst_NoSuchValue__", null, shouldExist: true)
            .Should().BeFalse();

    [Fact]
    public void UnknownHive_ReturnsNotFound() =>
        _sut.Test(@"BOGUSHIVE\foo\bar", null, null, shouldExist: true).Should().BeFalse();

    // '/' is part of key names (MIME types), not a separator.
    [Fact]
    public void KeyNameWithSlash_IsFound() =>
        _sut.Test(@"HKCR\MIME\Database\Content Type\text/html", null, null, shouldExist: true).Should().BeTrue();

    // A path written with '/' alone finds no hive that way: it is read with '\'.
    [Fact]
    public void KeyWrittenWithSlashesOnly_IsRead()
    {
        _sut.Test("HKLM/SOFTWARE/Microsoft", null, null, shouldExist: true).Should().BeTrue();
        _sut.Test("HKLM/SOFTWARE/__DST_DoesNotExist__zzz", null, null, shouldExist: true).Should().BeFalse();
    }

    // "(Default)" names the default value whatever its case.
    [Fact]
    public void DefaultValueName_IgnoresCase() =>
        _sut.Test(@"HKCR\.txt", "(default)", null, shouldExist: true).Should().BeTrue();

    // A DWORD compares as its decimal value (CurrentMajorVersionNumber is 10 on Windows 10 and 11).
    [Fact]
    public void DwordData_ComparesAsDecimal() =>
        _sut.Test(@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentMajorVersionNumber", "10", shouldExist: true)
            .Should().BeTrue();

    // A wildcard level holding keys the user may not open (HKLM\SECURITY, HKLM\BCD00000000, HKU\S-1-5-19)
    // skips them: the other matches are still found, instead of the whole search failing.
    [Fact]
    public void WildcardOverAccessDeniedSubkeys_FindsTheReadableMatches()
    {
        _sut.Test(@"HKLM\*\Microsoft", null, null, shouldExist: true).Should().BeTrue();
        _sut.Test(@"HKU\*\Software", null, null, shouldExist: true).Should().BeTrue();
        _sut.Test(@"HKLM\*\Microsoft", null, null, shouldExist: false).Should().BeFalse();
    }
}
