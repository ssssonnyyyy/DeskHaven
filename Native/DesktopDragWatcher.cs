using System;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Threading;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Native;

/// <summary>
/// Watches left-button drags on the empty Windows desktop (the icon list view).
/// When the rubber band ends without selecting any icon and is big enough, <see cref="Drawn"/>
/// fires with the rectangle in physical pixels.
/// </summary>
internal sealed class DesktopDragWatcher : IDisposable
{
    const int WH_MOUSE_LL = 14;
    const int WM_LBUTTONDOWN = 0x0201, WM_LBUTTONUP = 0x0202;
    const int LVM_GETSELECTEDCOUNT = 0x1032;
    const int MinSizeDip = 90;

    [StructLayout(LayoutKind.Sequential)]
    struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }

    delegate IntPtr LowLevelMouseProc(int nCode, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    static extern IntPtr SetWindowsHookEx(int idHook, LowLevelMouseProc fn, IntPtr hMod, uint threadId);
    [DllImport("user32.dll")] static extern bool UnhookWindowsHookEx(IntPtr hook);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr hook, int nCode, IntPtr wParam, IntPtr lParam);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT pt);
    [DllImport("user32.dll")] static extern IntPtr GetParent(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] internal static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder sb, int max);
    [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr w, IntPtr l);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string? name);

    readonly LowLevelMouseProc _proc; // kept alive, the hook calls it
    readonly Dispatcher _dispatcher;
    IntPtr _hook;
    POINT _start;
    IntPtr _list;
    bool _tracking, _startedOnIcon;

    /// <summary>Any mouse button went down; carries the top level window under the pointer.</summary>
    public event Action<IntPtr>? Pressed;

    public event Action<RECT>? Drawn;
    public bool Enabled { get; set; } = true;

    public DesktopDragWatcher(Dispatcher dispatcher)
    {
        _dispatcher = dispatcher;
        _proc = HookProc;
        _hook = SetWindowsHookEx(WH_MOUSE_LL, _proc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero) Fences.Log.Error(new InvalidOperationException("Mouse hook failed: " + Marshal.GetLastWin32Error()));
    }

    IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        int msg = (int)wParam;
        if (nCode >= 0 && (msg == WM_LBUTTONDOWN || msg == 0x0204 /* right */ || msg == 0x0207 /* middle */))
        {
            var at = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam).pt;
            var top = GetAncestor(WindowFromPoint(at), 2 /* GA_ROOT */);
            _dispatcher.BeginInvoke(() => Pressed?.Invoke(top));
        }
        if (nCode >= 0 && Enabled)
        {
            if (msg == WM_LBUTTONDOWN)
            {
                var info = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                var hwnd = WindowFromPoint(info.pt);
                _tracking = IsDesktopList(hwnd);
                if (_tracking)
                {
                    _start = info.pt;
                    _list = hwnd;
                    _startedOnIcon = false;
                    _dispatcher.BeginInvoke(() => _ = CheckStartAsync(hwnd));
                }
            }
            else if (msg == WM_LBUTTONUP && _tracking)
            {
                _tracking = false;
                var end = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam).pt;
                var rect = new RECT
                {
                    Left = Math.Min(_start.X, end.X), Top = Math.Min(_start.Y, end.Y),
                    Right = Math.Max(_start.X, end.X), Bottom = Math.Max(_start.Y, end.Y),
                };
                var list = _list;
                // released over a haven or another window: something was dragged there
                if (WindowFromPoint(end) != list) return CallNextHookEx(_hook, nCode, wParam, lParam);
                // Never do real work inside a low-level hook: hand it to the UI thread.
                _dispatcher.BeginInvoke(() => _ = EvaluateAsync(rect, list));
            }
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    /// <summary>Pressing on an icon selects it at once, pressing on empty desktop deselects everything.</summary>
    async Task CheckStartAsync(IntPtr list)
    {
        await Task.Delay(30);
        if (SendMessage(list, LVM_GETSELECTEDCOUNT, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero) _startedOnIcon = true;
    }

    async Task EvaluateAsync(RECT r, IntPtr list)
    {
        try
        {
            double scale = DesktopLayer.ScaleAt(new POINT { X = r.Left, Y = r.Top }, out _);
            if (r.Right - r.Left < MinSizeDip * scale || r.Bottom - r.Top < MinSizeDip * scale) return;
            if (_startedOnIcon) return;
            await Task.Delay(80); // let the desktop finish its own rubber-band selection
            // A drag that started on an icon, or a rubber band over icons, leaves icons selected.
            if (SendMessage(list, LVM_GETSELECTEDCOUNT, IntPtr.Zero, IntPtr.Zero) != IntPtr.Zero) return;
            Drawn?.Invoke(r);
        }
        catch (Exception ex) { Fences.Log.Error(ex); }
    }

    static string ClassOf(IntPtr hwnd)
    {
        var sb = new StringBuilder(64);
        GetClassName(hwnd, sb, sb.Capacity);
        return sb.ToString();
    }

    static bool IsDesktopList(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || ClassOf(hwnd) != "SysListView32") return false;
        var view = GetParent(hwnd);
        if (ClassOf(view) != "SHELLDLL_DefView") return false;
        var host = ClassOf(GetParent(view));
        return host is "Progman" or "WorkerW";
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
        _hook = IntPtr.Zero;
    }
}
