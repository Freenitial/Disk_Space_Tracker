using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using DiskSpaceTracker.Controls;
using DiskSpaceTracker.Interop;
using DiskSpaceTracker.Models;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;
using DiskSpaceTracker.Views;
using FluentAssertions;
using Xunit;

namespace DiskSpaceTracker.Tests.Views;

/// <summary>The wheel, over all that scrolls in the windows.</summary>
[Collection("Windows")]
public sealed class SmoothWheelTests(HeadlessSession headless) : WindowTestBase(headless)
{
    /// <summary>How far a notch goes in a list that shows more than that, as this Windows is set.</summary>
    private static readonly double Notch = MouseWheel.LinesPerNotch * 30.0;

    private static readonly Pointer Mouse = new(0, PointerType.Mouse, isPrimary: true);

    /// <summary>
    /// Turn the wheel over the middle of a control. As Windows counts them, the notches up are positive. Only the first
    /// step of the move is made then.
    /// </summary>
    private static void Wheel(Control over, double notches, KeyModifiers keys = KeyModifiers.None, bool tilt = false)
    {
        var window = TopLevel.GetTopLevel(over)!;
        var at = over.TranslatePoint(new Point(over.Bounds.Width / 2, over.Bounds.Height / 2), window)!.Value;
        var under = window.InputHitTest(at).Should().BeAssignableTo<Interactive>().Subject;
        (under == over || over.IsVisualAncestorOf(under)).Should().BeTrue($"{under} is there");
        under.RaiseEvent(new PointerWheelEventArgs(under, Mouse, window, at, 0, default, keys, tilt ? new Vector(notches, 0) : new Vector(0, notches)));
    }

    /// <summary>Draw what has just opened, for the pointer to find what is under it.</summary>
    private static async Task DrawAsync(Window window)
    {
        for (var i = 0; i < 5; i++)
        {
            await Task.Delay(1);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Pump(window);
        }
    }

    /// <summary>Let the screen draw until an area moves no more, that is not for three frames.</summary>
    private static async Task SettleAsync(Window window, ScrollViewer area, Action? meanwhile = null)
    {
        var (place, clock, still) = (area.Offset, Stopwatch.StartNew(), Stopwatch.StartNew());
        while (still.ElapsedMilliseconds < 50)
        {
            clock.Elapsed.Should().BeLessThan(TimeSpan.FromSeconds(5), "it stops");
            // Not a sleep: the timers of the application need the thread.
            await Task.Delay(1);
            AvaloniaHeadlessPlatform.ForceRenderTimerTick();
            Pump(window);
            meanwhile?.Invoke();
            if (area.Offset != place) still.Restart();
            place = area.Offset;
        }
    }

    /// <summary>A notch over an area moves it by steps, the first one at once, to the distance set in Windows.</summary>
    private static async Task ShouldScrollSmoothlyAsync(Window window, ScrollViewer area)
    {
        area.Offset = default;
        await DrawAsync(window);
        area.ScrollBarMaximum.Y.Should().BeGreaterThan(Notch);
        List<double> places = [0];
        area.PropertyChanged += (_, change) =>
        {
            if (change.Property == ScrollViewer.OffsetProperty) places.Add(area.Offset.Y);
        };
        Wheel(area, -1);
        area.Offset.Y.Should().BeInRange(1, Notch - 1);
        await SettleAsync(window, area);
        area.Offset.Y.Should().BeApproximately(Math.Min(Notch, area.Viewport.Height), 1);
        places.Should().HaveCountGreaterThan(4).And.BeInAscendingOrder();
    }

