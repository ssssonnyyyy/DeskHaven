using DeskHaven.Extras;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Threading;
using DeskHaven.Native;
using DeskHaven.Sorting;
using Microsoft.Win32;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Fences;

/// <summary>
/// Owns all fence windows and the layout. Keeps %USERPROFILE%\DeskHaven in sync with the fences:
/// a folder there = a fence (new folder -> new fence, rename -> new title, delete -> fence removed, restorable).
/// </summary>
public sealed class FenceManager
{
    const int MaxRemembered = 15;

    readonly LayoutStore _store = new();
    readonly List<FenceWindow> _windows = new();
    readonly DispatcherTimer _saveTimer;
    LayoutFile _layout = new();
    FileSystemWatcher? _rootWatcher;
    SettingsWindow? _settingsWindow;
    DesktopDragWatcher? _dragWatcher;

    public static string Root =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "DeskHaven");

    /// <summary>Folders of removed fences are parked here (hidden) instead of being deleted.</summary>
    public static string ParkRoot => Path.Combine(Root, ".entfernt");

    public GlobalSettings Settings => _layout.Settings;
    public IReadOnlyList<FenceConfig> Removed => _layout.Removed;

    public FenceManager()
    {
        _saveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(600) };
        _saveTimer.Tick += (_, _) => SaveNow();
    }

    public void Start()
    {
        _layout = _store.Load();
        LegacyMigration.FixPaths(_layout);
        L.SetLanguage(_layout.Settings.Language);
        Directory.CreateDirectory(Root);

        UpdateExtras(); // before the fences open: they ask for the wallpaper color
        foreach (var c in _layout.Fences.ToList())
        {
            if (c.Tabs.Count == 0) { _layout.Fences.Remove(c); continue; }
            Open(c);
        }

        bool firstRun = _layout.Fences.Count == 0 && !ManagedFolders().Any();
        if (firstRun) Directory.CreateDirectory(Path.Combine(Root, L.T("Ablage")));

        SyncRootFolders();
        StartRootWatcher();
        _dragWatcher = new DesktopDragWatcher(Dispatcher.CurrentDispatcher) { Enabled = Settings.DrawToCreate };
        _dragWatcher.Drawn += r => CreateFence(null, null, r);
        _dragWatcher.Pressed += ClearSelections;
        if (firstRun) Dispatcher.CurrentDispatcher.BeginInvoke(OpenWelcome, DispatcherPriority.ApplicationIdle);
        SaveSoon();
    }

    /// <summary>
    /// Havens sit on the desktop and often never lose focus, so the selection is cleared by watching clicks.
    /// Our own menus and dialogs keep it, they act on the selected files.
    /// </summary>
    void ClearSelections(IntPtr clicked)
    {
        if (_windows.All(w => w.Hwnd != clicked))
        {
            DesktopDragWatcher.GetWindowThreadProcessId(clicked, out var process);
            if (process == (uint)Environment.ProcessId) return;
        }
        foreach (var w in _windows)
            if (w.Hwnd != clicked) w.ClearSelection();
    }

    FenceWindow Open(FenceConfig config)
    {
        var w = new FenceWindow(this, config);
        _windows.Add(w);
        w.Show();
        return w;
    }

    // ------------------------------------------------------------------ create / remove / restore

    /// <summary>Several new fences at once (e.g. no stored layout) must not pile up: tile them.</summary>
    internal void MoveToFreeSpot(FenceWindow window)
    {
        var r = window.GetRect();
        var others = _windows.Where(w => w != window).Select(w => w.GetRect()).ToList();
        bool Free(int x, int y, int width, int height) =>
            others.All(o => x >= o.Right || x + width <= o.Left || y >= o.Bottom || y + height <= o.Top);

        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (Free(r.Left, r.Top, w, h)) return;
        DesktopLayer.MonitorRects(new POINT { X = r.Left, Y = r.Top }, out _, out var wa);
        const int gap = 8;
        for (int y = wa.Top + gap; y + h <= wa.Bottom; y += h + gap)
            for (int x = wa.Left + gap; x + w <= wa.Right; x += w + gap)
                if (Free(x, y, w, h))
                {
                    SetWindowPos(window.Hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
                    return;
                }
    }

    /// <summary>Creates a fence. Without a folder, a new one is created in the DeskHaven folder.</summary>
    public void CreateFence(string? folder, string? title = null) => CreateFence(folder, title, null);

    /// <summary>Same, optionally at a given rectangle (physical pixels), e.g. one drawn on the desktop.</summary>
    internal void CreateFence(string? folder, string? title, RECT? bounds)
    {
        if (folder == null)
        {
            var name = UniqueName(Root, title ?? L.T("Neues DeskHaven"));
            folder = Path.Combine(Root, name);
            Directory.CreateDirectory(folder); // the root watcher sees it, but the fence below exists by then
            title = name;
        }
        var config = new FenceConfig();
        if (bounds is RECT b)
        {
            config.X = b.Left; config.Y = b.Top;
            config.Width = b.Right - b.Left; config.Height = b.Bottom - b.Top;
        }
        config.Tabs.Add(new FenceTab { Title = title ?? Path.GetFileName(Path.TrimEndingDirectorySeparator(folder)), Folder = folder });
        _layout.Fences.Add(config);
        Open(config);
        SaveSoon();
    }

    static string WidgetTitle(string kind) => kind switch
    {
        "Calendar" => "Kalender",
        "Inbox" => "Eingang",
        "Clock" => "Uhr",
        "Countdown" => "Countdown",
        "Note" => "Notiz",
        "System" => "System",
        "Mixer" => "Lautstärke",
        "Devices" => "Audioausgabe",
        "Brightness" => "Helligkeit",
        "Combo" => "Kombi",
        _ => "Medien",
    };

    /// <summary>Every folder shown anywhere, with its tab title.</summary>
    internal List<(string Folder, string Title)> HavenFolders() =>
        _layout.Fences.Where(c => !c.IsWidget).SelectMany(c => c.Tabs).Select(t => (t.Folder, t.Title)).ToList();

    // ------------------------------------------------------------------ quick search and wallpaper color

    HotKey? _hotKey;
    DispatcherTimer? _wallpaperTimer;
    string _wallpaperKey = "";

    /// <summary>The color of the desktop background, while that option is on.</summary>
    internal string? WallpaperHex { get; private set; }

    public void OpenQuickSearch() => QuickSearch.Toggle(HavenFolders);

    void UpdateExtras()
    {
        if (Settings.QuickSearch) _hotKey ??= new HotKey(OpenQuickSearch);
        else { _hotKey?.Dispose(); _hotKey = null; }

        if (!Settings.WallpaperColor)
        {
            _wallpaperTimer?.Stop();
            _wallpaperTimer = null;
            _wallpaperKey = "";
            WallpaperHex = null;
            return;
        }
        if (_wallpaperTimer != null) return;
        _wallpaperTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        _wallpaperTimer.Tick += (_, _) => { if (ReadWallpaper()) foreach (var w in _windows) w.ApplyAppearance(); };
        _wallpaperTimer.Start();
        ReadWallpaper();
    }

    /// <summary>True if the color changed.</summary>
    bool ReadWallpaper()
    {
        var file = WallpaperColor.Source();
        if (file == null) return false;
        var key = file + File.GetLastWriteTimeUtc(file).Ticks;
        if (key == _wallpaperKey) return false;
        _wallpaperKey = key;
        var hex = WallpaperColor.FromFile(file) is { } c ? FenceLook.ToHex(c) : null;
        if (hex == WallpaperHex) return false;
        WallpaperHex = hex;
        return true;
    }

    /// <summary>A widget is a haven window without a folder; it shares design, docking and roll-up.</summary>
    public void CreateWidget(string kind)
    {
        var config = new FenceConfig { Widget = kind };
        config.Tabs.Add(new FenceTab { Title = L.T(WidgetTitle(kind)) });
        _layout.Fences.Add(config);
        Open(config);
        SaveSoon();
    }

    public void CreateFenceForPickedFolder()
    {
        var dlg = new OpenFolderDialog { Title = L.T("Ordner für das neue DeskHaven wählen") };
        if (dlg.ShowDialog() == true) CreateFence(dlg.FolderName);
    }

    /// <summary>Removes a fence. Nothing is deleted: managed folders are parked, the fence goes to the "removed" list.</summary>
    public void RemoveFence(FenceWindow w)
    {
        var c = w.Config;
        w.CaptureBounds();
        CloseWindow(w);
        foreach (var t in c.Tabs) Park(t);
        Remember(c);
        SaveNow();
    }

    void CloseWindow(FenceWindow w)
    {
        _layout.Fences.Remove(w.Config);
        _windows.Remove(w);
        w.AllowClose();
        w.Close();
    }

    void Park(FenceTab t)
    {
        if (!IsManaged(t.Folder) || !Directory.Exists(t.Folder) || UsedBySection(t.Folder)) return;
        try
        {
            var park = Directory.CreateDirectory(ParkRoot);
            park.Attributes |= FileAttributes.Hidden;
            var target = Path.Combine(ParkRoot, UniqueName(ParkRoot, Path.GetFileName(t.Folder)));
            Directory.Move(t.Folder, target);
            t.Folder = target;
        }
        catch (Exception ex)
        {
            Log.Error(ex); // e.g. folder open in another program: it simply stays where it is
        }
    }

    void Remember(FenceConfig c)
    {
        c.RemovedAt = DateTime.Now;
        _layout.Removed.Insert(0, c);
        while (_layout.Removed.Count > MaxRemembered) _layout.Removed.RemoveAt(_layout.Removed.Count - 1);
    }

    public void RestoreFromTray(FenceConfig c)
    {
        if (!c.IsWidget && !c.Tabs.Any(t => Directory.Exists(t.Folder)))
        {
            MessageBox.Show(
                L.T("Der Ordner dieses DeskHavens existiert nicht mehr. Liegt er im Papierkorb, stelle ihn dort wieder her: Dann erscheint das DeskHaven automatisch wieder."), "DeskHaven", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        Restore(c);
    }

    void Restore(FenceConfig c)
    {
        _layout.Removed.Remove(c);
        c.RemovedAt = null;
        foreach (var t in c.Tabs)
        {
            if (!FileOps.IsSameOrInside(t.Folder, ParkRoot) || !Directory.Exists(t.Folder)) continue;
            try
            {
                var target = Path.Combine(Root, UniqueName(Root, Path.GetFileName(t.Folder)));
                Directory.Move(t.Folder, target);
                t.Folder = target;
            }
            catch (Exception ex)
            {
                Log.Error(ex);
            }
        }
        _layout.Fences.Add(c);
        Open(c);
        SaveSoon();
    }

    // ------------------------------------------------------------------ stacks (tabs)

    public void MergeInto(FenceWindow source, FenceWindow target)
    {
        var tabs = source.Config.Tabs.ToList();
        CloseWindow(source);
        target.AddTabs(tabs);
        SaveSoon();
    }

    public void AddTab(FenceWindow w)
    {
        var name = UniqueName(Root, L.T("Neuer Tab"));
        var folder = Path.Combine(Root, name);
        Directory.CreateDirectory(folder); // referenced below before the root watcher reacts
        w.AddTabs(new List<FenceTab> { new() { Title = name, Folder = folder } });
        w.ShowNewTab();
        SaveSoon();
    }

    /// <summary>Same as removing a haven: parked and restorable, nothing is deleted.</summary>
    public void RemoveTab(FenceWindow w, int index)
    {
        if (DetachTab(w, index) is { } alone) RemoveFence(alone);
    }

    public FenceWindow? DetachTab(FenceWindow w, int index)
    {
        if (w.Config.Tabs.Count < 2 || index < 0 || index >= w.Config.Tabs.Count) return null;
        var tab = w.Config.Tabs[index];
        w.Config.Tabs.RemoveAt(index);
        w.OnTabsChanged();

        w.CaptureBounds();
        var c = new FenceConfig
        {
            X = w.Config.X + w.Config.Width + 12,
            Y = w.Config.Y,
            Width = w.Config.Width,
            Height = w.Config.Height,
        };
        c.CopyLookFrom(w.Config);
        c.Tabs.Add(tab);
        _layout.Fences.Add(c);
        var opened = Open(c);
        SaveSoon();
        return opened;
    }

    // ------------------------------------------------------------------ magnetic snapping and attached groups

    /// <summary>All fences touching <paramref name="start"/> directly or through others (locked ones stay put).</summary>
    public List<FenceWindow> GetAttachedGroup(FenceWindow start)
    {
        var rects = _windows.ToDictionary(w => w, w => w.GetRect());
        var result = new List<FenceWindow>();
        var seen = new HashSet<FenceWindow> { start };
        var queue = new Queue<FenceWindow>();
        if (start.Config.Detached) return result;
        queue.Enqueue(start);
        while (queue.Count > 0)
        {
            var a = queue.Dequeue();
            foreach (var b in _windows)
            {
                if (seen.Contains(b) || b.IsLocked || b.Config.Detached || !Touching(rects[a], rects[b])) continue;
                seen.Add(b);
                result.Add(b);
                queue.Enqueue(b);
            }
        }
        return result;
    }

    /// <summary>The side on which this haven touches another one, or null.</summary>
    internal string? NeighbourSide(FenceWindow w)
    {
        var a = w.GetRect();
        const int tol = 3;
        foreach (var o in _windows)
        {
            if (o == w) continue;
            var b = o.GetRect();
            bool vOverlap = a.Top < b.Bottom && b.Top < a.Bottom, hOverlap = a.Left < b.Right && b.Left < a.Right;
            if (vOverlap && Math.Abs(a.Right - b.Left) <= tol) return "Right";
            if (vOverlap && Math.Abs(b.Right - a.Left) <= tol) return "Left";
            if (hOverlap && Math.Abs(a.Bottom - b.Top) <= tol) return "Bottom";
            if (hOverlap && Math.Abs(b.Bottom - a.Top) <= tol) return "Top";
        }
        return null;
    }

    internal bool HasNeighbour(FenceWindow w)
    {
        var r = w.GetRect();
        return _windows.Any(o => o != w && Touching(r, o.GetRect()));
    }

    /// <summary>
    /// A fence dropped next to another takes over its height (side by side) or width (above/below)
    /// if the two are already similar; the closest match wins. Differences over a third stay.
    /// </summary>
    internal RECT MatchNeighbourSize(FenceWindow w, RECT r)
    {
        RECT result = r;
        double bestX = 1.0 / 3, bestY = 1.0 / 3;
        foreach (var other in _windows)
        {
            if (other == w || other.IsShownCollapsed) continue;
            var o = other.GetRect();
            if (!Touching(r, o)) continue;
            bool sideBySide = r.Top < o.Bottom && o.Top < r.Bottom &&
                              (Math.Abs(r.Right - o.Left) <= 3 || Math.Abs(o.Right - r.Left) <= 3);
            if (sideBySide)
            {
                double diff = Math.Abs((r.Bottom - r.Top) - (o.Bottom - o.Top)) / (double)(o.Bottom - o.Top);
                if (diff < bestY) { bestY = diff; result.Top = o.Top; result.Bottom = o.Bottom; }
            }
            else
            {
                double diff = Math.Abs((r.Right - r.Left) - (o.Right - o.Left)) / (double)(o.Right - o.Left);
                if (diff < bestX) { bestX = diff; result.Left = o.Left; result.Right = o.Right; }
            }
        }
        return result;
    }

    static bool Touching(RECT a, RECT b, int tol = 3)
    {
        bool vOverlap = a.Top < b.Bottom && b.Top < a.Bottom;
        bool hOverlap = a.Left < b.Right && b.Left < a.Right;
        return (vOverlap && (Math.Abs(a.Right - b.Left) <= tol || Math.Abs(b.Right - a.Left) <= tol)) ||
               (hOverlap && (Math.Abs(a.Bottom - b.Top) <= tol || Math.Abs(b.Bottom - a.Top) <= tol));
    }

    /// <summary>Correction that makes the proposed rectangle snap to nearby edges of other fences.</summary>
    internal (int Dx, int Dy) Snap(RECT p, HashSet<FenceWindow> exclude, int th)
    {
        int bestDx = 0, bestX = th + 1, bestDy = 0, bestY = th + 1;
        foreach (var w in _windows)
        {
            if (exclude.Contains(w)) continue;
            var o = w.GetRect();
            bool nearV = p.Top < o.Bottom + th && p.Bottom > o.Top - th;
            bool nearH = p.Left < o.Right + th && p.Right > o.Left - th;
            if (nearV)
                foreach (var d in new[] { o.Right - p.Left, o.Left - p.Right, o.Left - p.Left, o.Right - p.Right })
                    if (Math.Abs(d) < bestX) { bestX = Math.Abs(d); bestDx = d; }
            if (nearH)
                foreach (var d in new[] { o.Bottom - p.Top, o.Top - p.Bottom, o.Top - p.Top, o.Bottom - p.Bottom })
                    if (Math.Abs(d) < bestY) { bestY = Math.Abs(d); bestDy = d; }
        }
        return (bestX <= th ? bestDx : 0, bestY <= th ? bestDy : 0);
    }

    /// <summary>Vertical and horizontal edge lines of all other fences (for snapping while resizing).</summary>
    public (List<int> Xs, List<int> Ys) EdgeLines(FenceWindow except)
    {
        var xs = new List<int>();
        var ys = new List<int>();
        foreach (var w in _windows)
        {
            if (w == except) continue;
            var r = w.GetRect();
            xs.Add(r.Left); xs.Add(r.Right);
            ys.Add(r.Top); ys.Add(r.Bottom);
        }
        return (xs, ys);
    }

    internal FenceWindow? FenceWithTitleAt(POINT p, FenceWindow except) =>
        _windows.FirstOrDefault(w => w != except && !w.Config.IsWidget && w.TitleContains(p));

    // ------------------------------------------------------------------ DeskHaven folder <-> fences

    public bool IsManaged(string folder) =>
        FileOps.PathsEqual(Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(folder)), Root);

    static bool IsHiddenDir(string dir)
    {
        if (Path.GetFileName(dir).StartsWith('.')) return true;
        try { return (File.GetAttributes(dir) & (FileAttributes.Hidden | FileAttributes.System)) != 0; }
        catch { return true; }
    }

    IEnumerable<string> ManagedFolders() =>
        Directory.Exists(Root) ? Directory.EnumerateDirectories(Root).Where(d => !IsHiddenDir(d)) : Enumerable.Empty<string>();

    internal bool IsReferenced(string folder) =>
        _windows.Any(w => w.Config.Tabs.Any(t => FileOps.PathsEqual(t.Folder, folder))) || UsedBySection(folder);

    /// <summary>A folder shown as a section of a combo haven: it has no haven of its own and is never parked.</summary>
    bool UsedBySection(string folder) =>
        _layout.Fences.Any(c => c.Sections.Any(s => s.Tabs.Any(t => FileOps.PathsEqual(t.Folder, folder))));

    int _picking;

    /// <summary>
    /// Picks the folder of a combo section. A folder made inside the dialog must not get its own haven first,
    /// so new folders in the DeskHaven folder are only looked at again once the section knows its folder.
    /// </summary>
    internal void PickSectionFolder(Window? owner, string? initial, Action<string> use)
    {
        _picking++;
        try
        {
            var dlg = new OpenFolderDialog { Title = L.T("Ordner für den Bereich wählen") };
            if (Directory.Exists(initial)) dlg.InitialDirectory = initial;
            if (owner != null ? dlg.ShowDialog(owner) == true : dlg.ShowDialog() == true) use(dlg.FolderName);
        }
        finally
        {
            _picking--;
            if (_picking == 0) Dispatch(SyncRootFolders);
        }
    }

    FenceConfig? FindRemoved(string folder) =>
        _layout.Removed.FirstOrDefault(c => c.Tabs.Any(t => FileOps.PathsEqual(t.Folder, folder)));

    /// <summary>Every visible folder in the DeskHaven folder gets a fence.</summary>
    void SyncRootFolders()
    {
        foreach (var dir in ManagedFolders().ToList())
            OnRootCreated(dir);
    }

    void StartRootWatcher()
    {
        _rootWatcher?.Dispose();
        try
        {
            _rootWatcher = new FileSystemWatcher(Root) { IncludeSubdirectories = false, NotifyFilter = NotifyFilters.DirectoryName };
            _rootWatcher.Created += (_, e) => Dispatch(() => OnRootCreated(e.FullPath));
            _rootWatcher.Deleted += (_, e) => Dispatch(() => OnRootDeleted(e.FullPath));
            _rootWatcher.Renamed += (_, e) => Dispatch(() => OnRootRenamed(e.OldFullPath, e.FullPath));
            _rootWatcher.Error += (_, _) => Dispatch(() => { StartRootWatcher(); SyncRootFolders(); });
            _rootWatcher.EnableRaisingEvents = true;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    static void Dispatch(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

    void OnRootCreated(string path)
    {
        if (_picking > 0 || !Directory.Exists(path) || IsHiddenDir(path) || IsReferenced(path)) return;
        var removed = FindRemoved(path); // e.g. restored from the recycle bin
        if (removed != null) Restore(removed);
        else CreateFence(path);
    }

    void OnRootDeleted(string path)
    {
        if (Directory.Exists(path)) return;
        foreach (var w in _windows.ToList())
        {
            var gone = w.Config.Tabs.Where(t => FileOps.PathsEqual(t.Folder, path)).ToList();
            if (gone.Count == 0) continue;
            w.CaptureBounds();
            if (gone.Count == w.Config.Tabs.Count)
            {
                CloseWindow(w);
                Remember(w.Config);
                continue;
            }
            foreach (var t in gone)
            {
                w.Config.Tabs.Remove(t);
                var c = new FenceConfig { X = w.Config.X, Y = w.Config.Y, Width = w.Config.Width, Height = w.Config.Height };
                c.CopyLookFrom(w.Config);
                c.Tabs.Add(t);
                Remember(c);
            }
            w.OnTabsChanged();
        }
        SaveSoon();
    }

    void OnRootRenamed(string oldPath, string newPath)
    {
        bool any = false;
        string oldName = Path.GetFileName(oldPath), newName = Path.GetFileName(newPath);
        foreach (var w in _windows.ToList())
        {
            bool changed = false;
            foreach (var t in w.Config.Tabs.Where(t => FileOps.PathsEqual(t.Folder, oldPath)))
            {
                t.Folder = newPath;
                if (t.Title == oldName) t.Title = newName;
                changed = true;
            }
            if (!changed) continue;
            any = true;
            if (IsHiddenDir(newPath)) OnRootDeleted(newPath); // hidden now: treat like gone
            else w.OnTabsChanged();
        }
        foreach (var t in _layout.Removed.SelectMany(c => c.Tabs).Where(t => FileOps.PathsEqual(t.Folder, oldPath)))
            t.Folder = newPath;
        // combo sections follow the folder too
        foreach (var w in _windows.ToList())
        {
            var moved = w.Config.Sections.SelectMany(s => s.Tabs).Where(t => FileOps.PathsEqual(t.Folder, oldPath)).ToList();
            if (moved.Count == 0) continue;
            foreach (var t in moved)
            {
                t.Folder = newPath;
                if (t.Title == oldName) t.Title = newName;
            }
            any = true;
            w.RebuildSections();
        }

        if (!any) OnRootCreated(newPath); // a folder that had no fence yet
        SaveSoon();
    }

    /// <summary>Renames the tab's folder to match its new title, if it lives in the DeskHaven folder.</summary>
    public bool RenameTabFolder(FenceTab tab, string oldTitle)
    {
        if (!IsManaged(tab.Folder) || !Directory.Exists(tab.Folder)) return false;
        var name = string.Concat(tab.Title.Where(ch => Array.IndexOf(Path.GetInvalidFileNameChars(), ch) < 0)).Trim().TrimEnd('.');
        if (name.Length == 0 || name.StartsWith('.')) return false;
        var target = Path.Combine(Root, name);
        if (FileOps.PathsEqual(target, tab.Folder) && Path.GetFileName(tab.Folder) == name) return false;
        try
        {
            if (FileOps.PathsEqual(target, tab.Folder))
            {
                // Only the case differs: go through a temporary name.
                var tmp = tab.Folder + ".umbenennen";
                Directory.Move(tab.Folder, tmp);
                Directory.Move(tmp, target);
            }
            else
            {
                if (Directory.Exists(target)) return false;
                Directory.Move(tab.Folder, target);
            }
            tab.Folder = target;
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex); // folder in use: keep the old folder name
            return false;
        }
    }

    internal static string UniqueName(string parent, string baseName)
    {
        var name = baseName;
        for (int i = 2; Directory.Exists(Path.Combine(parent, name)); i++) name = $"{baseName} {i}";
        return name;
    }

    // ------------------------------------------------------------------ settings, locking, saving

    /// <summary>Switches the UI language; menus are built on demand, so only hints and the settings window need a redo.</summary>
    public void SetLanguage(string lang)
    {
        Settings.Language = lang;
        L.SetLanguage(lang);
        foreach (var w in _windows) w.RefreshSoon();
        SaveSoon();
        if (_settingsWindow != null)
        {
            var old = _settingsWindow;
            _settingsWindow = null;
            old.Close();
            OpenSettings();
        }
    }

    public void ApplySettings()
    {
        UpdateExtras();
        foreach (var w in _windows) w.ApplyAppearance();
        if (_dragWatcher != null) _dragWatcher.Enabled = Settings.DrawToCreate;
        SaveSoon();
    }

    /// <summary>Removes per-fence look overrides, so every fence follows the settings again.</summary>
    public void ResetOverrides()
    {
        foreach (var w in _windows)
        {
            w.Config.Style = null;
            w.Config.Color = null;
            w.Config.Opacity = null;
            w.Config.IconSize = null;
            w.Config.ShowLabels = null;
            w.Config.TitleBottom = null;
        }
        ApplySettings();
    }

    public void OpenSettings()
    {
        if (_settingsWindow != null)
        {
            _settingsWindow.Activate();
            return;
        }
        _settingsWindow = new SettingsWindow(this);
        _settingsWindow.Closed += (_, _) => _settingsWindow = null;
        _settingsWindow.Show();
        _settingsWindow.Activate();
    }

    WelcomeWindow? _welcome;

    public void OpenWelcome()
    {
        if (_welcome != null) { _welcome.Activate(); return; }
        _welcome = new WelcomeWindow(this);
        _welcome.Closed += (_, _) => _welcome = null;
        _welcome.Show();
        _welcome.Activate();
    }

    SortWizard? _sortWizard;

    public void OpenSortWizard()
    {
        if (_sortWizard != null) { _sortWizard.Activate(); return; }
        _sortWizard = new SortWizard(this);
        _sortWizard.Closed += (_, _) => _sortWizard = null;
        _sortWizard.Show();
        _sortWizard.Activate();
    }

    // ------------------------------------------------------------------ arrangement grid

    GridEditor? _gridEditor;

    /// <summary>The edit mode with the visible grid is open.</summary>
    public bool EditMode => _gridEditor != null;

    /// <summary>Moving and resizing snap to the grid: in the edit mode, or always if the user wants it.</summary>
    internal bool GridActive => EditMode || Settings.SnapToGrid;

    public void OpenGridEditor()
    {
        if (_gridEditor != null) { _gridEditor.Activate(); return; }
        _gridEditor = new GridEditor(this);
        _gridEditor.Closed += (_, _) => _gridEditor = null;
        _gridEditor.Show();
        _gridEditor.Activate();
    }

    /// <summary>
    /// While the grid is shown, every haven is owned by the grid window: Windows then always keeps the
    /// havens above it, without any reordering (which would flicker). Back to the desktop afterwards.
    /// </summary>
    internal void OwnHavens(IntPtr owner)
    {
        foreach (var w in _windows)
        {
            if (w.Hwnd == IntPtr.Zero) continue;
            if (owner == IntPtr.Zero) DesktopLayer.Attach(w.Hwnd);
            else SetWindowLongPtr(w.Hwnd, GWLP_HWNDPARENT, owner);
        }
    }

    internal Dictionary<FenceWindow, (RECT Rect, int Height)> Placements()
    {
        var result = new Dictionary<FenceWindow, (RECT, int)>();
        foreach (var w in _windows)
            if (w.Placement() is { } p) result[w] = p;
        return result;
    }

    internal void RestorePlacements(Dictionary<FenceWindow, (RECT Rect, int Height)> placements)
    {
        foreach (var (w, p) in placements)
            if (_windows.Contains(w)) w.Restore(p);
        SaveSoon();
    }

    internal void AlignAllToGrid()
    {
        foreach (var w in _windows) w.AlignToGrid();
        SaveSoon();
    }

    // ------------------------------------------------------------------ used by the sort wizard

    internal List<RECT> HavenRects() => _windows.Select(w => w.GetRect()).ToList();

    /// <summary>Creates a haven with the given tabs (folders must exist) at a rectangle in physical pixels.</summary>
    internal string CreateHaven(IReadOnlyList<FenceTab> tabs, RECT bounds)
    {
        var config = new FenceConfig
        {
            X = bounds.Left, Y = bounds.Top,
            Width = bounds.Right - bounds.Left, Height = bounds.Bottom - bounds.Top,
        };
        config.Tabs.AddRange(tabs);
        _layout.Fences.Add(config);
        Open(config);
        SaveSoon();
        return config.Id;
    }

    /// <summary>
    /// Undo of a sort run: closes and forgets a haven without parking it, but only while all its
    /// folders are ones the run created and they are empty (nothing the user added gets lost).
    /// </summary>
    internal void DiscardHavenIfEmpty(string id, IReadOnlyCollection<string> createdFolders, IReadOnlyCollection<string> restoredFolders)
    {
        var w = _windows.FirstOrDefault(x => x.Config.Id == id);
        if (w == null) return;
        bool removable = w.Config.Tabs.All(t =>
            // a folder that a put-back haven shows again: this one would just be a duplicate
            restoredFolders.Any(f => FileOps.PathsEqual(f, t.Folder)) ||
            (createdFolders.Any(f => FileOps.PathsEqual(f, t.Folder)) &&
             (!Directory.Exists(t.Folder) || !Directory.EnumerateFileSystemEntries(t.Folder).Any())));
        if (!removable) return;
        CloseWindow(w);
        SaveNow();
    }

    /// <summary>Havens whose folders all live in the DeskHaven folder (only those may be re-sorted).</summary>
    internal List<(string Id, string Title, List<string> Folders)> ManagedHavens() =>
        _windows.Where(w => w.Config.Tabs.Count > 0 && w.Config.Tabs.All(t => IsManaged(t.Folder) && Directory.Exists(t.Folder)))
            .Select(w => (w.Config.Id, string.Join(" | ", w.Config.Tabs.Select(t => t.Title)), w.Config.Tabs.Select(t => t.Folder).ToList()))
            .ToList();

    /// <summary>Closes a haven for re-sorting; its folders and files stay where they are.</summary>
    internal FenceConfig? TakeHaven(string id)
    {
        var w = _windows.FirstOrDefault(x => x.Config.Id == id);
        if (w == null) return null;
        w.CaptureBounds();
        CloseWindow(w);
        SaveSoon();
        return w.Config;
    }

    /// <summary>Puts a haven config back exactly as given (replaces an open haven with the same id).</summary>
    internal void PutBackHaven(FenceConfig config)
    {
        var existing = _windows.FirstOrDefault(x => x.Config.Id == config.Id);
        if (existing != null) CloseWindow(existing);
        _layout.Removed.RemoveAll(c => c.Id == config.Id);
        _layout.Fences.Add(config);
        Open(config);
        SaveSoon();
    }

    internal void RefreshAll() { foreach (var w in _windows) w.RefreshSoon(); }

    public bool AllLocked => _windows.Count > 0 && _windows.All(w => w.IsLocked);

    public void SetAllLocked(bool locked)
    {
        foreach (var w in _windows) w.SetLocked(locked);
    }

    public void SaveSoon()
    {
        _saveTimer.Stop();
        _saveTimer.Start();
    }

    public void SaveNow()
    {
        _saveTimer.Stop();
        foreach (var w in _windows) w.CaptureBounds();
        try { _store.Save(_layout); }
        catch (Exception ex) { Log.Error(ex); }
    }

    public void PrepareExit()
    {
        SaveNow();
        _hotKey?.Dispose();
        _wallpaperTimer?.Stop();
        _rootWatcher?.Dispose();
        _dragWatcher?.Dispose();
        foreach (var w in _windows) w.AllowClose();
    }
}
