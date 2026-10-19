using DiskSpaceTracker.ViewModels;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.ViewModels;

public class UnitConverterViewModelTests
{
    // Either box drives the other as soon as its text changes, focused or not (a paste from the
    // context menu does not focus the box).
    [Fact]
    public void EachBox_DrivesTheOther_WithoutFocus()
    {
        var vm = new UnitConverterViewModel();
        vm.Left = "1024";
        vm.Right.Should().Be("1");

        vm.Right = "5";
        vm.Left.Should().Be("5120");
    }

    // A unit change keeps the number of the box last typed in.
    [Fact]
    public void UnitChange_KeepsTheBoxLastTypedIn()
    {
        var vm = new UnitConverterViewModel();
        vm.Right = "2";
        vm.LeftUnit = "GB";
        vm.Right.Should().Be("2");
        vm.Left.Should().Be("2");
    }

    [Fact]
    public void UnreadableInput_EmptiesTheOtherBox()
    {
        var vm = new UnitConverterViewModel();
        vm.Left = "12";
        vm.Left = "Infinity";
        vm.Right.Should().BeEmpty();
    }
}