    // The log goes all the way, whatever happens meanwhile: entries that come in, above, and the list shifted by them, as
    // Avalonia may do to keep in place what it shows.
    [Fact]
    public Task TheLog_Scrolls_WhileEntriesComeIn() => RunAsync(async (h, window) =>
    {
        for (var i = 1; i <= 200; i++) h.Logs.Append(new LogEntry(default, LogMode.Manual, $"Entry {i}"));
        Pump(window);
        var log = Find<ListBox>(window, static list => NameOf(list) == "Log");
        var area = (ScrollViewer)log.Scroll!;
        await ShouldScrollSmoothlyAsync(window, area);

        area.Offset = new Vector(0, 1000);
        await SettleAsync(window, area);
        var added = 0;
        Wheel(log, -1);
        await SettleAsync(window, area, () =>
        {
            if (added < 5) h.Logs.Append(new LogEntry(default, LogMode.Manual, $"New {++added}"));
        });
        area.Offset.Y.Should().BeApproximately(1000 + Notch, 1);

        area.Offset = new Vector(0, 1000);
        await SettleAsync(window, area);
        Wheel(log, -1);
        area.Offset += new Vector(0, 210);
        await SettleAsync(window, area);
        area.Offset.Y.Should().BeApproximately(1210 + Notch, 1);
    });

    [Fact]
    public Task TheOtherWindows_ScrollToo() => RunAsync(async (_, window) =>
    {
        var picker = new ProcessPickerWindow { DataContext = new ProcessPickerViewModel(new ManyProcesses()) };
        var report = new ReportWindow { DataContext = new ReportWindowViewModel(new StubClipboard(), string.Join('\n', Enumerable.Range(1, 200).Select(static i => $"{i} {new string('x', 300)}"))) };
        foreach (var other in new Window[] { picker, report })
        {
            other.Show(window);
            Pump(other);
            var area = other == picker ? (ScrollViewer)Find<ListBox>(other).Scroll! : Find<ScrollViewer>(Find<TextBox>(other));
            await ShouldScrollSmoothlyAsync(other, area);
            if (other == report)
            {
                // Its long lines: Shift lays the wheel on its side.
                Wheel(area, -1, KeyModifiers.Shift);
                await SettleAsync(other, area);
                area.Offset.X.Should().BeApproximately(Notch, 1);
            }
            other.Close();
        }
    });

    // The Presets menu, which has a window of its own.
    [Fact]
    public Task ThePresetsMenu_ScrollsToo() => RunAsync(async (h, window) =>
    {
        foreach (var i in Enumerable.Range(1, 40))
        {
            h.Presets.NewName = $"Preset {i:00}";
            h.Presets.ConfirmSaveCommand.Execute(null);
        }
        var button = Find<PresetMenuButton>(window).FindControl<Button>("RootButton")!;
        button.Flyout!.ShowAt(button);
        Pump(window);
        var menu = (Panel)((Flyout)button.Flyout).Content!;
        TopLevel.GetTopLevel(menu).Should().NotBeSameAs(window);
        await ShouldScrollSmoothlyAsync(window, Find<ScrollViewer>(menu, static area => area.Content is ItemsControl));
        button.Flyout.Hide();
    });

    // Closed, a drop-down list that has the focus keeps its value whatever the wheel does; open, it scrolls like the rest.
    [Fact]
    public Task ADropDownList_ScrollsOpen_AndIgnoresTheWheelClosed() => RunAsync(async (h, window) =>
    {
        h.Drives.Items = [.. Enumerable.Range('C', 24).Select(static letter => new DriveItem($"{(char)letter}:", "Disk"))];
        h.Main.RefreshDrives();
        var list = Find<ComboBox>(window, static list => NameOf(list) == "Drive");
        list.SelectedIndex = 10;
        Pump(window);
        list.Focus().Should().BeTrue();
        await DrawAsync(window);
        foreach (var tilt in new[] { false, true })
        {
            foreach (var notches in new[] { -1, 1, 1 }) Wheel(list, notches, tilt: tilt);
            Pump(window);
            list.SelectedIndex.Should().Be(10);
        }

        list.IsDropDownOpen = true;
        Pump(window);
        var area = list.GetRealizedContainers().First().FindAncestorOfType<ScrollViewer>()!;
        TopLevel.GetTopLevel(area).Should().NotBeSameAs(window);
        await ShouldScrollSmoothlyAsync(window, area);
        list.SelectedIndex.Should().Be(10);
        list.IsDropDownOpen = false;
    });

    private sealed class ManyProcesses : IProcessConditionService
    {
        public bool Test(string name, bool shouldExist) => false;
        public IReadOnlyList<ProcessGroup> ListProcesses() => [.. Enumerable.Range(1, 200).Select(static i => new ProcessGroup($"program {i:000}", 1))];
    }
}
