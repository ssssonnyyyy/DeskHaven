using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>Sensor values that need no driver and no admin rights. Null means "not available here".</summary>
internal static class SystemStats
{
    // ---- graphics load, from the same Windows performance counters the Task Manager shows

    [StructLayout(LayoutKind.Sequential)]
    struct CounterValue { public uint Status; public double Value; }

    [StructLayout(LayoutKind.Sequential)]
    struct CounterItem { public IntPtr Name; public CounterValue Value; }

    [DllImport("pdh.dll")] static extern uint PdhOpenQuery(IntPtr source, IntPtr user, out IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);
    [DllImport("pdh.dll")] static extern uint PdhCollectQueryData(IntPtr query);
    [DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
    static extern uint PdhGetArray(IntPtr counter, uint format, ref uint size, out uint count, IntPtr buffer);

    static IntPtr s_query, s_counter;

    /// <summary>Busiest engine type (3D, video, ...), summed over all processes.</summary>
    static double? s_load;
    static long s_loadAt;

    public static double? GpuLoad()
    {
        if (s_loadAt != 0 && Environment.TickCount64 - s_loadAt < 1500) return s_load;
        s_load = MeasureGpuLoad();
        s_loadAt = Environment.TickCount64;
        return s_load;
    }

    static double? MeasureGpuLoad()
    {
        if (s_query == IntPtr.Zero)
        {
            if (PdhOpenQuery(IntPtr.Zero, IntPtr.Zero, out s_query) != 0) return null;
            if (PdhAddEnglishCounter(s_query, @"\GPU Engine(*)\Utilization Percentage", IntPtr.Zero, out s_counter) != 0) return null;
            PdhCollectQueryData(s_query);
            return null; // the first value needs two samples: "–" for a moment instead of a wrong 0 %
        }
        if (PdhCollectQueryData(s_query) != 0) return null;
        uint size = 0;
        PdhGetArray(s_counter, 0x200 /* double */, ref size, out _, IntPtr.Zero);
        if (size == 0) return null;
        var buffer = Marshal.AllocHGlobal((int)size);
        try
        {
            if (PdhGetArray(s_counter, 0x200, ref size, out var count, buffer) != 0) return null;
            int step = Marshal.SizeOf<CounterItem>();
            var engines = new Dictionary<string, double>();
            for (int i = 0; i < count; i++)
            {
                var item = Marshal.PtrToStructure<CounterItem>(buffer + i * step);
                var name = Marshal.PtrToStringUni(item.Name) ?? "";
                int at = name.IndexOf("_luid_", StringComparison.Ordinal);
                if (at < 0) continue;
                var engine = name[at..]; // adapter and engine, without the process id
                engines[engine] = engines.GetValueOrDefault(engine) + item.Value.Value;
            }
            return engines.Count == 0 ? 0 : Math.Min(100, engines.Values.Max());
        }
        finally { Marshal.FreeHGlobal(buffer); }
    }

    // ---- NVIDIA temperature, through the library that comes with the driver

    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlInit_v2();
    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);
    [DllImport("nvml.dll"), DefaultDllImportSearchPaths(DllImportSearchPath.System32)] static extern int nvmlDeviceGetTemperature(IntPtr device, int sensor, out uint temperature);

    static IntPtr s_gpu;
    static bool s_noNvml;


    public static double? GpuTemperature()
    {
        if (s_noNvml) return HwInfo("GPU");
        try
        {
            if (s_gpu == IntPtr.Zero && (nvmlInit_v2() != 0 || nvmlDeviceGetHandleByIndex_v2(0, out s_gpu) != 0)) s_noNvml = true;
            else if (nvmlDeviceGetTemperature(s_gpu, 0, out var t) == 0) return t;
        }
        catch (DllNotFoundException) { s_noNvml = true; }
        catch (EntryPointNotFoundException) { s_noNvml = true; }
        return HwInfo("GPU");
    }

    // ---- values the user shared from HWiNFO ("Report value in Gadget")

    public static double? CpuTemperature() => HwInfo("CPU");

    static double? HwInfo(string part)
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"SOFTWARE\HWiNFO64\VSB");
            if (key == null) return null;
            for (int i = 0; i < 256; i++)
            {
                if (key.GetValue("Label" + i) is not string label) break;
                var value = key.GetValue("Value" + i) as string ?? "";
                if (!value.Contains('°') || !(label + " " + key.GetValue("Sensor" + i)).Contains(part, StringComparison.OrdinalIgnoreCase)) continue;
                var raw = key.GetValue("ValueRaw" + i) as string ?? "";
                if (double.TryParse(raw.Replace(',', '.'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v))
                    return value.Contains("°F") ? (v - 32) * 5 / 9 : v; // HWiNFO may be set to Fahrenheit
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        return null;
    }

    // ---- network

    static long s_down, s_up, s_at;

    /// <summary>Active connection and bytes per second since the last call.</summary>
    static (string Name, double Down, double Up) s_net;

    public static (string Name, double Down, double Up) Network()
    {
        if (s_at != 0 && Environment.TickCount64 - s_at < 1500) return s_net;
        long down = 0, up = 0;
        string name = "";
        try
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up ||
                    n.NetworkInterfaceType is NetworkInterfaceType.Loopback or NetworkInterfaceType.Tunnel ||
                    n.GetIPProperties().GatewayAddresses.Count == 0) continue; // virtual adapters have no gateway
                var s = n.GetIPStatistics();
                down += s.BytesReceived;
                up += s.BytesSent;
                if (name.Length == 0) name = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "WLAN" : "LAN";
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        long now = Environment.TickCount64;
        double seconds = s_at == 0 ? 0 : (now - s_at) / 1000.0;
        var result = (name, seconds > 0 ? Math.Max(0, down - s_down) / seconds : 0, seconds > 0 ? Math.Max(0, up - s_up) / seconds : 0);
        (s_down, s_up, s_at) = (down, up, now);
        return s_net = result;
    }
}
