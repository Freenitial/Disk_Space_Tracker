using Avalonia;
using Avalonia.Automation.Peers;
using Avalonia.Automation.Provider;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DiskSpaceTracker.Views;
using Xunit;

namespace DiskSpaceTracker.Tests.Views;

/// <summary>The application without a screen: its real windows, drawn with real text, driven as a user would.</summary>
public static class HeadlessApp
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<App>()
        .UseSkia()
        // Menus and drop-down lists have a window of their own, as on Windows.
        .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false, OverlayPopups = false });
}

public sealed class HeadlessSession : IDisposable
{
    public HeadlessUnitTestSession Session { get; } = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));

    public void Dispose() => Session.Dispose();
}

/// <summary>Alone: the other tests have timers too, and Avalonia has one UI thread per process.</summary>
[CollectionDefinition("Windows", DisableParallelization = true)]
public sealed class WindowCollection : ICollectionFixture<HeadlessSession>;

/// <summary>What the tests of the windows share: the main window, and what a user does.</summary>
public abstract class WindowTestBase(HeadlessSession headless)
{
    /// <summary>Run a test on the UI thread, over the main window with its Auto panel and its log open.</summary>
    private protected Task RunAsync(Func<Harness, MainWindow, Task> test) => headless.Session.Dispatch(async () =>
    {
        var h = new Harness();
        var window = new MainWindow { DataContext = h.Main };
        window.Show();
        h.Main.ToggleAutoPanelCommand.Execute(null);
        h.Logs.IsVisible = true;
        Pump(window);
        // Drawn once, for the pointer to find what is under it.
        AvaloniaHeadlessPlatform.ForceRenderTimerTick();
        Pump(window);
        await test(h, window);
        window.Close();
        return true;
    }, CancellationToken.None);

    private protected Task RunAsync(Action<Harness, MainWindow> test) => RunAsync((h, window) =>
    {
        test(h, window);
        return Task.CompletedTask;
    });

    protected static void Pump(Window window)
    {
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        Dispatcher.UIThread.RunJobs();
    }

    protected static T Find<T>(Visual root, Func<T, bool>? which = null) where T : Control =>
        root.GetVisualDescendants().OfType<T>().First(control => which is null || which(control));

    protected static string NameOf(Control control) => ControlAutomationPeer.CreatePeerForElement(control).GetName();

    protected static Button ButtonNamed(Visual root, string name) => Find<Button>(root, button => NameOf(button) == name);

    protected static void Click(Button button, Window window)
    {
        ((IInvokeProvider)ControlAutomationPeer.CreatePeerForElement(button)).Invoke();
        Pump(window);
    }
}
