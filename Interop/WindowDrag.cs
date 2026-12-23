using System.Runtime.InteropServices;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;

namespace DiskSpaceTracker.Interop;

/// <summary>
/// Moves a window by the title bar that it draws itself. Windows leads the mouse until the button is let go, and tells the
/// window nothing of it: Avalonia (12.2.2) goes on with the place that the pointer had on the screen when it was pressed,
/// which the window leaves as it moves. At each redraw meanwhile, it looks at what is there now: a button at times, whose
/// hand then shows for a cursor. So nothing in the window answers the pointer until the end of the move.
/// </summary>
internal static partial class WindowDrag
{
    private const uint WM_SYSCOMMAND = 0x0112;
    private const uint WM_LBUTTONUP = 0x0202;

    // SC_MOVE | HTCAPTION: a move that the mouse leads.
    private const int SC_MOVE_BY_MOUSE = 0xF012;

    [StructLayout(LayoutKind.Sequential)]
    private struct Place
    {
        public int X, Y;
    }

    [LibraryImport("user32.dll")]
    private static partial nint SendMessageW(nint window, uint message, nint wParam, nint lParam);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetCursorPos(out Place place);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool ScreenToClient(nint window, ref Place place);

    /// <summary>The window follows the pointer, whose press is given, until it is let go.</summary>
    public static void Move(Window window, PointerPressedEventArgs e)
    {
        // A second finger: the first one leads.
        if (!e.Pointer.IsPrimary) return;
        if (e.Pointer.Type != PointerType.Mouse || window.TryGetPlatformHandle() is not { HandleDescriptor: "HWND" } handle || handle.Handle == 0)
        {
            // A finger or a pen: Avalonia waits for the button that Windows makes of it.
            window.BeginMoveDrag(e);
            return;
        }

        var hwnd = handle.Handle;
        e.Pointer.Capture(null);
        // Posted, as Avalonia does: the press is over before Windows takes the mouse.
        Dispatcher.UIThread.Post(() =>
        {
            WithoutPointer(window, () => SendMessageW(hwnd, WM_SYSCOMMAND, SC_MOVE_BY_MOUSE, 0));
            // Windows kept the release of the button for itself: the window is told of it, where the pointer is now.
            var place = GetCursorPos(out var at) && ScreenToClient(hwnd, ref at) ? at.Y << 16 | at.X & 0xFFFF : -1;
            SendMessageW(hwnd, WM_LBUTTONUP, 0, place);
        }, DispatcherPriority.Send);
    }

    /// <summary>Nothing in the window answers the pointer while this runs.</summary>
    internal static void WithoutPointer(Window window, Action move)
    {
        var content = (InputElement)window.Content!;
        content.IsHitTestVisible = false;
        try
        {
            move();
        }
        finally
        {
            content.IsHitTestVisible = true;
        }
    }
}
