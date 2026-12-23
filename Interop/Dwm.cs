using System.Runtime.InteropServices;

namespace DiskSpaceTracker.Interop;

/// <summary>The Desktop Window Manager, which draws the edge of the windows.</summary>
internal static partial class Dwm
{
    private const int DWMWA_BORDER_COLOR = 34;

    [LibraryImport("dwmapi.dll")]
    private static partial int DwmSetWindowAttribute(nint window, int attribute, in int value, int size);

    /// <summary>Give the line around a window a color. Windows 10 has none: the call fails, to no effect.</summary>
    public static void SetBorderColor(nint window, byte red, byte green, byte blue) =>
        DwmSetWindowAttribute(window, DWMWA_BORDER_COLOR, red | green << 8 | blue << 16, sizeof(int));
}
