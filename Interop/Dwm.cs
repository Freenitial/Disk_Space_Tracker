using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace DiskSpaceTracker.Interop;

/// <summary>
/// The Desktop Window Manager attributes the borderless main window asks for. Windows 11 rounds the
/// corners of framed windows by itself, not of a window without decorations: the window opts in with
/// <see cref="DWMWA_WINDOW_CORNER_PREFERENCE"/>, and <see cref="DWMWA_BORDER_COLOR"/> gives the thin
/// outline DWM then draws along the rounded edge the theme's border color. Windows 10 knows neither
/// attribute: the call fails there and the corners stay square.
/// </summary>
[SupportedOSPlatform("windows")]
internal static partial class Dwm
{
    public const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
    public const int DWMWA_BORDER_COLOR = 34;

    /// <summary>DWM_WINDOW_CORNER_PREFERENCE: round the corners as for any framed window (8 px).</summary>
    public const int DWMWCP_ROUND = 2;

    [LibraryImport("dwmapi.dll")]
    public static partial int DwmSetWindowAttribute(nint hwnd, int attribute, ref int value, int size);
}
