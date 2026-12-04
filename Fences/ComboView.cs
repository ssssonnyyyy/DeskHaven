using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Extras;
using DeskHaven.Native;

namespace DeskHaven.Fences;

/// <summary>Several widgets and folders inside one window, with dividers that can be dragged.</summary>
internal sealed class ComboView : Grid, IDisposable
{
    public static readonly (string Id, string Name)[] Kinds =
    {
        ("", "Ordner…"), ("Media", "Media-Player"), ("Clock", "Uhr"), ("Countdown", "Countdown"), ("System", "System"),
        ("Mixer", "Lautstärkemixer"), ("Devices", "Audioausgabe"), ("Brightness", "Bildschirmhelligkeit"), ("Calendar", "Kalender"), ("Note", "Notiz"), ("Inbox", "Eingang"),
    };

    readonly FenceConfig _config;
    readonly FenceManager _manager;
    readonly List<(FenceConfig Config, FrameworkElement Host, FrameworkElement View)> _parts = new();
    readonly List<GridSplitter> _splitters = new();
    bool _outerResize;

    public ComboView(FenceConfig config, FenceManager manager)
    {
        _config = config;
        _manager = manager;
        Background = Brushes.Transparent;
        Margin = new Thickness(2, 0, 2, 2);
        Build();
    }

    public void Build()
    {
        Dispose();
        Children.Clear();
        RowDefinitions.Clear();
        ColumnDefinitions.Clear();
        _parts.Clear();
        _splitters.Clear();
        if (_config.Sections.Count == 0)
        {
            var hint = WidgetUi.Text(12, 0.6);
            hint.Text = L.T("Rechtsklick → Bereich hinzufügen");
            hint.TextWrapping = TextWrapping.Wrap;
            hint.TextAlignment = TextAlignment.Center;
            hint.VerticalAlignment = VerticalAlignment.Center;
            Children.Add(hint);
            return;
        }
        bool stacked = _config.SectionsStacked;
        for (int i = 0; i < _config.Sections.Count; i++)
        {
            var section = _config.Sections[i];
            if (i > 0)
            {
                Add(stacked, GridLength.Auto, 0);
                var splitter = new GridSplitter
                {
                    ResizeDirection = stacked ? GridResizeDirection.Rows : GridResizeDirection.Columns,
                    ResizeBehavior = GridResizeBehavior.PreviousAndNext,
                    HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch,
                    Background = Brushes.Transparent, Focusable = false,
                    Cursor = stacked ? Cursors.SizeNS : Cursors.SizeWE,
                };
                if (stacked) splitter.Height = 7; else splitter.Width = 7;
                int after = i;
                // on the grid the divider moves cell by cell and lands on a line between two cells
                splitter.DragStarted += (_, _) => splitter.DragIncrement = _manager.GridActive ? GridSnap.Size(_manager.Settings) : 1;
                splitter.DragCompleted += (_, _) =>
                {
                    StoreSizes();
                    if (_manager.GridActive) SnapDivider(after);
                };
                _splitters.Add(splitter);
                var line = new Border { IsHitTestVisible = false, Margin = new Thickness(stacked ? 10 : 3, stacked ? 3 : 10, stacked ? 10 : 3, stacked ? 3 : 10) };
                line.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
                Place(line, stacked, i * 2 - 1);
                Place(splitter, stacked, i * 2 - 1);
            }
            Add(stacked, new GridLength(Math.Max(0.05, section.Weight), GridUnitType.Star), 50);
            var view = Create(section);
            StyleSection(section, view);
            var host = new Border { Child = view, ClipToBounds = true, Background = Brushes.Transparent };
            Place(host, stacked, i * 2);
            _parts.Add((section, host, view));
        }
    }

    void Add(bool stacked, GridLength length, double min)
    {
        if (stacked) RowDefinitions.Add(new RowDefinition { Height = length, MinHeight = min });
        else ColumnDefinitions.Add(new ColumnDefinition { Width = length, MinWidth = min });
    }

    void Place(UIElement element, bool stacked, int index)
    {
        if (stacked) SetRow(element, index); else SetColumn(element, index);
        Children.Add(element);
    }

    void StoreSizes()
    {
        foreach (var (config, host, _) in _parts)
            config.Weight = Math.Round(Size(host) / 100.0, 3);
        _manager.SaveSoon();
    }

    double Size(FrameworkElement host) => _config.SectionsStacked ? host.ActualHeight : host.ActualWidth;

    /// <summary>Weights hold the sizes in hundreds of DIPs, so as stars they keep the layout exactly as it is.</summary>
    void ApplyWeights()
    {
        for (int k = 0; k < _parts.Count; k++)
            SetLength(k, new GridLength(Math.Max(0.05, _parts[k].Config.Weight), GridUnitType.Star));
    }

    void SetLength(int section, GridLength length)
    {
        if (_config.SectionsStacked) RowDefinitions[section * 2].Height = length;
        else ColumnDefinitions[section * 2].Width = length;
    }

