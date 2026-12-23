using Avalonia;

namespace DiskSpaceTracker;

/// <summary>The entry point.</summary>
internal static class Program
{
    [STAThread]
    public static int Main(string[] args) => BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);

    /// <summary>The application, for <see cref="Main"/> and for the XAML previewer, which looks for this method.</summary>
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            // In software: no GPU, driver, OpenGL, ANGLE or Vulkan is needed, and the linker leaves their part
            // of Skia out. An interface this small asks for no more.
            .With(new Win32PlatformOptions { RenderingMode = [Win32RenderingMode.Software] })
            .LogToTrace();
}
