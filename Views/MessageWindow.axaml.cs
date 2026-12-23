using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DiskSpaceTracker.Views;

/// <summary>A message, until OK is pressed.</summary>
public partial class MessageWindow : Window
{
    public MessageWindow() => InitializeComponent();

    public MessageWindow(string title, string message) : this()
    {
        Title = title;
        MessageText.Text = message;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        OkButton.Focus();
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