    /// <summary>
    /// Pulling an outer edge changes only the section at that edge: the others and the dividers stay where they are.
    /// </summary>
    public void BeginOuterResize(bool left, bool top, bool right, bool bottom)
    {
        bool stacked = _config.SectionsStacked;
        bool start = stacked ? top : left, end = stacked ? bottom : right;
        if (_parts.Count < 2 || !(start || end)) return;
        int elastic = start ? 0 : _parts.Count - 1;
        for (int k = 0; k < _parts.Count; k++)
            SetLength(k, k == elastic ? new GridLength(1, GridUnitType.Star) : new GridLength(Size(_parts[k].Host)));
        _outerResize = true;
    }

    public void EndOuterResize()
    {
        if (!_outerResize) return;
        _outerResize = false;
        UpdateLayout();
        StoreSizes();
        ApplyWeights();
    }

    /// <summary>Puts every divider on the nearest line between grid cells ("align all").</summary>
    public void AlignToGrid()
    {
        UpdateLayout();
        StoreSizes();
        for (int i = 1; i < _parts.Count; i++) SnapDivider(i);
    }

    /// <summary>Moves the divider before section <paramref name="after"/> onto the nearest grid line.</summary>
    void SnapDivider(int after)
    {
        if (Window.GetWindow(this) is not Window window || after < 1 || after > _splitters.Count) return;
        var splitter = _splitters[after - 1];
        if (!splitter.IsLoaded) return;
        UpdateLayout();
        var hwnd = new System.Windows.Interop.WindowInteropHelper(window).Handle;
        NativeMethods.GetWindowRect(hwnd, out var r);
        var g = GridSnap.At(r, _manager.Settings);
        bool stacked = _config.SectionsStacked;
        var center = splitter.PointToScreen(new Point(splitter.ActualWidth / 2, splitter.ActualHeight / 2)); // pixels
        int at = (int)Math.Round(stacked ? center.Y : center.X);
        int line = stacked ? g.LineY(at) : g.LineX(at);
        double d = (line - at) / VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (Math.Abs(d) < 0.5) return;
        var prev = _parts[after - 1].Config;
        var next = _parts[after].Config;
        double a = Size(_parts[after - 1].Host) + d, b = Size(_parts[after].Host) - d;
        if (a < 50 || b < 50) return; // no room on that side: leave it
        prev.Weight = Math.Round(a / 100.0, 3);
        next.Weight = Math.Round(b / 100.0, 3);
        ApplyWeights();
        UpdateLayout();
        _manager.SaveSoon();
    }

    FrameworkElement Create(FenceConfig c) => c.Widget switch
    {
        "Media" => new MediaView(c),
        "Calendar" => new CalendarView(),
        "Inbox" => new InboxView(_manager.HavenFolders),
        "Clock" => new ClockView(c),
        "Countdown" => new CountdownView(c, _manager.SaveSoon),
        "Note" => new NoteView(c, _manager.SaveSoon),
        "System" => new SystemView(FenceWindow.WithDefaultBlocks(c)),
        "Mixer" or "Brightness" => new MixerView(c),
        "Devices" => new DevicesView(),
        _ => new FolderPanel(c.Tabs.Count > 0 ? c.Tabs[0].Folder : ""),
    };

    /// <summary>Bar thickness of this section only.</summary>
    static void StyleSection(FenceConfig section, FrameworkElement view)
    {
        view.Resources.Remove("ProgressHeight");
        double? height = section.BarStyle switch { "Thick" => 11.0, "Line" => 2.0, "Segments" => 9.0, _ => null };
        if (height != null) view.Resources["ProgressHeight"] = height.Value;
    }

    /// <summary>Builds one section anew; the others keep running (the player stays connected, the note keeps its cursor).</summary>
    public void Rebuild(FenceConfig section)
    {
        int i = _parts.FindIndex(p => ReferenceEquals(p.Config, section));
        if (i < 0) { Build(); return; }
        var (_, host, old) = _parts[i];
        (old as IDisposable)?.Dispose();
        var view = Create(section);
        StyleSection(section, view);
        ((Border)host).Child = view;
        _parts[i] = (section, host, view);
    }

    /// <summary>After a change of design: only what draws itself from the design is redone.</summary>
    public void Restyle()
    {
        foreach (var (_, _, view) in _parts)
            switch (view)
            {
                case MixerView m: m.Rebuild(); break;
                case SystemView s: s.Build(); break;
                case MediaView p: p.Restyle(); break;
            }
    }

    /// <summary>Choose another folder for a folder section.</summary>
    public void ChangeFolder(FenceConfig section)
    {
        var current = section.Tabs.Count > 0 ? section.Tabs[0].Folder : FenceManager.Root;
        _manager.PickSectionFolder(Window.GetWindow(this), current, folder =>
        {
            section.Tabs.Clear();
            section.Tabs.Add(new FenceTab { Title = Path.GetFileName(folder), Folder = folder });
            Rebuild(section);
            _manager.SaveSoon();
        });
    }

