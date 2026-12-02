using System;
using System.Runtime.InteropServices;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Native;

/// <summary>
/// Keeps fence windows on the desktop layer: owned by the shell's desktop window (Progman),
/// so "Show desktop" (Win+D) does not hide them, and always pushed to the bottom of the
/// z-order so they never cover application windows.
/// All Windows-version-specific logic lives here so it can be adapted after shell changes.
/// </summary>
internal static class DesktopLayer
{
    public static readonly int TaskbarCreatedMessage = RegisterWindowMessage("TaskbarCreated");

    public static void Attach(IntPtr hwnd)
    {
        var progman = FindWindow("Progman", null);
        if (progman != IntPtr.Zero)
            SetWindowLongPtr(hwnd, GWLP_HWNDPARENT, progman);

        long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        ex = (ex | WS_EX_TOOLWINDOW) & ~WS_EX_APPWINDOW;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex));

        SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    /// <summary>Call from WM_WINDOWPOSCHANGING: forces every z-order change to the bottom.</summary>
    public static void EnforceBottom(IntPtr lParam)
    {
        var wp = Marshal.PtrToStructure<WINDOWPOS>(lParam);
        if ((wp.flags & SWP_NOZORDER) != 0) return;
        wp.hwndInsertAfter = HWND_BOTTOM;
        Marshal.StructureToPtr(wp, lParam, false);
    }

    public static double ScaleAt(POINT pt, out RECT workArea)
    {
        var mon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(mon, ref mi);
        workArea = mi.rcWork;
        return GetDpiForMonitor(mon, 0, out uint dpi, out _) == 0 ? dpi / 96.0 : 1.0;
    }

    /// <summary>Places a window near the mouse cursor, sized in DIPs, clamped into the work area.</summary>
    public static void PlaceNearCursor(IntPtr hwnd, double widthDip, double heightDip)
    {
        GetCursorPos(out var p);
        double s = ScaleAt(p, out var wa);
        int w = (int)(widthDip * s), h = (int)(heightDip * s);
        int x = Math.Max(wa.Left, Math.Min(p.X - (int)(24 * s), wa.Right - w));
        int y = Math.Max(wa.Top, Math.Min(p.Y - (int)(14 * s), wa.Bottom - h));
        SetWindowPos(hwnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    public static void MonitorRects(POINT pt, out RECT monitor, out RECT work)
    {
        var mon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
        var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
        GetMonitorInfo(mon, ref mi);
        monitor = mi.rcMonitor;
        work = mi.rcWork;
    }

    /// <summary>True if no other monitor lies beyond this point (i.e. it is outside the whole desktop).</summary>
    public static bool IsOutsideDesktop(int x, int y) =>
        MonitorFromPoint(new POINT { X = x, Y = y }, MONITOR_DEFAULTTONULL) == IntPtr.Zero;

    public static bool IsOnAnyMonitor(RECT rc) => MonitorFromRect(ref rc, MONITOR_DEFAULTTONULL) != IntPtr.Zero;
}
