using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Threading;
using DiskSpaceTracker.ViewModels;

namespace DiskSpaceTracker.Controls;

/// <summary>
/// Code-behind for the preset menu button. The Apply / Delete buttons inside the menu pass the bound
/// preset name through their <c>Tag</c> property; this class forwards the click to the corresponding
/// command on <see cref="PresetSelectorViewModel"/>. Using code-behind here avoids the fragile
/// compiled-binding cast chain to the parent UserControl's DataContext. It also drives what is view
/// only: the focus of the name editor, its Enter / Escape keys, and the two-click delete.
/// </summary>
public partial class PresetMenuButton : UserControl
{
    private const string DeleteGlyph = "✕";
    private const string DeleteArmed = "Delete";

    public PresetMenuButton()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private PresetSelectorViewModel? Vm => DataContext as PresetSelectorViewModel;

    // The name editor takes the focus as soon as it shows (the command has just made it visible), so
    // the name can be typed at once.
    private void OnBeginSaveClick(object? sender, RoutedEventArgs e) =>
        Dispatcher.UIThread.Post(() => this.FindControl<TextBox>("NameBox")?.Focus(NavigationMethod.Tab),
            DispatcherPriority.Loaded);

    private void OnNameKeyDown(object? sender, KeyEventArgs e)
    {
        if (Vm is not { } vm) return;
        if (e.Key == Key.Enter)
        {
            if (vm.ConfirmSaveCommand.CanExecute(null)) vm.ConfirmSaveCommand.Execute(null);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            // Escape leaves the editor; the menu stays open (a second Escape closes it).
            vm.CancelSave();
            e.Handled = true;
        }
    }

    // The list is read again at each opening: presets.json may have changed (another instance, a hand edit).
    private void OnFlyoutOpening(object? sender, System.EventArgs e) => Vm?.Reload();

    // A menu closed while a name was being typed starts from the button again next time.
    private void OnFlyoutClosed(object? sender, System.EventArgs e) => Vm?.CancelSave();

    private void OnApplyClick(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { Tag: string name } && Vm is { } vm)
        {
            this.FindControl<Button>("RootButton")?.Flyout?.Hide();
            vm.ApplyCommand.Execute(name);
        }
    }

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string name } button || Vm is not { } vm) return;
        if (!button.Classes.Contains("armed"))
        {
            button.Classes.Add("armed");
            button.Content = DeleteArmed;
            return;
        }
        Disarm(button);
        vm.DeleteCommand.Execute(name);
    }

    // Leaving the row cancels a delete that was armed but not confirmed.
    private void OnRowPointerExited(object? sender, PointerEventArgs e)
    {
        if (sender is not Grid row) return;
        foreach (var child in row.Children)
        {
            if (child is Button button && button.Classes.Contains("armed")) Disarm(button);
        }
    }

    private static void Disarm(Button button)
    {
        button.Classes.Remove("armed");
        button.Content = DeleteGlyph;
    }
}
