using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using Avalonia.Markup.Xaml;
using DiskSpaceTracker.ViewModels;

namespace DiskSpaceTracker.Views;

/// <summary>
/// Modal process picker. Closes with the picked process name (without ".exe") or null on
/// cancel. The view-model is recreated by DI on every open so the list is fresh.
/// </summary>
public partial class ProcessPickerWindow : Window
{
    public ProcessPickerWindow()
    {
        InitializeComponent();
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    protected override void OnOpened(System.EventArgs e)
    {
        base.OnOpened(e);
        this.FindControl<TextBox>("SearchBox")?.Focus();
    }

    // A double-click picks the row under the pointer, not one on the scroll bar or the empty space.
    private void OnRowDoubleTapped(object? sender, TappedEventArgs e)
    {
        if ((e.Source as Avalonia.Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true) is not null)
            OnPick(sender, e);
    }

    private void OnPick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is ProcessPickerViewModel { SelectedItem: { } item }) Close(item.Name);
    }

    private void OnCancel(object? sender, RoutedEventArgs e) => Close(null);
}
