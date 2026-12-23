using DiskSpaceTracker.Models;
using DiskSpaceTracker.ViewModels;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.ViewModels;

public class UnitConverterViewModelTests
{
    // Either box drives the other as soon as its text changes, focused or not (Paste, from the menu, does not
    // focus the box).
    [Fact]
    public void EachBox_DrivesTheOther()
    {
        var vm = new UnitConverterViewModel { Left = "1024" };
        vm.Right.Should().Be("1");
        vm.Right = "5";
        vm.Left.Should().Be("5120");
    }

    // A change of unit keeps the number of the box last typed in, or focused.
    [Fact]
    public void AChangeOfUnit_KeepsTheSource()
    {
        var vm = new UnitConverterViewModel { Right = "2", LeftUnit = SpaceUnit.GB };
        (vm.Left, vm.Right).Should().Be(("2", "2"));
        vm.RightUnit = SpaceUnit.MB;
        (vm.Left, vm.Right).Should().Be(("0.001953125", "2"));

        vm.SetSource(left: true);
        vm.RightUnit = SpaceUnit.B;
        (vm.Left, vm.Right).Should().Be(("0.001953125", "2097152"));
    }

    [Fact]
    public void AnUnreadableNumber_EmptiesTheOtherBox()
    {
        var vm = new UnitConverterViewModel { Left = "12" };
        vm.Left = "Infinity";
        vm.Right.Should().BeEmpty();
    }
}
