using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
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

/// <summary>The windows: what they show, the names of their controls, the keyboard, the Presets menu, the process picker.</summary>
[Collection("Windows")]
public sealed class WindowTests(HeadlessSession headless) : WindowTestBase(headless)
{
    // The window grows with the Auto panel and with the log, and comes back to its size.
    [Fact]
    public Task TheWindow_FitsWhatIsOpen() => RunAsync((h, window) =>
    {
        (window.Width, window.Height).Should().Be((835, 531));
        h.Main.ToggleAutoPanelCommand.Execute(null);
        (window.Width, window.Height).Should().Be((535, 275), "the log closes with the panel");
        h.Main.ToggleAutoPanelCommand.Execute(null);
        (window.Width, window.Height).Should().Be((835, 531));
        h.Logs.ToggleCommand.Execute(null);
        (window.Width, window.Height).Should().Be((535, 531));
    });

    // A long log scrolls, down to its first entry: neither it nor the Auto panel leaves the window.
    [Fact]
    public Task ALongLog_Scrolls() => RunAsync((h, window) =>
    {
        double Bottom(Control control) => control.TranslatePoint(new Point(0, control.Bounds.Height), window)!.Value.Y;
        for (var i = 1; i <= 100; i++) h.Logs.Append(new LogEntry(default, LogMode.Manual, $"Entry {i}"));
        Pump(window);
        Bottom(Find<AutomationPanel>(window)).Should().Be(window.Height);

        var log = Find<ListBox>(window, list => NameOf(list) == "Log");
        Bottom(log).Should().Be(window.Height);
        log.ScrollIntoView(99);
        Pump(window);
        var first = Find<ListBoxItem>(log, row => NameOf(row).EndsWith("Entry 1", StringComparison.Ordinal));
        Bottom(first).Should().BeLessThanOrEqualTo(window.Height);

        // On a screen too low for the window, the panel is cut at the bottom; the log still fits.
        (window.MinHeight, window.Height) = (0, 400);
        Pump(window);
        Bottom(Find<AutomationPanel>(window)).Should().Be(531);
        Bottom(log).Should().Be(400);
    });

    // The selected tab and its page are one surface: the tab covers the line that borders the page.
    [Fact]
    public Task TheSelectedTab_JoinsItsPage() => RunAsync((_, window) =>
    {
        double Y(Control control, double y) => control.TranslatePoint(new Point(0, y), window)!.Value.Y;
        var tabs = Find<TabControl>(window);
        var tab = Find<Border>(Find<TabItem>(tabs, static item => item.IsSelected), static part => part.Name == "Face");
        var page = Find<ContentPresenter>(tabs, static part => part.Name == "PART_SelectedContentHost").FindAncestorOfType<Border>()!;
        Y(tab, tab.Bounds.Height).Should().Be(Y(page, page.BorderThickness.Top));
    });

    // Every control that takes the focus says what it is to a screen reader, in each tab, and no two controls
    // of a tab say the same.
    [Fact]
    public Task EveryControl_HasANameOfItsOwn() => RunAsync((h, window) =>
    {
        h.Logs.Append(new LogEntry(default, LogMode.Manual, "Started"));
        var tabs = Find<TabControl>(window);
        for (var i = 0; i < tabs.ItemCount; i++)
        {
            tabs.SelectedIndex = i;
            Pump(window);
            // The switch, the tab and the button of a same trigger share its name.
            var names = window.GetVisualDescendants().OfType<Control>()
                .Where(static control => control is { Focusable: true, IsEffectivelyVisible: true } and not (TabItem or TriggerSwitch or ListBox or TabControl))
                .Select(NameOf).ToList();
            names.Should().HaveCountGreaterThan(50).And.OnlyHaveUniqueItems().And.NotContain(string.Empty)
                .And.NotContain(static name => name.Contains("DiskSpaceTracker."));
        }
    });

    // Tab goes from the first button of the window on: those of the title bar are left to the mouse.
    [Fact]
    public Task Tab_StartsWithTheMainButton() => RunAsync((_, window) =>
    {
        var met = new List<string>();
        for (var i = 0; i < 6; i++)
        {
            window.KeyPressQwerty(PhysicalKey.Tab, RawInputModifiers.None);
            Pump(window);
            met.Add(NameOf((Control)window.FocusManager.GetFocusedElement()!));
        }
        met.Should().Equal("Start", "Auto", "Report", "Reset", "Drive", "Initial free space");
    });

