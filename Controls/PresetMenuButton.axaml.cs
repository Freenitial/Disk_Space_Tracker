using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using DiskSpaceTracker.ViewModels;
using DiskSpaceTracker.Views;

namespace DiskSpaceTracker.Controls;

/// <summary>
/// The "Presets" button and its menu. The rows give their preset by their Tag; what concerns the view only is
/// here: the focus and the keys of the name box, and the second click that deletes.
/// </summary>
public partial class PresetMenuButton : UserControl
{
    private const string Delete = "✕";
    private const string ConfirmDelete = "Delete";

    public PresetMenuButton()
    {
        InitializeComponent();
        // The menu opens in a window of its own: the main one is told nothing of the wheel there.
        SmoothWheel.Attach(Menu);
    }

    private PresetSelectorViewModel? Presets => DataContext as PresetSelectorViewModel;

    // presets.json may have changed since: another instance, a hand edit.
    private void OnFlyoutOpening(object? sender, EventArgs e) => Presets?.Reload();

    // Closed while a name was being typed, the menu opens again on its button.
    private void OnFlyoutClosed(object? sender, EventArgs e) => Presets?.CancelSave();

    // The name box takes the focus as soon as it shows.
    private void OnBeginSaveClick(object? sender, RoutedEventArgs e) =>
        Dispatcher.UIThread.Post(() => NameBox.Focus(NavigationMethod.Tab), DispatcherPriority.Loaded);

    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (Presets is not { } presets) return;
        if (e.Key == Key.Enter)
        {
            if (presets.ConfirmSaveCommand.CanExecute(null)) presets.ConfirmSaveCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // Back to the button; a second Escape closes the menu.
            presets.CancelSave();
            e.Handled = true;
        }
    }

    private void OnApplyClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name }) return;
        RootButton.Flyout?.Hide();
        Presets?.ApplyCommand.Execute(name);
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name } button) return;
        var confirmed = IsArmed(button);
        Arm(button, !confirmed);
        if (confirmed) Presets?.DeleteCommand.Execute(name);
    }

    // What leaves the ✕ takes back the first click: the focus, or the pointer when it leaves the row.
    private void OnDeleteLostFocus(object? sender, RoutedEventArgs e) => Arm((Button)sender!, false);

    private void OnRowPointerExited(object? sender, PointerEventArgs e)
    {
        foreach (var button in ((Panel)sender!).Children.OfType<Button>().Where(IsArmed)) Arm(button, false);
    }

    /// <summary>Whether the next click on a ✕ deletes: it says so, in red, and to a screen reader.</summary>
    private static bool IsArmed(Button delete) => delete.Classes.Contains("armed");

    private static void Arm(Button delete, bool armed)
    {
        delete.Classes.Set("armed", armed);
        delete.Content = armed ? ConfirmDelete : Delete;
        AutomationProperties.SetName(delete, armed ? $"Confirm: delete {delete.Tag}" : $"Delete {delete.Tag}");
    }
}