    /// <summary>The section an element belongs to, and its view.</summary>
    public (FenceConfig Config, FrameworkElement View)? SectionAt(DependencyObject? d)
    {
        while (d != null)
        {
            foreach (var (config, host, view) in _parts)
                if (ReferenceEquals(host, d)) return (config, view);
            d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return null;
    }

    /// <summary>The new section gets as much room as the others have on average.</summary>
    public void Add(FenceConfig section)
    {
        if (_parts.Count > 0 && _parts.All(p => Size(p.Host) > 0))
        {
            StoreSizes();
            section.Weight = Math.Round(_config.Sections.Average(s => s.Weight), 3);
        }
        _config.Sections.Add(section);
        Build();
        _manager.SaveSoon();
    }

    /// <summary>The section with these settings and its view, or null.</summary>
    public (FenceConfig Config, FrameworkElement View)? Part(FenceConfig? section)
    {
        foreach (var p in _parts)
            if (ReferenceEquals(p.Config, section)) return (p.Config, p.View);
        return null;
    }

    public void Remove(FenceConfig section)
    {
        _config.Sections.Remove(section);
        Build();
        _manager.SaveSoon();
    }

    public void Dispose()
    {
        foreach (var (_, _, view) in _parts) (view as IDisposable)?.Dispose();
    }
}

/// <summary>The icons of one folder, as a section of a combo.</summary>
internal sealed class FolderPanel : ListBox, IDisposable
{
    readonly string _folder;
    readonly ObservableCollection<FenceItem> _items = new();
    readonly DispatcherTimer _later;
    FileSystemWatcher? _watcher;

    public FolderPanel(string folder)
    {
        _folder = folder;
        ItemsSource = _items;
        Background = Brushes.Transparent;
        BorderThickness = new Thickness(0);
        SelectionMode = SelectionMode.Extended;
        AllowDrop = true;
        SetResourceReference(TemplateProperty, "FolderPanelTemplate");
        SetResourceReference(ItemContainerStyleProperty, "ItemStyle");
        SetResourceReference(ItemTemplateProperty, "ItemTemplate");
        SetResourceReference(ItemsPanelProperty, "FolderPanelItems");
        _later = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(300) };
        _later.Tick += (_, _) => { _later.Stop(); Fill(); };
        Loaded += (_, _) => Fill();
        MouseDoubleClick += (_, e) => { if (ItemAt(e.OriginalSource) is { } it) LaunchLog.Open(it.Path); };
        KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            foreach (var it in SelectedItems.Cast<FenceItem>().ToList()) LaunchLog.Open(it.Path);
        };
        try
        {
            if (!Directory.Exists(folder)) return;
            _watcher = new FileSystemWatcher(folder) { EnableRaisingEvents = true };
            FileSystemEventHandler changed = (_, _) => Dispatcher.BeginInvoke(() => { _later.Stop(); _later.Start(); });
            _watcher.Created += changed;
            _watcher.Deleted += changed;
            _watcher.Renamed += (s, e) => changed(s, e);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    public static FenceItem? ItemAt(object source)
    {
        for (var d = source as DependencyObject; d is Visual; d = VisualTreeHelper.GetParent(d))
            if (d is ListBoxItem { DataContext: FenceItem it }) return it;
        return null;
    }

    /// <summary>The paths a right click on this item acts on.</summary>
    public List<string> Selection(FenceItem clicked)
    {
        if (!SelectedItems.Contains(clicked)) { SelectedItems.Clear(); SelectedItems.Add(clicked); }
        return SelectedItems.Cast<FenceItem>().Select(i => i.Path).ToList();
    }

    void Fill()
    {
        _items.Clear();
        try
        {
            if (!Directory.Exists(_folder)) return;
            int px = (int)Math.Ceiling((TryFindResource("IconSize") as double? ?? 40) * VisualTreeHelper.GetDpi(this).DpiScaleX);
            foreach (var fsi in new DirectoryInfo(_folder).EnumerateFileSystemInfos()
                         .Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                         .OrderBy(f => f is not DirectoryInfo).ThenBy(f => f.Name, StringComparer.CurrentCultureIgnoreCase))
            {
                var item = new FenceItem(fsi.FullName, fsi is DirectoryInfo, fsi.LastWriteTimeUtc, 0);
                _items.Add(item);
                Dispatcher.BeginInvoke(DispatcherPriority.Background, () => item.Icon = ShellIcons.Get(item.Path, px));
            }
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    protected override void OnDragOver(DragEventArgs e)
    {
        e.Effects = Directory.Exists(_folder) && e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    /// <summary>Dropped files are copied, never moved: the section is a view, not a home.</summary>
    protected override void OnDrop(DragEventArgs e)
    {
        e.Handled = true;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] src || !Directory.Exists(_folder)) return;
        var files = src.Where(p => !FileOps.PathsEqual(Path.GetDirectoryName(p), _folder) && !FileOps.IsSameOrInside(_folder, p)).ToArray();
        if (files.Length == 0) return;
        var owner = Window.GetWindow(this);
        Dispatcher.BeginInvoke(() => FileOps.Copy(new System.Windows.Interop.WindowInteropHelper(owner).Handle, files, _folder));
    }

    public void Dispose()
    {
        _later.Stop();
        _watcher?.Dispose();
        _watcher = null;
    }
}
