using Avalonia.Controls;
using Avalonia.Interactivity;

namespace DiskSpaceTracker.Views;

/// <summary>The report.</summary>
public partial class ReportWindow : Window
{
    public ReportWindow()
    {
        InitializeComponent();
        SmoothWheel.Attach(this);
    }

    private void OnClose(object? sender, RoutedEventArgs e) => Close();
}
