using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>One volume control: the whole device or one program.</summary>
internal sealed record Channel(string Id, string Name, float Level, bool Muted);

internal sealed record AudioDevice(string Id, string Name, bool Default);

/// <summary>Windows Core Audio: playback devices, their volume and the volume of each program.</summary>
internal static class Audio
{
    const int Render = 0, Multimedia = 1, DeviceActive = 1, All = 23;

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class Enumerator { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceEnumerator
    {
        int EnumAudioEndpoints(int flow, int mask, out IMMDeviceCollection devices);
        int GetDefaultAudioEndpoint(int flow, int role, out IMMDevice device);
    }

    [ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDeviceCollection
    {
        int GetCount(out int count);
        int Item(int index, out IMMDevice device);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IMMDevice
    {
        int Activate(ref Guid iid, int context, IntPtr args, [MarshalAs(UnmanagedType.IUnknown)] out object result);
        int OpenPropertyStore(int access, out IPropertyStore store);
        int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
    }

    [StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Format; public int Id; }
    [StructLayout(LayoutKind.Sequential)] struct PropVariant { public ushort Type, R1, R2, R3; public IntPtr Value, Extra; }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant value);

    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPropertyStore
    {
        int GetCount(out int count);
        int GetAt(int index, out PropertyKey key);
        int GetValue(ref PropertyKey key, out PropVariant value);
    }

    [ComImport, Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioEndpointVolume
    {
        int RegisterControlChangeNotify(IntPtr notify);
        int UnregisterControlChangeNotify(IntPtr notify);
        int GetChannelCount(out int count);
        int SetMasterVolumeLevel(float db, ref Guid context);
        int SetMasterVolumeLevelScalar(float level, ref Guid context);
        int GetMasterVolumeLevel(out float db);
        int GetMasterVolumeLevelScalar(out float level);
        int SetChannelVolumeLevel(int channel, float db, ref Guid context);
        int SetChannelVolumeLevelScalar(int channel, float level, ref Guid context);
        int GetChannelVolumeLevel(int channel, out float db);
        int GetChannelVolumeLevelScalar(int channel, out float level);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    [ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionManager2
    {
        int GetAudioSessionControl(IntPtr guid, int flags, out IntPtr control);
        int GetSimpleAudioVolume(IntPtr guid, int flags, out IntPtr volume);
        int GetSessionEnumerator(out IAudioSessionEnumerator sessions);
    }

    [ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionEnumerator
    {
        int GetCount(out int count);
        int GetSession(int index, out IAudioSessionControl2 session);
    }

    [ComImport, Guid("bfb7ff88-7239-4fc9-8fa2-07c950be9c6d"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IAudioSessionControl2
    {
        int GetState(out int state);
        int GetDisplayName([MarshalAs(UnmanagedType.LPWStr)] out string name);
        int SetDisplayName(IntPtr name, IntPtr context);
        int GetIconPath(out IntPtr path);
        int SetIconPath(IntPtr path, IntPtr context);
        int GetGroupingParam(out Guid grouping);
        int SetGroupingParam(IntPtr grouping, IntPtr context);
        int RegisterAudioSessionNotification(IntPtr events);
        int UnregisterAudioSessionNotification(IntPtr events);
        int GetSessionIdentifier(out IntPtr id);
        int GetSessionInstanceIdentifier(out IntPtr id);
        int GetProcessId(out int process);
        [PreserveSig] int IsSystemSoundsSession();
    }

    [ComImport, Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ISimpleAudioVolume
    {
        int SetMasterVolume(float level, ref Guid context);
        int GetMasterVolume(out float level);
        int SetMute([MarshalAs(UnmanagedType.Bool)] bool mute, ref Guid context);
        int GetMute([MarshalAs(UnmanagedType.Bool)] out bool mute);
    }

    // Windows has no public way to switch the default device; this is the interface the sound settings use.
    [ComImport, Guid("870af99c-171d-4f9e-af0d-e63df40c2bc9")] class PolicyClient { }

    [ComImport, Guid("f8679f50-850a-41cf-9c72-430f290290c8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface IPolicyConfig
    {
        int GetMixFormat(); int GetDeviceFormat(); int ResetDeviceFormat(); int SetDeviceFormat();
        int GetProcessingPeriod(); int SetProcessingPeriod(); int GetShareMode(); int SetShareMode();
        int GetPropertyValue(); int SetPropertyValue();
        int SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)] string id, int role);
    }

    static IMMDevice? DefaultDevice() =>
        ((IMMDeviceEnumerator)new Enumerator()).GetDefaultAudioEndpoint(Render, Multimedia, out var d) == 0 ? d : null;

    /// <summary>Every active playback device: a program may be sent to another one than the default.</summary>
    static IEnumerable<IMMDevice> ActiveDevices()
    {
        var all = (IMMDeviceEnumerator)new Enumerator();
        if (all.EnumAudioEndpoints(Render, DeviceActive, out var devices) != 0) yield break;
        devices.GetCount(out var count);
        for (int i = 0; i < count; i++)
            if (devices.Item(i, out var d) == 0) yield return d;
    }

    static T Activate<T>(IMMDevice device)
    {
        var iid = typeof(T).GUID;
        Marshal.ThrowExceptionForHR(device.Activate(ref iid, All, IntPtr.Zero, out var o));
        return (T)o;
    }

    static string NameOf(IMMDevice device)
    {
        if (device.OpenPropertyStore(0, out var store) != 0) return "?";
        var key = new PropertyKey { Format = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), Id = 14 };
        if (store.GetValue(ref key, out var value) != 0) return "?";
        var name = value.Type == 31 ? Marshal.PtrToStringUni(value.Value) ?? "?" : "?";
        PropVariantClear(ref value);
        return name;
    }

    public static List<AudioDevice> Devices()
    {
        var list = new List<AudioDevice>();
        var all = (IMMDeviceEnumerator)new Enumerator();
        string current = "";
        DefaultDevice()?.GetId(out current);
        if (all.EnumAudioEndpoints(Render, DeviceActive, out var devices) != 0) return list;
        devices.GetCount(out var count);
        for (int i = 0; i < count; i++)
        {
            devices.Item(i, out var d);
            d.GetId(out var id);
            list.Add(new AudioDevice(id, NameOf(d), id == current));
        }
        return list;
    }

    public static void SetDefault(string id)
    {
        var policy = (IPolicyConfig)new PolicyClient();
        for (int role = 0; role < 3; role++) Marshal.ThrowExceptionForHR(policy.SetDefaultEndpoint(id, role));
    }

    /// <summary>The device first (Id ""), then one entry per program that plays on it.</summary>
    public static List<Channel> Channels()
    {
        var list = new List<Channel>();
        if (DefaultDevice() is not { } device) return list;
        var master = Activate<IAudioEndpointVolume>(device);
        master.GetMasterVolumeLevelScalar(out var level);
        master.GetMute(out var muted);
        list.Add(new Channel("", L.T("Gesamt"), level, muted));
        var seen = new HashSet<int>();
        foreach (var d in ActiveDevices())
            foreach (var (id, name, volume, _, _) in Sessions(d, seen))
            {
                if (list.Any(c => c.Id == id)) continue;
                volume.GetMasterVolume(out var v);
                volume.GetMute(out var m);
                list.Add(new Channel(id, name, v, m));
            }
        // a process id is given out again later: forget the programs that are gone
        foreach (var gone in Names.Keys.Where(pid => !seen.Contains(pid)).ToList()) Names.Remove(gone);
        return list;
    }

    static IEnumerable<(string Id, string Name, ISimpleAudioVolume Volume, int Pid, int State)> Sessions(IMMDevice device, HashSet<int>? seen = null)
    {
        if (Activate<IAudioSessionManager2>(device).GetSessionEnumerator(out var sessions) != 0) yield break;
        sessions.GetCount(out var count);
        for (int i = 0; i < count; i++)
        {
            sessions.GetSession(i, out var s);
            s.GetState(out var state);
            if (state == 2) continue; // expired
            string id, name; int pid = 0;
            if (s.IsSystemSoundsSession() == 0) { id = "system"; name = L.T("Systemklänge"); }
            else
            {
                s.GetProcessId(out pid);
                seen?.Add(pid);
                try
                {
                    if (!Names.TryGetValue(pid, out var known))
                    {
                        // looking up the product name reads the program file: once per process
                        using var p = Process.GetProcessById(pid);
                        known = (p.ProcessName, Friendly(p) is { Length: > 0 } f ? f : p.ProcessName);
                        Names[pid] = known;
                    }
                    (id, name) = known;
                }
                catch (Exception) { continue; } // the program just ended
            }
            yield return (id, name, (ISimpleAudioVolume)s, pid, state);
        }
    }

    /// <summary>
    /// The volume of the program behind a media session (Windows names it by app id, the mixer by process).
    /// Null if no sound session of that program is open.
    /// </summary>
    public static (string Id, float Level, bool Muted)? ForApp(string appId)
    {
        static string Norm(string s) => new string(s.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        var key = Norm(appId);
        if (key.Length == 0) return null;
        try
        {
            var paths = AppPaths(appId);
            // Chromium browsers and CEF programs (Spotify …) hide their app id: then the one making sound is the best guess
            bool chromium = key.StartsWith("chromium");
            (string Id, ISimpleAudioVolume Volume, int State)? guess = null;
            foreach (var d in ActiveDevices())
                foreach (var (id, name, volume, pid, state) in Sessions(d))
                {
                    if (id == "system") continue;
                    string a = Norm(id), b = Norm(name);
                    bool match = (a.Length >= 3 && key.Contains(a)) || (b.Length >= 3 && key.Contains(b))
                        || (key.Contains("zunemusic") && (a.Contains("mediaplayer") || a.Contains("music") || a.Contains("zune")))
                        || (paths.Count > 0 && PathOf(pid) is { } path && paths.Contains(path));
                    if (!match)
                    {
                        if (chromium && IsChromium(a, pid) && (guess == null || (state == 1 && guess.Value.State != 1)))
                            guess = (id, volume, state);
                        continue;
                    }
                    volume.GetMasterVolume(out var level);
                    volume.GetMute(out var muted);
                    return (id, level, muted);
                }
            if (guess is { } g)
            {
                g.Volume.GetMasterVolume(out var level);
                g.Volume.GetMute(out var muted);
                return (g.Id, level, muted);
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        return null;
    }

    /// <summary>A browser by name, or any program that ships the Chromium Embedded Framework next to its exe.</summary>
    static bool IsChromium(string normalizedName, int pid)
    {
        if (Browsers.Any(normalizedName.Contains)) return true;
        try { return PathOf(pid) is { } path && System.IO.File.Exists(System.IO.Path.Combine(System.IO.Path.GetDirectoryName(path)!, "libcef.dll")); }
        catch (Exception) { return false; }
    }

    static readonly string[] Browsers = { "opera", "chrome", "msedge", "brave", "vivaldi", "chromium", "yandex" };

    [DllImport("kernel32.dll")] static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern int GetApplicationUserModelId(IntPtr process, ref uint length, System.Text.StringBuilder id);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageName(IntPtr process, int flags, System.Text.StringBuilder name, ref int size);

    static readonly Dictionary<int, string?> PathCache = new();
    static readonly Dictionary<string, (HashSet<string> Paths, DateTime At)> AppCache = new();

    static string? PathOf(int pid)
    {
        if (pid == 0) return null;
        if (PathCache.TryGetValue(pid, out var known)) return known;
        string? path = null;
        var h = OpenProcess(0x1000, false, pid); // query limited information
        if (h != IntPtr.Zero)
        {
            var sb = new System.Text.StringBuilder(520);
            int size = sb.Capacity;
            if (QueryFullProcessImageName(h, 0, sb, ref size)) path = sb.ToString().ToLowerInvariant();
            CloseHandle(h);
        }
        if (PathCache.Count > 500) PathCache.Clear();
        return PathCache[pid] = path;
    }

    /// <summary>
    /// Programs like Chromium report a hashed app id that is no program name: find the process that announced
    /// it and take its file, because the sound of a browser comes from a helper process of the same file.
    /// </summary>
    static HashSet<string> AppPaths(string appId)
    {
        if (AppCache.TryGetValue(appId, out var cached) && (cached.Paths.Count > 0 || DateTime.Now - cached.At < TimeSpan.FromSeconds(20)))
            return cached.Paths;
        var paths = new HashSet<string>();
        foreach (var p in Process.GetProcesses())
        {
            using (p)
            {
                var h = OpenProcess(0x1000, false, p.Id);
                if (h == IntPtr.Zero) continue;
                uint len = 256;
                var sb = new System.Text.StringBuilder((int)len);
                if (GetApplicationUserModelId(h, ref len, sb) == 0 && string.Equals(sb.ToString(), appId, StringComparison.OrdinalIgnoreCase)
                    && PathOf(p.Id) is { } path) paths.Add(path);
                CloseHandle(h);
            }
        }
        // Chromium (browsers, CEF programs) sets the id on its windows, not on the process
        EnumWindows((h, _) =>
        {
            try
            {
                if (WindowAppId(h) is { } id && string.Equals(id, appId, StringComparison.OrdinalIgnoreCase))
                {
                    GetWindowThreadProcessId(h, out var pid);
                    if (PathOf((int)pid) is { } path) paths.Add(path);
                }
            }
            catch (Exception) { }
            return true;
        }, IntPtr.Zero);
        AppCache[appId] = (paths, DateTime.Now);
        return paths;
    }

    delegate bool EnumWindowsProc(IntPtr window, IntPtr param);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumWindowsProc proc, IntPtr param);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint pid);
    [DllImport("shell32.dll")] static extern int SHGetPropertyStoreForWindow(IntPtr window, ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object store);

    static string? WindowAppId(IntPtr window)
    {
        var iid = typeof(IPropertyStore).GUID;
        if (SHGetPropertyStoreForWindow(window, ref iid, out var o) != 0 || o is not IPropertyStore store) return null;
        var key = new PropertyKey { Format = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), Id = 5 }; // System.AppUserModel.ID
        if (store.GetValue(ref key, out var value) != 0) return null;
        var id = value.Type == 31 ? Marshal.PtrToStringUni(value.Value) : null;
        PropVariantClear(ref value);
        return id;
    }

    static readonly Dictionary<int, (string Id, string Name)> Names = new();

    static string? Friendly(Process p)
    {
        try { return p.MainModule?.FileVersionInfo.FileDescription; }
        catch (Exception) { return null; } // programs running as admin do not tell
    }

    public static void Set(string id, float? level, bool? mute)
    {
        if (DefaultDevice() is not { } device) return;
        var context = Guid.Empty;
        if (id.Length == 0)
        {
            var master = Activate<IAudioEndpointVolume>(device);
            if (level is { } l) master.SetMasterVolumeLevelScalar(l, ref context);
            if (mute is { } m) master.SetMute(m, ref context);
            return;
        }
        foreach (var d in ActiveDevices())
            foreach (var (sid, _, volume, _, _) in Sessions(d))
            {
                if (sid != id) continue; // a program may hold several sessions
                if (level is { } l) volume.SetMasterVolume(l, ref context);
                if (mute is { } m) volume.SetMute(m, ref context);
            }
    }
}

/// <summary>Volume mixer, with the faders standing (side by side) or lying (one below the other).</summary>
internal sealed class MixerView : ScrollViewer, IDisposable
{
    readonly FenceConfig _config;
    readonly DispatcherTimer _timer;
    readonly Dictionary<string, (Slider Slider, TextBlock Value, TextBlock Name)> _rows = new();
    string _shape = "";
    bool _filling;

    public MixerView(FenceConfig config)
    {
        _config = config;
        Focusable = false;
        SetResourceReference(TemplateProperty, "HavenScrollViewer");
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(1), Update);
        Update();
    }

    public void Rebuild()
    {
        _shape = "";
        Update();
    }

    void Update()
    {
        try
        {
            // The same faders serve the volume mixer, the brightness widget, or both in one.
            bool only = _config.Widget == "Brightness";
            var channels = only ? new List<Channel>() : Audio.Channels();
            if (only || _config.MixerBrightness) channels.AddRange(Brightness.Channels());
            if (only && channels.Count == 0)
            {
                Hint(Brightness.Known
                    ? L.T("Kein Bildschirm lässt sich steuern. Bei externen Monitoren im Monitormenü DDC/CI einschalten.")
                    : "…");
                return;
            }
            bool studio = TryFindResource("StudioLook") is true;
            var shape = studio + "|" + _config.MixerUpright + "|" + string.Join("|", channels.Select(c => c.Id));
            if (shape != _shape) { _shape = shape; Build(channels, studio); }
            _filling = true;
            foreach (var c in channels)
            {
                if (!_rows.TryGetValue(c.Id, out var row)) continue;
                if (!row.Slider.IsMouseCaptureWithin) row.Slider.Value = c.Level * 100;
                row.Value.Text = c.Muted ? L.T("stumm") : $"{c.Level * 100:0} %";
                row.Slider.Opacity = c.Muted ? 0.35 : 1;
                row.Name.Tag = c.Muted;
            }
            _filling = false;
        }
        catch (Exception ex)
        {
            _filling = false;
            Log.Error(ex);
        }
    }

    void Hint(string text)
    {
        if (_shape == "hint:" + text) return;
        _shape = "hint:" + text;
        _rows.Clear();
        var t = WidgetUi.Text(12, 0.7);
        t.Text = text;
        t.TextWrapping = TextWrapping.Wrap;
        t.TextAlignment = TextAlignment.Center;
        t.Margin = new Thickness(14, 10, 14, 10);
        Content = t;
    }

    void Build(List<Channel> channels, bool studio)
    {
        bool only = _config.Widget == "Brightness";
        _rows.Clear();
        var used = new HashSet<int>();
        bool upright = _config.MixerUpright;
        var panel = new StackPanel { Orientation = upright ? Orientation.Horizontal : Orientation.Vertical, Margin = new Thickness(10, 2, 12, 8) };
        if (upright) panel.HorizontalAlignment = HorizontalAlignment.Center;
        VerticalScrollBarVisibility = upright ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = upright ? ScrollBarVisibility.Hidden : ScrollBarVisibility.Disabled;
        foreach (var c in channels)
        {
            var name = WidgetUi.Text(11.5, 1, c.Id.Length == 0 ? FontWeights.SemiBold : FontWeights.Normal);
            name.Text = !only && c.Id == Brightness.All ? L.T("Helligkeit") : c.Name; // between volumes, "All" would not say what
            bool light = c.Id.StartsWith(Brightness.Prefix); // brightness has no mute
            if (!light)
            {
                name.ToolTip = L.T("Klicken: stumm schalten");
                name.Cursor = System.Windows.Input.Cursors.Hand;
            }
            var value = WidgetUi.Text(11, 0.7);
            var slider = Fader(upright);
            var id = c.Id;
            slider.ValueChanged += (_, e) =>
            {
                if (_filling) return;
                try
                {
                    if (light) Brightness.Set(id, (float)(e.NewValue / 100));
                    else Audio.Set(id, (float)(e.NewValue / 100), false);
                    value.Text = $"{e.NewValue:0} %"; slider.Opacity = 1;
                }
                catch (Exception ex) { Log.Error(ex); }
            };
            if (!light) name.MouseLeftButtonDown += (_, e) =>
            {
                e.Handled = true;
                try { Audio.Set(id, null, name.Tag is not true); Update(); }
                catch (Exception ex) { Log.Error(ex); }
            };
            var row = new DockPanel();
            if (upright)
            {
                row.Width = studio ? 54 : 62;
                name.TextAlignment = value.TextAlignment = TextAlignment.Center;
                DockPanel.SetDock(name, Dock.Bottom);
                DockPanel.SetDock(value, Dock.Bottom);
                slider.HorizontalAlignment = HorizontalAlignment.Center;
                row.Children.Add(name);
                row.Children.Add(value);
                row.Children.Add(slider);
                row.SetBinding(HeightProperty, new System.Windows.Data.Binding("ViewportHeight") { Source = this, Converter = new Minus(studio ? 28 : 12) });
            }
            else
            {
                row.Margin = new Thickness(0, 4, 0, 0);
                var head = new DockPanel();
                DockPanel.SetDock(value, Dock.Right);
                head.Children.Add(value);
                head.Children.Add(name);
                DockPanel.SetDock(head, Dock.Top);
                row.Children.Add(head);
                row.Children.Add(slider);
            }
            var key = c.Id.Length == 0 || (c.Id == Brightness.All && _config.Widget == "Brightness") ? "master" : c.Id;
            FenceLook.ColorRow(row, _config, key, studio, ColorSlot(key, used), upright);
            row.Background = Brushes.Transparent; // the whole row answers a right click
            row.Tag = new FenceLook.ColorKey(key, c.Name);
            if (studio)
            {
                var card = new Border
                {
                    Child = row, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)),
                    Padding = upright ? new Thickness(2, 8, 2, 6) : new Thickness(10, 5, 10, 3),
                    Margin = upright ? new Thickness(0, 0, 5, 0) : new Thickness(0, 5, 0, 0),
                };
                if (!upright) row.Margin = new Thickness(0);
                panel.Children.Add(card);
            }
            else panel.Children.Add(row);
            _rows[id] = (slider, value, name);
        }
        Content = panel;
    }

    /// <summary>
    /// Studio color of a channel: taken from its name, so it stays when other programs come and go.
    /// Only if two names meet on one color does the later one move on to the next free color.
    /// </summary>
    static int ColorSlot(string key, HashSet<int> used)
    {
        int slot = key == "master" ? 0 : 1 + (int)(StableHash(key) % 7);
        for (int i = 0; i < 7 && slot != 0 && used.Contains(slot); i++) slot = 1 + slot % 7;
        used.Add(slot);
        return slot;
    }

    /// <summary>The same number for the same name in every run (string.GetHashCode changes per run).</summary>
    static uint StableHash(string s)
    {
        uint h = 2166136261;
        foreach (var ch in s.ToLowerInvariant()) h = (h ^ ch) * 16777619;
        return h;
    }

    sealed class Minus : System.Windows.Data.IValueConverter
    {
        readonly double _by;
        public Minus(double by) => _by = by;
        public object Convert(object value, Type type, object parameter, System.Globalization.CultureInfo culture) => Math.Max(80, (double)value - _by);
        public object ConvertBack(object value, Type type, object parameter, System.Globalization.CultureInfo culture) => throw new NotSupportedException();
    }

    /// <summary>A slider drawn like the bars of the design.</summary>
    static Slider Fader(bool upright)
    {
        var s = new Slider
        {
            Minimum = 0, Maximum = 100, Focusable = false, IsMoveToPointEnabled = true,
            Orientation = upright ? Orientation.Vertical : Orientation.Horizontal,
        };
        s.SetResourceReference(StyleProperty, upright ? "HavenFaderUpright" : "HavenFader");
        return s;
    }

    public void Dispose() => _timer.Stop();
}

/// <summary>All playback devices; a click makes one the default.</summary>
internal sealed class DevicesView : ScrollViewer, IDisposable
{
    readonly DispatcherTimer _timer;
    string _shape = "?";

    public DevicesView()
    {
        Focusable = false;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        SetResourceReference(TemplateProperty, "HavenScrollViewer");
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(2), Update);
        Update();
    }

    void Update()
    {
        try
        {
            var devices = Audio.Devices();
            var shape = string.Join("|", devices.Select(d => d.Id + d.Default));
            if (shape == _shape) return;
            _shape = shape;
            var panel = new StackPanel { Margin = new Thickness(10, 4, 12, 8) };
            foreach (var d in devices)
            {
                var text = WidgetUi.Text(12, 1, d.Default ? FontWeights.SemiBold : FontWeights.Normal);
                text.Text = d.Name;
                if (d.Default) text.SetResourceReference(TextBlock.ForegroundProperty, "PlayForeground");
                var button = new Button { Content = text, Padding = new Thickness(12, 7, 12, 7), Margin = new Thickness(0, 0, 0, 5), ToolTip = d.Name };
                button.SetResourceReference(StyleProperty, d.Default ? "HavenTextButton" : "HavenDeviceButton");
                var id = d.Id;
                button.Click += (_, _) =>
                {
                    try { Audio.SetDefault(id); Update(); }
                    catch (Exception ex)
                    {
                        Log.Error(ex);
                        MessageBox.Show(L.F("Windows hat das Umschalten auf „{0}“ abgelehnt. In den Windows-Soundeinstellungen geht es von Hand.", d.Name),
                            "DeskHaven", MessageBoxButton.OK, MessageBoxImage.Warning);
                    }
                };
                panel.Children.Add(button);
            }
            if (devices.Count == 0)
            {
                var none = WidgetUi.Text(12, 0.7);
                none.Text = L.T("Kein Audiogerät gefunden");
                panel.Children.Add(none);
            }
            Content = panel;
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    public void Dispose() => _timer.Stop();
}