    // While Windows moves the window, the place Avalonia knows of the pointer is not the right one any more: what is there
    // does not answer it, a button and its hand least of all. After the move, even one that fails, all answers again.
    [Fact]
    public Task WhileTheWindowMoves_NothingAnswersThePointer() => RunAsync((_, window) =>
    {
        var button = ButtonNamed(window, "Report");
        var at = button.TranslatePoint(new Point(5, 5), window)!.Value;
        bool Answers() => (window.InputHitTest(at) as Visual)?.FindAncestorOfType<Button>(includeSelf: true) == button;
        button.Cursor.Should().NotBeNull();
        Answers().Should().BeTrue();
        WindowDrag.WithoutPointer(window, () => Answers().Should().BeFalse());
        Answers().Should().BeTrue();
        var fails = () => WindowDrag.WithoutPointer(window, static () => throw new InvalidOperationException());
        fails.Should().Throw<InvalidOperationException>();
        Answers().Should().BeTrue();
    });

    // The four tabs share one view: each keeps its own settings while they are switched.
    [Fact]
    public Task TheTabs_KeepTheirSettings() => RunAsync((h, window) =>
    {
        var tabs = Find<TabControl>(window);
        foreach (var tab in h.Panel.Tabs)
        {
            var odd = (int)tab.Kind % 2 == 1;
            tab.AllConditions = odd;
            tab.Conditions.FileExist.ShouldExist = !odd;
            tab.Conditions.Registry.ShouldExist = odd;
            tab.Conditions.Execute.Path = tab.Header;
            tab.Conditions.TextFile.Comparison = (ComparisonOperator)(int)tab.Kind;
        }
        foreach (var i in new[] { 1, 0, 3, 2, 1, 3, 0 })
        {
            tabs.SelectedIndex = i;
            Pump(window);
            var tab = h.Panel.Tabs[i];
            var view = Find<AutomationTabContent>(window);
            bool Checked(string name) => Find<RadioButton>(view, radio => NameOf(radio) == name).IsChecked == true;
            (Checked("All (and)"), Checked("Any (or)")).Should().Be((tab.AllConditions, !tab.AllConditions));
            (Checked("File exist: yes"), Checked("File exist: no")).Should().Be((!tab.AllConditions, tab.AllConditions));
            Find<TextBox>(view, box => NameOf(box) == "Command").Text.Should().Be(tab.Header);
        }
        foreach (var tab in h.Panel.Tabs)
        {
            var odd = (int)tab.Kind % 2 == 1;
            (tab.AllConditions, tab.Conditions.FileExist.ShouldExist, tab.Conditions.Registry.ShouldExist).Should().Be((odd, !odd, odd));
            (tab.Conditions.Execute.Path, tab.Conditions.TextFile.Comparison).Should().Be((tab.Header, (ComparisonOperator)(int)tab.Kind));
        }
    });

    // The Presets menu, as it is used: a name typed and Enter, a click that applies, two in a row that delete.
    [Fact]
    public Task ThePresetsMenu_SavesAppliesAndDeletes() => RunAsync((h, window) =>
    {
        h.Panel.StartTab.Conditions.WaitTime.Time = "5:00";
        var button = Find<PresetMenuButton>(window).FindControl<Button>("RootButton")!;
        Panel Menu()
        {
            button.Flyout!.ShowAt(button);
            Pump(window);
            return (Panel)((Flyout)button.Flyout).Content!;
        }

        var menu = Menu();
        Click(ButtonNamed(menu, "Save current…"), window);
        var box = Find<TextBox>(menu);
        box.IsFocused.Should().BeTrue();
        box.Text = "mine";
        box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });
        Pump(window);
        h.Presets.PresetNames.Should().Equal("mine");

        h.Panel.StartTab.Conditions.WaitTime.Time = "";
        Click(ButtonNamed(menu, "mine"), window);
        h.Panel.StartTab.Conditions.WaitTime.Time.Should().Be("5:00");
        button.Flyout!.IsOpen.Should().BeFalse();

        var delete = ButtonNamed(menu = Menu(), "Delete mine");
        delete.Focus();
        Click(delete, window);
        (delete.Content, NameOf(delete), h.Presets.PresetNames.Count).Should().Be(("Delete", "Confirm: delete mine", 1));
        ButtonNamed(menu, "mine").Focus();
        (delete.Content, NameOf(delete)).Should().Be(("✕", "Delete mine"), "the focus has left it");
        Click(delete, window);
        Click(delete, window);
        h.Presets.PresetNames.Should().BeEmpty();
    });

    // The process picker: the first match is ready for OK, which closes it with the name.
    [Fact]
    public Task TheProcessPicker_ClosesWithTheNameChosen() => RunAsync((_, window) =>
    {
        var picker = new ProcessPickerWindow { DataContext = new ProcessPickerViewModel(new ProcessConditionService()) };
        var picked = picker.ShowDialog<string?>(window);
        Pump(picker);
        var self = Environment.ProcessPath is { } path ? Path.GetFileNameWithoutExtension(path) : "";
        Find<TextBox>(picker).Text = self;
        Pump(picker);
        NameOf(Find<ListBoxItem>(picker)).Should().StartWith(self);
        Click(ButtonNamed(picker, "OK"), picker);
        picked.IsCompletedSuccessfully.Should().BeTrue();
        picked.Result.Should().BeEquivalentTo(self);
    });
}
