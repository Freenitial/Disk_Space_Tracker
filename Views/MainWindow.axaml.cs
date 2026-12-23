using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using DiskSpaceTracker.Interop;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;

namespace DiskSpaceTracker.Views;

/// <summary>
/// The main window. It has no frame of its own: its title bar moves it, and Windows 11 rounds its corners
/// on request (Windows 10 leaves them square). Its size is fixed; it grows with the Auto panel (below) and
/// the log (at the right).
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>What the Auto panel adds to the height: its separator (1) and itself (255).</summary>
    private const double AutoPanelHeight = 256;

    /// <summary>What the log adds to the width.</summary>
    private const double LogsWidth = 300;

    /// <summary>The size without the Auto panel and the log, as the XAML gives it.</summary>
    private readonly double _baseWidth, _baseHeight;

    public MainWindow()
    {
        InitializeComponent();
        SmoothWheel.Attach(this);
        (_baseWidth, _baseHeight) = (Width, Height);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (DataContext is not MainWindowViewModel vm) return;
        vm.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(MainWindowViewModel.AutoPanelOpen)) FitTo(vm);
        };
        vm.Logs.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(LogsViewModel.IsVisible)) FitTo(vm);
        };
    }

    /// <summary>Size the window for what is open.</summary>
    private void FitTo(MainWindowViewModel vm)
    {
        MinWidth = Width = _baseWidth + (vm.Logs.IsVisible ? LogsWidth : 0);
        MinHeight = Height = _baseHeight + (vm.AutoPanelOpen ? AutoPanelHeight : 0);
        KeepOnScreen();
    }

    /// <summary>
    /// Move the window up or to the left when it has just grown past the working area of its screen (a small
    /// one, or a large scaling): the Auto panel would be under the taskbar.
    /// </summary>
    private void KeepOnScreen()
    {
        if (!IsVisible || Screens.ScreenFromWindow(this) is not { } screen) return;
        var (area, size) = (screen.WorkingArea, PixelSize.FromSize(new Size(Width, Height), screen.Scaling));
        var place = new PixelPoint(
            Math.Max(area.X, Math.Min(Position.X, area.Right - size.Width)),
            Math.Max(area.Y, Math.Min(Position.Y, area.Bottom - size.Height)));
        if (place != Position) Position = place;
    }

    protected override void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        // The color of DstBorder, for the line that Windows 11 draws along the rounded edge.
        if (TryGetPlatformHandle() is { } window) Dwm.SetBorderColor(window.Handle, 0x50, 0x50, 0x50);
    }

    // ---- The title bar ------------------------------------------------------------------------------

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed) WindowDrag.Move(this, e);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnHelpClick(object? sender, RoutedEventArgs e) => OpenHelp();

    /// <summary>When F1 was last down. Held, the key repeats: that opens one page, not many.</summary>
    private long _lastF1;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.Key != Key.F1) return;
        e.Handled = true;
        var (now, last) = (Environment.TickCount64, _lastF1);
        _lastF1 = now;
        if (now - last > 1000) OpenHelp();
    }

    /// <summary>Open the documentation in the browser, whose start is not waited for here; say so when it fails.</summary>
    private async void OpenHelp()
    {
        try
        {
            await Task.Run(HelpLauncher.Open);
        }
        catch (Exception ex)
        {
            await new MessageWindow("Help", $"The documentation could not be opened: {ex.Message}").ShowDialog(this);
        }
    }

    // ---- The main area ------------------------------------------------------------------------------

    private void OnDrivesOpened(object? sender, EventArgs e) => (DataContext as MainWindowViewModel)?.RefreshDrives();

    private void OnFirstAmountFocus(object? sender, RoutedEventArgs e) => (DataContext as MainWindowViewModel)?.Converter.SetSource(left: true);

    private void OnSecondAmountFocus(object? sender, RoutedEventArgs e) => (DataContext as MainWindowViewModel)?.Converter.SetSource(left: false);
}
