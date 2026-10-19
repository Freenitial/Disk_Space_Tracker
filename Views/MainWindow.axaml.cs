using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using DiskSpaceTracker.Interop;
using DiskSpaceTracker.Services;
using DiskSpaceTracker.ViewModels;

namespace DiskSpaceTracker.Views;

/// <summary>
/// Borderless main window:
/// <list type="bullet">
/// <item>Title bar drag → <see cref="Window.BeginMoveDrag"/>.</item>
/// <item>Help (also F1), Minimize and Close buttons in the title bar.</item>
/// <item>The Auto panel slides in at the bottom and grows the window height.</item>
/// <item>The Logs sidebar slides in at the right and grows the window width.</item>
/// <item>Rounded corners on Windows 11, asked of DWM (<see cref="RoundCorners"/>).</item>
/// </list>
/// The window is non-resizable with fixed sizes.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Base size with no Auto panel and no Logs sidebar, captured from the XAML-declared
    /// Width/Height so the base dimensions have a single source of truth (the XAML) instead of
    /// constants duplicated here.</summary>
    private double _baseWidth;
    private double _baseHeight;
    /// <summary>Height delta when the Auto panel is open: 1px separator + 255px panel.</summary>
    private const double AutoPanelExpandedHeight = 256;
    /// <summary>Width gained by the Logs sidebar when shown (matches the LogsBorder.Width).</summary>
    private const double LogsSidebarWidth = 300;

    /// <summary>The view-model we are currently subscribed to, so we can detach cleanly if the
    /// DataContext is ever reassigned (otherwise the previous VM and its Logs would strand
    /// PropertyChanged subscriptions and keep firing into this window).</summary>
    private MainWindowViewModel? _subscribedVm;

    public MainWindow()
    {
        InitializeComponent();
        // The XAML-declared Width/Height are the single source of truth for the base size.
        _baseWidth = Width;
        _baseHeight = Height;
        DataContextChanged += OnDataContextChanged;
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

    private void OnDataContextChanged(object? sender, System.EventArgs e)
    {
        // Detach the currently-bound view-model (and its Logs) before binding the new DataContext.
        if (_subscribedVm is not null)
        {
            _subscribedVm.PropertyChanged -= OnViewModelPropertyChanged;
            _subscribedVm.Logs.PropertyChanged -= OnLogsPropertyChanged;
            _subscribedVm = null;
        }

        if (DataContext is MainWindowViewModel vm)
        {
            vm.PropertyChanged += OnViewModelPropertyChanged;
            // Subscribe to nested LogsViewModel.IsVisible changes for sidebar resize.
            vm.Logs.PropertyChanged += OnLogsPropertyChanged;
            _subscribedVm = vm;
            ApplyDimensions(vm);
        }
    }

    private void OnViewModelPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.AutoPanelOpen) && DataContext is MainWindowViewModel vm)
            ApplyDimensions(vm);
    }

    private void OnLogsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LogsViewModel.IsVisible) && DataContext is MainWindowViewModel vm)
            ApplyDimensions(vm);
    }

    /// <summary>Recompute and apply window dimensions from the current Auto/Logs state.</summary>
    private void ApplyDimensions(MainWindowViewModel vm)
    {
        var w = _baseWidth + (vm.Logs.IsVisible ? LogsSidebarWidth : 0);
        var h = _baseHeight + (vm.AutoPanelOpen ? AutoPanelExpandedHeight : 0);
        Width = w;
        Height = h;
        MinWidth = w;
        MinHeight = h;
        KeepOnScreen(w, h);
    }

    /// <summary>
    /// The window grows down (Auto) and to the right (Logs) from where it stands: move it up or left
    /// when that would take it past the screen's working area (a small screen, a large scaling), so the
    /// panel does not end up under the taskbar.
    /// </summary>
    private void KeepOnScreen(double width, double height)
    {
        if (!IsVisible || Screens.ScreenFromWindow(this) is not { } screen) return;
        var area = screen.WorkingArea;
        var w = (int)Math.Ceiling(width * screen.Scaling);
        var h = (int)Math.Ceiling(height * screen.Scaling);
        var x = Math.Max(area.X, Math.Min(Position.X, area.Right - w));
        var y = Math.Max(area.Y, Math.Min(Position.Y, area.Bottom - h));
        if (x != Position.X || y != Position.Y) Position = new Avalonia.PixelPoint(x, y);
    }

    protected override void OnOpened(System.EventArgs e)
    {
        base.OnOpened(e);
        RoundCorners();
    }

    /// <summary>
    /// Windows 11 rounds framed windows only: this borderless one opts in through DWM, with the
    /// theme's border color (DstBorderColor, #505050) for the outline along the rounded edge. The
    /// window's resizes (Auto panel, Logs sidebar) keep the shape. On Windows 10 the attributes do
    /// not exist and the calls fail: the corners stay square there, as before.
    /// </summary>
    private void RoundCorners()
    {
        if (!System.OperatingSystem.IsWindows() || TryGetPlatformHandle() is not { Handle: not 0 } handle) return;
        var round = Dwm.DWMWCP_ROUND;
        Dwm.DwmSetWindowAttribute(handle.Handle, Dwm.DWMWA_WINDOW_CORNER_PREFERENCE, ref round, sizeof(int));
        // COLORREF is 0x00BBGGRR.
        var border = 0x00505050;
        Dwm.DwmSetWindowAttribute(handle.Handle, Dwm.DWMWA_BORDER_COLOR, ref border, sizeof(int));
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            BeginMoveDrag(e);
    }

    private void OnHelpClick(object? sender, RoutedEventArgs e) => OpenHelp();

    /// <summary>Time of the last F1 press (Environment.TickCount64).</summary>
    private long _lastF1;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key != Key.F1 || e.Handled) return;
        e.Handled = true;
        // A held key repeats: one page, not one per repetition.
        var now = Environment.TickCount64;
        var repeated = now - _lastF1 < 1000;
        _lastF1 = now;
        if (!repeated) OpenHelp();
    }

    /// <summary>Open the documentation in the browser; say so when that fails.</summary>
    private async void OpenHelp()
    {
        try
        {
            HelpLauncher.Open();
        }
        catch (System.Exception ex)
        {
            await new MessageWindow("Help", $"The documentation could not be opened: {ex.Message}").ShowDialog(this);
        }
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnUnitLeftFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm) vm.Converter.SetActive(true);
    }

    private void OnUnitRightFocus(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainWindowViewModel vm) vm.Converter.SetActive(false);
    }
}
