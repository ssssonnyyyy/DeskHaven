using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using DeskHaven.Fences;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Extras;

/// <summary>
/// Screen brightness, offered like volume channels. External monitors are driven over DDC/CI,
/// laptop panels through Windows (WMI). Monitors answer slowly, so all reading and writing happens
/// in the background; the view only ever sees the last known values.
/// </summary>
internal static class Brightness
{
    public const string Prefix = "bright:", All = "bright:all";
    const string Panel = "bright:panel";
    static readonly TimeSpan MaxAge = TimeSpan.FromSeconds(10);

    sealed record Screen(string Id, string Name, float Level);

    static readonly object Gate = new();
    static List<Screen> _screens = new();
    static readonly Dictionary<string, float> Pending = new();
    static DateTime _read = DateTime.MinValue;
    static bool _busy, _known;

    /// <summary>False until the first read has finished.</summary>
    public static bool Known { get { lock (Gate) return _known; } }

    /// <summary>One channel per controllable screen, and one for all of them if there are several.</summary>
    public static List<Channel> Channels()
    {
        lock (Gate)
        {
            if (!_busy && DateTime.UtcNow - _read > MaxAge) Start();
            var list = _screens.Select(s => new Channel(s.Id, s.Name, s.Level, false)).ToList();
            if (list.Count > 1) list.Insert(0, new Channel(All, L.T("Alle"), _screens.Average(s => s.Level), false));
            return list;
        }
    }

    /// <summary>Takes effect shortly after; while a slider is dragged only the newest value is sent.</summary>
    public static void Set(string id, float level)
    {
        level = Math.Clamp(level, 0, 1);
        lock (Gate)
        {
            foreach (var s in _screens.Where(s => id == All || s.Id == id).ToList())
            {
                Pending[s.Id] = level;
                _screens[_screens.IndexOf(s)] = s with { Level = level };
            }
            if (!_busy) Start();
        }
    }

    static void Start()
    {
        _busy = true;
        Task.Run(Work);
    }

    static void Work()
    {
        try
        {
            while (true)
            {
                KeyValuePair<string, float>[] writes;
                lock (Gate)
                {
                    writes = Pending.ToArray();
                    Pending.Clear();
                }
                if (writes.Length > 0)
                {
                    foreach (var (id, level) in writes) Write(id, level);
                    continue;
                }
                bool stale;
                lock (Gate) stale = DateTime.UtcNow - _read > MaxAge;
                if (stale)
                {
                    var found = Read();
                    lock (Gate)
                    {
                        // a value the user just set wins over what was read before it
                        _screens = found.Select(s => Pending.TryGetValue(s.Id, out var p) ? s with { Level = p } : s).ToList();
                        _read = DateTime.UtcNow;
                        _known = true;
                    }
                    continue;
                }
                lock (Gate)
                {
                    if (Pending.Count > 0) continue;
                    _busy = false;
                    return;
                }
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            lock (Gate)
            {
                Pending.Clear();
                _read = DateTime.UtcNow;
                _known = true;
                _busy = false;
            }
        }
    }

    // ------------------------------------------------------------------ hardware

    static List<Screen> Read()
    {
        var result = new List<Screen>();
        ForEachMonitor((id, number, handle) =>
        {
            if (GetMonitorBrightness(handle, out uint min, out uint current, out uint max) && max > min)
                result.Add(new Screen(id, L.F("Monitor {0}", number), (current - (float)min) / (max - min)));
        });
        try
        {
            if (Wmi() is { } wmi)
                foreach (dynamic m in wmi.ExecQuery("SELECT CurrentBrightness FROM WmiMonitorBrightness"))
                {
                    result.Insert(0, new Screen(Panel, L.T("Laptop-Display"), (byte)m.CurrentBrightness / 100f));
                    break;
                }
        }
        catch (Exception) { } // desktop PCs have no such panel: WMI answers "not supported"
        return result;
    }

    static void Write(string id, float level)
    {
        try
        {
            if (id == Panel)
            {
                if (Wmi() is { } wmi)
                    foreach (dynamic m in wmi.ExecQuery("SELECT * FROM WmiMonitorBrightnessMethods"))
                        m.WmiSetBrightness(0, (byte)Math.Round(level * 100));
                return;
            }
            ForEachMonitor((own, number, handle) =>
            {
                if (own == id && GetMonitorBrightness(handle, out uint min, out _, out uint max) && max > min)
                    SetMonitorBrightness(handle, min + (uint)Math.Round(level * (max - min)));
            });
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    /// <summary>The WMI scripting object that ships with Windows.</summary>
    static dynamic? Wmi()
    {
        if (Type.GetTypeFromProgID("WbemScripting.SWbemLocator") is not { } type) return null;
        dynamic locator = Activator.CreateInstance(type)!;
        return locator.ConnectServer(".", @"root\WMI");
    }

    static void ForEachMonitor(Action<string, int, IntPtr> use)
    {
        int number = 0;
        foreach (var screen in System.Windows.Forms.Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top))
        {
            number++;
            var center = new POINT { X = screen.Bounds.Left + screen.Bounds.Width / 2, Y = screen.Bounds.Top + screen.Bounds.Height / 2 };
            var monitor = MonitorFromPoint(center, MONITOR_DEFAULTTONEAREST);
            if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) continue;
            var physical = new PhysicalMonitor[count];
            if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical)) continue;
            try
            {
                for (int i = 0; i < physical.Length; i++)
                    use($"{Prefix}{screen.DeviceName.TrimStart('\\', '.')}:{i}", number, physical[i].Handle);
            }
            finally { DestroyPhysicalMonitors(count, physical); }
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct PhysicalMonitor
    {
        public IntPtr Handle;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
    }

    [DllImport("dxva2.dll")] static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor, out uint count);
    [DllImport("dxva2.dll")] static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor, uint count, [Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] static extern bool DestroyPhysicalMonitors(uint count, PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);
    [DllImport("dxva2.dll")] static extern bool SetMonitorBrightness(IntPtr monitor, uint value);
}
