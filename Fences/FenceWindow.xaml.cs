using DeskHaven.Extras;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using DeskHaven.Native;
using Microsoft.Win32;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Fences;

public partial class FenceWindow : Window
{
    // ---- context menu ids (shell entries use 1..0x7FFF)
    const int CmdRenameFence = 0x8001, CmdChangeFolder = 0x8002, CmdOpenFolder = 0x8003, CmdRefresh = 0x8004,
              CmdNewFence = 0x8005, CmdRemoveFence = 0x8006, CmdLock = 0x8007, CmdCollapse = 0x8008,
              CmdDetachTab = 0x8009, CmdSettings = 0x800A, CmdLabels = 0x800B, CmdCustomColor = 0x800C,
              CmdColorDefault = 0x800D, CmdStyleDefault = 0x800E, CmdOpacityDefault = 0x800F, CmdIconDefault = 0x8010,
              CmdTitleDefault = 0x8011, CmdTitleTop = 0x8012, CmdTitleBottom = 0x8013, CmdNewMedia = 0x8014, CmdNewCalendar = 0x8015, CmdCalendarSetup = 0x8016, CmdEdgeDock = 0x8017, CmdCoverView = 0x8018, CmdNewInbox = 0x8019, CmdNewClock = 0x801A, CmdNewNote = 0x801B, CmdNewSystem = 0x801C, CmdPickCover = 0x801D, CmdClearCover = 0x801E, CmdLookPanel = 0x801F, CmdSeconds = 0x8020, CmdConverter = 0x8021, CmdZoneBase = 0x8600, CmdAddTab = 0x8030, CmdRemoveTab = 0x8031, CmdAlignLeft = 0x8032, CmdAlignCenter = 0x8033, CmdAlignRight = 0x8034, CmdTitleAlways = 0x8035, CmdTitleHover = 0x8036, CmdTitleNone = 0x8037, CmdNewCountdown = 0x8038, CmdGetHwInfo = 0x803C, CmdBlockBase = 0x8750, CmdBarBase = 0x87A0, CmdNewMixer = 0x803D, CmdNewDevices = 0x803E, CmdNewCombo = 0x8041, CmdOpenInside = 0x8042, CmdNewSubHaven = 0x8043, CmdRemoveSection = 0x8044, CmdStacked = 0x8045, CmdSideBySide = 0x8046, CmdSectionFolder = 0x8047, CmdFpsSetup = 0x8048, CmdOnlineCovers = 0x8049, CmdGridEditor = 0x804A, CmdLinkToggle = 0x804B, CmdArrangeBlocks = 0x804C, CmdNewBrightness = 0x804D, CmdMixerBrightness = 0x804E, CmdPlayerBase = 0x8800, CmdChannelBase = 0x8900, CmdChannelCustom = 0x8940, CmdChannelReset = 0x8941, CmdSectionBase = 0x87C0, CmdMixerLying = 0x803F, CmdMixerUpright = 0x8040, CmdEditCountdown = 0x8039, CmdNoDate = 0x803A, Cmd12h = 0x803B, CmdClockLayout = 0x8700, CmdClockWeight = 0x8710, CmdClockFont = 0x8720, CmdClockAccent = 0x8730,
              CmdOpacityBase = 0x8100, CmdStyleBase = 0x8200, CmdColorBase = 0x8300, CmdIconBase = 0x8400,
              CmdSortBase = 0x8500;

    static readonly int[] OpacitySteps = { 0, 15, 30, 45, 60, 75, 90, 100 };
    static readonly (string Id, string Name)[] SortModes =
        { ("Name", "Name"), ("Typ", "Typ"), ("Datum", "Änderungsdatum (neueste zuerst)"), ("Größe", "Größe (größte zuerst)"), ("Gespielt", "Zuletzt gespielt") };

    static readonly Brush DropBorder = Frozen(new SolidColorBrush(Color.FromArgb(0xCC, 0x5A, 0xA0, 0xFF)));
    static readonly DropShadowEffect Shadow = MakeShadow();

    [Flags]
    enum Edge { None = 0, Left = 1, Top = 2, Right = 4, Bottom = 8 }

    const double EdgeSize = 6;          // DIPs: grab zone for resizing
    const double MinW = 120, MinH = 70; // DIPs, expanded
    const double DockDistance = 24;     // DIPs: how close to the screen edge counts as "docked"
    const double SnapDistance = 10;     // DIPs: magnetic snapping to other fences

    readonly FenceManager _manager;
    readonly ObservableCollection<FenceItem> _items = new();
    readonly Dictionary<string, (DateTime Stamp, int Px, ImageSource? Icon)> _iconCache = new(StringComparer.OrdinalIgnoreCase);
    readonly DispatcherTimer _refreshTimer;
    readonly DispatcherTimer _collapseTimer;
    FenceLook _look = FenceLook.Build(FenceLook.Abgerundet, Colors.Black, 72);
    Brush _normalBorder = Brushes.Transparent;
    FileSystemWatcher? _watcher;
    IntPtr _hwnd;
    bool _allowClose;

    // resizing via the edges
    Edge _resizeEdge;
    POINT _resizeCursor;
    RECT _resizeRect;

    // title bar: click (switch tab), double click (roll up), drag (move / attach / stack)
    bool _titlePressed;
    bool _moving;
    POINT _moveCursor;
    RECT _moveRect;
    int _pressedTab = -1;
    List<(FenceWindow W, RECT R)> _group = new();
    FenceWindow? _mergeTarget;

    // roll-up
    bool _shownCollapsed;
    UIElement? _dragHandle;
    bool _menuOpen;
    bool _draggingOut;

    // dragging items out
    Point? _dragStart;
    FenceItem? _pressedItem;
    bool _deferSelect;

    public FenceConfig Config { get; }
    public IntPtr Hwnd => _hwnd;
    public bool IsLocked => Config.Locked;

    FenceTab Tab => Config.Tabs[Math.Clamp(Config.ActiveTab, 0, Config.Tabs.Count - 1)];
    /// <summary>The sub-havens opened on top of the tab's folder.</summary>
    List<string> _inside => Config.Inside;
    string Folder => _inside.Count > 0 ? _inside[^1] : Tab.Folder;
    GlobalSettings S => _manager.Settings;
    string EffStyle => Config.Style ?? S.Style;
    Color EffColor => FenceLook.ParseColor(Config.Color ?? _manager.WallpaperHex ?? S.Color, Color.FromRgb(0x16, 0x16, 0x16));
    int EffOpacity => Config.Opacity ?? S.Opacity;
    int EffIconSize => Config.IconSize ?? S.IconSize;
    bool EffLabels => Config.ShowLabels ?? S.ShowLabels;
    bool EffTitleBottom => Config.TitleBottom ?? S.TitleBottom;
    bool _titleBottomShown;
    double Scale => _hwnd == IntPtr.Zero ? 1.0 : GetDpiForWindow(_hwnd) / 96.0;
    string DisplayTitle => string.Join(" | ", Config.Tabs.Select(t => t.Title));

    public FenceWindow(FenceManager manager, FenceConfig config)
    {
        InitializeComponent();
        _manager = manager;
        Config = config;
        Items.ItemsSource = _items;
        Root.MouseLeftButtonDown += Root_MouseLeftButtonDown;
        Root.MouseMove += TitleArea_MouseMove;
        Root.MouseLeftButtonUp += TitleArea_MouseLeftButtonUp;
        Root.LostMouseCapture += (s, e) => { if (_titlePressed && e.OriginalSource == _dragHandle) EndTitlePress(); };

        _refreshTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(250) };
        _refreshTimer.Tick += (_, _) => { _refreshTimer.Stop(); Refresh(); };
        _collapseTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _collapseTimer.Tick += (_, _) => CollapseIfMouseGone();

        ApplyAppearance();

        IDisposable? widget = config.Widget switch
        {
            "Media" => new MediaView(config),
            "Mixer" or "Brightness" => new MixerView(config),
            "Devices" => new DevicesView(),
            "Combo" => new ComboView(config, manager),
            "Calendar" => new CalendarView(),
            "Inbox" => new InboxView(manager.HavenFolders),
            "Clock" => new ClockView(config),
            "Countdown" => new CountdownView(config, manager.SaveSoon),
            "Note" => new NoteView(config, manager.SaveSoon),
            "System" => new SystemView(WithDefaultBlocks(config)),
            _ => null,
        };
        WidgetHost.Content = widget;
        if (config.IsWidget)
        {
            WidgetHost.Visibility = Visibility.Visible;
            Items.Visibility = EmptyHint.Visibility = Visibility.Collapsed;
        }
        Closed += (_, _) => widget?.Dispose();

        SourceInitialized += OnSourceInitialized;
        Loaded += (_, _) => { SetupWatcher(); Refresh(); };
        Closing += (_, e) => { if (!_allowClose) e.Cancel = true; }; // no accidental Alt+F4
        Closed += (_, _) => { _watcher?.Dispose(); _watcher = null; };
    }

    public void AllowClose() => _allowClose = true;

    /// <summary>A new system widget, and one from an older version, starts with the three classic values.</summary>
    internal static FenceConfig WithDefaultBlocks(FenceConfig config)
    {
        if (config.SystemBlocks.Count == 0)
            config.SystemBlocks.AddRange(new[] { "cpu", "ram", "drive:" + Path.GetPathRoot(Environment.SystemDirectory)!.TrimEnd('\\') });
        return config;
    }

    internal RECT GetRect()
    {
        GetWindowRect(_hwnd, out var r);
        return r;
    }

    public void CaptureBounds()
    {
        if (_hwnd == IntPtr.Zero || _parked || !GetWindowRect(_hwnd, out var r)) return;
        // A minimized window reports the 160x28 icon slot: never store that as the layout.
        if (WindowState == WindowState.Minimized || IsIconic(_hwnd)) return;
        Config.X = r.Left;
        Config.Width = r.Right - r.Left;
        if (_shownCollapsed)
        {
            Config.Y = AnchorBottom ? r.Bottom - Config.Height : r.Top; // Config keeps the expanded size
        }
        else
        {
            Config.Y = r.Top;
            Config.Height = r.Bottom - r.Top;
        }
    }

    public void SetLocked(bool locked)
    {
        Config.Locked = locked;
        _manager.SaveSoon();
    }

    // ------------------------------------------------------------------ look

    /// <summary>Applies design, color, opacity, icon size and labels (per fence, falling back to the settings).</summary>
    public void ApplyAppearance()
    {
        var look = FenceLook.Build(EffStyle, EffColor, EffOpacity);
        bool bottom = EffTitleBottom;
        if (bottom) look.FlipTitle();
        _titleBottomShown = bottom;
        _look = look;

        Resources["ItemsAlign"] = Config.Align switch
        {
            "Center" => HorizontalAlignment.Center,
            "Right" => HorizontalAlignment.Right,
            _ => HorizontalAlignment.Left,
        };
        PlaceTitle();

        Resources["ScrollThumbBrush"] = look.ScrollThumb;
        Resources["ScrollThumbHoverBrush"] = look.ScrollThumbHover;
        Resources["ScrollTrackBrush"] = look.ScrollTrack;
        Resources["ScrollThin"] = look.ScrollThin;
        Resources["ScrollWide"] = look.ScrollWide;
        Resources["ScrollCorner"] = look.ScrollCorner;
        Resources["BarCorner"] = look.BarCorner;
        Resources["TextButtonCorner"] = look.TextButtonCorner;
        Resources["ButtonBackground"] = look.ButtonBackground;
        Resources["PlayBackground"] = look.PlayBackground;
        Resources["PlayForeground"] = look.PlayForeground;
        Resources["ControlBorder"] = look.ControlBorder;
        Resources["ControlBorderThickness"] = look.ControlBorderThickness;
        Resources["ControlCorner"] = look.ControlCorner;
        Resources["CoverCorner"] = look.CoverCorner;
        Resources["ProgressFill"] = look.ProgressFill;
        Resources["ProgressHeight"] = Config.BarStyle switch { "Thick" => 11.0, "Line" => 2.0, "Segments" => 9.0, _ => look.ProgressHeight };
        Resources["FaderCorner"] = new CornerRadius(look.BarCorner.TopLeft == 0 ? 0 : 6);
        Resources["PopupBrush"] = Backing(look.Background, EffColor, 0xFF);
        ApplyScrollStyle(look);
        Resources["StudioLook"] = EffStyle == FenceLook.Studio;
        WidgetHost.Effect = look.TextShadow ? Shadow : null;

        Root.CornerRadius = look.Outer;
        Root.Background = look.Background;
        Root.BorderThickness = look.BorderThickness;
        _normalBorder = look.Border;
        Root.BorderBrush = _normalBorder;
        Sheen.Visibility = look.Sheen ? Visibility.Visible : Visibility.Collapsed;
        Sheen.CornerRadius = look.Outer;
        Sheen.Background = look.SheenBrush;
        LinkIcon.Stroke = look.TitleForeground;

        TitleBar.Margin = look.TitleMargin;
        TitleBar.Background = look.TitleBackground;
        TitleBar.BorderBrush = look.TitleBorder;
        TitleBar.BorderThickness = look.TitleBorderThickness;
        TitleBar.CornerRadius = _shownCollapsed ? look.TitleCornersCollapsed : look.TitleCorners;
        TitleText.Foreground = look.TitleForeground;
        TitleText.FontSize = look.TitleFontSize;
        TitleText.FontWeight = look.TitleWeight;
        TitleText.HorizontalAlignment = look.TitleAlign;
        TabStrip.HorizontalAlignment = look.TitleAlign;
        TitleText.Effect = look.TitleShadow ? Shadow : null;
        TabStrip.Effect = look.TitleShadow ? Shadow : null;

        bool labels = EffLabels;
        Items.Effect = look.TextShadow && labels ? Shadow : null;
        Resources["TextBrush"] = look.Text;
        Resources["HoverBrush"] = look.Hover;
        Resources["SelectedBrush"] = look.Selected;
        Resources["ItemCorner"] = look.ItemCorner;
        double icon = EffIconSize;
        Resources["IconSize"] = icon;
        Resources["CoverWidth"] = icon * 2;
        Resources["CoverHeight"] = icon * 3;
        Items.ItemTemplate = (DataTemplate)FindResource(Config.CoverView ? "CoverTemplate" : "ItemTemplate");
        Resources["ItemWidth"] = Config.CoverView ? icon * 2 + 12 : labels ? Math.Max(76, icon + 36) : icon + 14;
        Resources["LabelVisibility"] = labels ? Visibility.Visible : Visibility.Collapsed;

        UpdateTitle();
        if (!EdgeDocking && _hwnd != IntPtr.Zero) Undock(); // switched off while docked
        if (_shownCollapsed && _hwnd != IntPtr.Zero) ResizeCollapsed();
        if (IsLoaded) Refresh(); // icon size may have changed
    }

    public static readonly (string Id, string Name)[] ScrollStyles =
        { ("", "Wie das Design"), ("Fine", "Fein"), ("Thick", "Breit"), ("Square", "Eckig"), ("Round", "Rund"), ("None", "Unsichtbar") };

    void ApplyScrollStyle(FenceLook look)
    {
        double thin = look.ScrollThin, wide = look.ScrollWide, corner = look.ScrollCorner.TopLeft;
        switch (Config.ScrollStyle)
        {
            case "Fine": (thin, wide, corner) = (2, 4, 1); break;
            case "Thick": (thin, wide) = (9, 12); break;
            case "Square": (thin, wide, corner) = (6, 10, 0); break;
            case "Round": (thin, wide, corner) = (7, 9, 3.5); break;
            case "None": (thin, wide) = (0, 0); break;
        }
        Resources["ScrollThin"] = thin;
        Resources["ScrollWide"] = wide;
        Resources["ScrollCorner"] = new CornerRadius(corner);
        Resources["ScrollBarWidth"] = Config.ScrollStyle == "None" ? 0.0 : 12.0;
        if (Config.ScrollColor is not { } hex) return;
        var color = FenceLook.ParseColor(hex, Colors.Gray);
        SolidColorBrush Shade(byte alpha) => new(Color.FromArgb(alpha, color.R, color.G, color.B));
        Resources["ScrollThumbBrush"] = Shade(0xC0);
        Resources["ScrollThumbHoverBrush"] = Shade(0xFF);
        Resources["ScrollTrackBrush"] = Shade(0x30);
    }

    /// <summary>
    /// Always shown: the title has its own row. "Hover": it floats over the content while the mouse is inside.
    /// "Hidden": never. A rolled-up haven consists of its title, so it always shows then.
    /// </summary>
    void PlaceTitle()
    {
        bool bottom = _titleBottomShown;
        bool own = Config.TitleMode == "" || CollapseMode || TitleEdit.Visibility == Visibility.Visible;
        double height = _look.TitleRowHeight;
        TitleRow.Height = new GridLength(own && !bottom ? height : 0);
        TitleRowBottom.Height = new GridLength(own && bottom ? height : 0);
        Grid.SetRow(TitleArea, own ? (bottom ? 2 : 0) : 1);
        Panel.SetZIndex(TitleArea, own ? 0 : 5);
        TitleArea.Height = own ? double.NaN : height;
        TitleArea.VerticalAlignment = own ? VerticalAlignment.Stretch : bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top;
        // floating over icons it needs its own backing
        TitleArea.Background = Brushes.Transparent;
        _titleBacking ??= NewTitleBacking();
        _titleBacking.Visibility = own ? Visibility.Collapsed : Visibility.Visible;
        if (!own)
        {
            double r = Math.Max(0, _look.Outer.TopLeft - _look.BorderThickness.Top);
            _titleBacking.CornerRadius = bottom ? new CornerRadius(0, 0, r, r) : new CornerRadius(r, r, 0, 0);
            _titleBacking.Background = Backing(_look.Background, EffColor);
        }
        TitleArea.Visibility = own || (Config.TitleMode == "Hover" && IsMouseOver) ? Visibility.Visible : Visibility.Collapsed;
    }

    Border? _titleBacking;

    Border NewTitleBacking()
    {
        var b = new Border { IsHitTestVisible = false };
        TitleArea.Children.Insert(0, b);
        return b;
    }

    /// <summary>The haven's own background, nearly opaque so icons below the floating title do not show through.</summary>
    static Brush Backing(Brush surface, Color fallback, byte alpha = 0xE0)
    {
        Color Up(Color c) => Color.FromArgb(Math.Max(c.A, alpha), c.R, c.G, c.B);
        switch (surface)
        {
            case SolidColorBrush s when s.Color.A > 0:
                return new SolidColorBrush(Up(s.Color));
            case GradientBrush g:
                var copy = g.Clone();
                foreach (var stop in copy.GradientStops) stop.Color = Up(stop.Color);
                return copy;
            default:
                return new SolidColorBrush(Up(fallback));
        }
    }

    /// <summary>Without a fixed title the haven is moved by dragging any free area.</summary>
    void Root_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Config.TitleMode == "" || _resizeEdge != Edge.None) return;
        for (var d = e.OriginalSource as DependencyObject; d != null && d != Root;
             d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is ListBoxItem or System.Windows.Controls.Primitives.ButtonBase or TextBox or ComboBox or Slider
                or System.Windows.Controls.Primitives.ScrollBar or FrameworkElement { Cursor: not null }) return;
        TitleArea_MouseLeftButtonDown(sender, e);
    }

    void UpdateTitle()
    {
        bool editing = TitleEdit.Visibility == Visibility.Visible;
        string Fmt(string s) => _look.Uppercase ? s.ToUpper(CultureInfo.CurrentCulture) : s;

        if (Config.Tabs.Count <= 1)
        {
            TabStrip.Visibility = Visibility.Collapsed;
            TitleText.Visibility = editing ? Visibility.Hidden : Visibility.Visible;
            TitleText.Text = Config.Tabs.Count == 1 ? Fmt(Tab.Title) : "";
            return;
        }

        TitleText.Visibility = Visibility.Collapsed;
        TabStrip.Visibility = editing ? Visibility.Hidden : Visibility.Visible;
        TabStrip.Children.Clear();
        for (int i = 0; i < Config.Tabs.Count; i++)
        {
            bool active = i == Config.ActiveTab;
            var text = new TextBlock
            {
                Text = Fmt(Config.Tabs[i].Title),
                Foreground = _look.TitleForeground,
                FontSize = _look.TitleFontSize,
                FontWeight = active ? _look.TitleWeight : FontWeights.Normal,
                Opacity = active ? 1 : 0.65,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 140,
            };
            TabStrip.Children.Add(new Border
            {
                Child = text,
                Tag = i,
                Padding = new Thickness(8, 1, 8, 2),
                Margin = new Thickness(1, 0, 1, 0),
                CornerRadius = new CornerRadius(Math.Min(10, _look.ItemCorner.TopLeft + 3)),
                Background = active ? _look.ActiveTab : Brushes.Transparent,
                ToolTip = Config.Tabs[i].Folder,
            });
        }
    }

    // ------------------------------------------------------------------ window / desktop layer

    void OnSourceInitialized(object? sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd)!.AddHook(WndProc);
        DesktopLayer.Attach(_hwnd);

        var rc = new RECT { Left = Config.X, Top = Config.Y, Right = Config.X + Config.Width, Bottom = Config.Y + Config.Height };
        if (Config.Width > 0 && Config.Height > 0 && DesktopLayer.IsOnAnyMonitor(rc))
            SetWindowPos(_hwnd, IntPtr.Zero, Config.X, Config.Y, Config.Width, Config.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        else
        {
            var (width, height) = Config.Widget switch
            {
                "Media" => (360, 170),
                "Clock" => (260, 150),
                "System" => (280, 190),
                "Mixer" => (320, 260),
                "Brightness" => (300, 180),
                "Devices" => (280, 180),
                "Combo" => (640, 280),
                "Note" => (300, 220),
                "Countdown" => (300, 170),
                "Inbox" => (360, 380),
                "" => (340, 240),
                _ => (340, 360),
            };
            // A haven whose screen is missing right now (switched off, not woken up yet) keeps its saved place
            // and goes back there as soon as the screen is there again. Only a new haven gets a place here.
            _parked = Config.Width > 0 && Config.Height > 0;
            DesktopLayer.PlaceNearCursor(_hwnd, width, height);
            _manager.MoveToFreeSpot(this);
            if (!_parked) _manager.SaveSoon();
        }
        if (CollapseMode) SetShownCollapsed(true);
    }

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (ShellContextMenu.HandleMenuMessage(msg, wParam, lParam, out var menuResult))
        {
            handled = true;
            return menuResult;
        }
        const int WM_DISPLAYCHANGE = 0x007E, WM_SYSCOMMAND = 0x0112, SC_MINIMIZE = 0xF020, WM_SIZE = 0x0005, SIZE_MINIMIZED = 1;
        if (msg == WM_WINDOWPOSCHANGING) DesktopLayer.EnforceBottom(lParam);
        else if (msg == WM_DISPLAYCHANGE) DisplayChanged();
        else if (msg == DesktopLayer.TaskbarCreatedMessage) DesktopLayer.Attach(hwnd); // Explorer restarted
        // Desktop widgets never minimize (Win+M, "minimize all", shell tricks).
        else if (msg == WM_SYSCOMMAND && ((int)wParam & 0xFFF0) == SC_MINIMIZE) handled = true;
        else if (msg == WM_SIZE && (int)wParam == SIZE_MINIMIZED)
            Dispatcher.BeginInvoke(() => { WindowState = WindowState.Normal; DesktopLayer.Attach(hwnd); });
        return IntPtr.Zero;
    }

    // ------------------------------------------------------------------ screens coming and going

    /// <summary>
    /// True while the haven is shown somewhere else than its saved place because that screen is missing.
    /// Then the saved place is never overwritten, unless the user moves or resizes it.
    /// </summary>
    bool _parked;
    DispatcherTimer? _displayTimer;

    RECT SavedRect => new() { Left = Config.X, Top = Config.Y, Right = Config.X + Config.Width, Bottom = Config.Y + Config.Height };

    internal void Unpark() => _parked = false;

    internal void SaveLayoutSoon() => _manager.SaveSoon();

    void DisplayChanged()
    {
        // right away: Windows may already have pushed the haven over to another screen
        if (Config.Width > 0 && Config.Height > 0 && !DesktopLayer.IsOnAnyMonitor(SavedRect)) _parked = true;
        // the screens settle for a moment after waking up or plugging in
        _displayTimer ??= new DispatcherTimer(TimeSpan.FromSeconds(2), DispatcherPriority.Background, (_, _) =>
        {
            _displayTimer!.Stop();
            ReturnToSavedPlace();
        }, Dispatcher);
        _displayTimer.Stop();
        _displayTimer.Start();
    }

    void ReturnToSavedPlace()
    {
        if (Config.Width <= 0 || Config.Height <= 0) return;
        if (!DesktopLayer.IsOnAnyMonitor(SavedRect)) { _parked = true; return; }
        if (!_parked) return;
        _parked = false;
        _shownCollapsed = false;
        SetWindowPos(_hwnd, IntPtr.Zero, Config.X, Config.Y, Config.Width, Config.Height, SWP_NOZORDER | SWP_NOACTIVATE);
        if (CollapseMode) SetShownCollapsed(true);
    }

    // ------------------------------------------------------------------ roll-up (manual or docked to a screen edge)

    bool EdgeDocking => S.DockAtScreenEdge && !Config.NoEdgeDock;
    bool CollapseMode => Config.Collapsed || (EdgeDocking && !string.IsNullOrEmpty(Config.Dock));
    // Docked at the bottom, or the title is at the bottom: rolls up/down towards the bottom edge.
    bool AnchorBottom => Config.Dock == "Bottom" || (Config.Dock != "Top" && _titleBottomShown);
    internal bool IsShownCollapsed => _shownCollapsed;
    int CollapsedHeightPx => (int)Math.Round(_look.CollapsedHeight * Scale);

    void SetShownCollapsed(bool collapse)
    {
        if (_hwnd == IntPtr.Zero || collapse == _shownCollapsed) return;
        GetWindowRect(_hwnd, out var r);
        int h;
        if (collapse)
        {
            Config.Height = r.Bottom - r.Top; // remember the expanded height
            h = CollapsedHeightPx;
        }
        else
        {
            h = Config.Height > (int)(MinH * Scale) ? Config.Height : (int)(240 * Scale);
        }
        int y = AnchorBottom ? r.Bottom - h : r.Top; // docked at the bottom: grow upwards
        _shownCollapsed = collapse;
        PlaceTitle();
        TitleBar.CornerRadius = collapse ? _look.TitleCornersCollapsed : _look.TitleCorners;
        SetWindowPos(_hwnd, IntPtr.Zero, r.Left, y, r.Right - r.Left, h, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    void ResizeCollapsed()
    {
        GetWindowRect(_hwnd, out var r);
        int h = CollapsedHeightPx;
        SetWindowPos(_hwnd, IntPtr.Zero, r.Left, AnchorBottom ? r.Bottom - h : r.Top, r.Right - r.Left, h,
            SWP_NOZORDER | SWP_NOACTIVATE);
    }

    void ToggleCollapsed()
    {
        Config.Collapsed = !Config.Collapsed;
        _collapseTimer.Stop();
        SetShownCollapsed(CollapseMode);
        _manager.SaveSoon();
    }

    /// <summary>Called when this fence was moved as part of a group: it is no longer at a screen edge.</summary>
    public void Undock()
    {
        if (string.IsNullOrEmpty(Config.Dock)) return;
        Config.Dock = "";
        if (!Config.Collapsed) SetShownCollapsed(false);
    }

    void ScheduleCollapse()
    {
        if (!CollapseMode) return;
        _collapseTimer.Stop();
        _collapseTimer.Start();
    }

    void CollapseIfMouseGone()
    {
        _collapseTimer.Stop();
        if (!CollapseMode || _shownCollapsed) return;
        if (_menuOpen || _draggingOut || _titlePressed || _resizeEdge != Edge.None ||
            _items.Any(i => i.IsEditing) || TitleEdit.Visibility == Visibility.Visible)
        {
            _collapseTimer.Start(); // busy: check again later
            return;
        }
        GetCursorPos(out var p);
        GetWindowRect(_hwnd, out var r);
        if (p.X >= r.Left && p.X < r.Right && p.Y >= r.Top && p.Y < r.Bottom) return; // still inside
        SetShownCollapsed(true);
    }

    void Window_MouseEnter(object sender, MouseEventArgs e)
    {
        _collapseTimer.Stop();
        if (CollapseMode && _shownCollapsed) SetShownCollapsed(false);
        if (Config.TitleMode != "") PlaceTitle();
        UpdateLinkButton();
    }

    // two chain links; the broken one has a gap with a slash
    const string LinkedIcon = "M6,10 L10,6 M7,4 L9,2 A3,3 0 0 1 14,7 L12,9 M9,12 L7,14 A3,3 0 0 1 2,9 L4,7";
    const string UnlinkedIcon = "M7,4 L9,2 A3,3 0 0 1 14,7 L12,9 M9,12 L7,14 A3,3 0 0 1 2,9 L4,7 M3,3 L13,13";

    void UpdateLinkButton()
    {
        bool show = S.SnapToFences && !Config.Locked && (Config.Detached || _manager.HasNeighbour(this));
        // Without a visible title the chain sits on the edge where the neighbour is.
        bool inTitle = TitleArea.Visibility == Visibility.Visible;
        LinkButton.Visibility = show && inTitle ? Visibility.Visible : Visibility.Collapsed;
        PlaceEdgeLink(show && !inTitle && IsMouseOver ? _manager.NeighbourSide(this) : null);
        if (!show) return;
        LinkIcon.Data = Geometry.Parse(Config.Detached ? UnlinkedIcon : LinkedIcon);
        LinkButton.ToolTip = Config.Detached ? L.T("Wieder verbinden") : L.T("Verbindung lösen");
    }

    Button? _edgeLink;

    void PlaceEdgeLink(string? side)
    {
        if (side == null)
        {
            if (_edgeLink != null) _edgeLink.Visibility = Visibility.Collapsed;
            return;
        }
        if (_edgeLink == null)
        {
            _edgeLink = new Button
            {
                // a dark round backing of its own: it sits on top of the content, in every design
                Width = 24, Height = 24, Style = (Style)FindResource("HavenButton"), Tag = new CornerRadius(12),
                Background = new SolidColorBrush(Color.FromArgb(0xC8, 0x1A, 0x1A, 0x1A)),
                Content = new System.Windows.Shapes.Path
                {
                    Width = 13, Height = 13, Stretch = Stretch.Uniform, StrokeThickness = 1.5,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                },
            };
            _edgeLink.Click += LinkButton_Click;
            Grid.SetRowSpan(_edgeLink, 3);
            Panel.SetZIndex(_edgeLink, 20);
            ((Grid)Root.Child).Children.Add(_edgeLink);
        }
        var icon = (System.Windows.Shapes.Path)_edgeLink.Content;
        icon.Data = Geometry.Parse(Config.Detached ? UnlinkedIcon : LinkedIcon);
        icon.Stroke = Brushes.White;
        _edgeLink.ToolTip = Config.Detached ? L.T("Wieder verbinden") : L.T("Verbindung lösen");
        _edgeLink.HorizontalAlignment = side == "Left" ? HorizontalAlignment.Left : side == "Right" ? HorizontalAlignment.Right : HorizontalAlignment.Center;
        _edgeLink.VerticalAlignment = side == "Top" ? VerticalAlignment.Top : side == "Bottom" ? VerticalAlignment.Bottom : VerticalAlignment.Center;
        _edgeLink.Margin = new Thickness(EdgeSize + 1); // clear of the resize zone
        _edgeLink.Visibility = Visibility.Visible;
    }

    void LinkButton_Click(object sender, RoutedEventArgs e)
    {
        Config.Detached = !Config.Detached;
        UpdateLinkButton();
        e.Handled = true;
        _manager.SaveSoon();
    }

    /// <summary>After moving: snap to an outer screen edge and dock there, or undock.</summary>
    void UpdateDock()
    {
        GetWindowRect(_hwnd, out var r);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        var center = new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
        DesktopLayer.MonitorRects(center, out var mon, out var wa);
        int th = (int)(DockDistance * Scale);
        int cy = Math.Clamp(center.Y, mon.Top, mon.Bottom - 1), cx = Math.Clamp(center.X, mon.Left, mon.Right - 1);

        // Distance to each edge (negative = dragged past it); only edges with no other monitor behind them count.
        var candidates = new List<(string Edge, int Dist)>();
        if (DesktopLayer.IsOutsideDesktop(mon.Left - 2, cy)) candidates.Add(("Left", r.Left - wa.Left));
        if (DesktopLayer.IsOutsideDesktop(mon.Right + 1, cy)) candidates.Add(("Right", wa.Right - r.Right));
        if (DesktopLayer.IsOutsideDesktop(cx, mon.Top - 2)) candidates.Add(("Top", r.Top - wa.Top));
        if (DesktopLayer.IsOutsideDesktop(cx, mon.Bottom + 1)) candidates.Add(("Bottom", wa.Bottom - r.Bottom));

        var best = candidates.Where(c => c.Dist <= th).OrderBy(c => c.Dist).FirstOrDefault();
        string dock = best.Edge ?? "";
        if (dock == "" && string.IsNullOrEmpty(Config.Dock)) return;

        int x = Math.Clamp(r.Left, wa.Left, Math.Max(wa.Left, wa.Right - w));
        int y = Math.Clamp(r.Top, wa.Top, Math.Max(wa.Top, wa.Bottom - h));
        switch (dock)
        {
            case "Left": x = wa.Left; break;
            case "Right": x = wa.Right - w; break;
            case "Top": y = wa.Top; break;
            case "Bottom": y = wa.Bottom - h; break;
        }
        Config.Dock = dock;
        if (dock != "")
        {
            SetWindowPos(_hwnd, IntPtr.Zero, x, y, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            SetShownCollapsed(true);
        }
        else if (!Config.Collapsed)
        {
            SetShownCollapsed(false);
        }
    }

    // ------------------------------------------------------------------ resizing via the edges

    Edge EdgeAt(Point p)
    {
        var e = Edge.None;
        if (_shownCollapsed) return e;
        if (p.X < EdgeSize) e |= Edge.Left;
        else if (p.X >= ActualWidth - EdgeSize) e |= Edge.Right;
        if (p.Y < EdgeSize) e |= Edge.Top;
        else if (p.Y >= ActualHeight - EdgeSize) e |= Edge.Bottom;
        return e;
    }

    static Cursor? CursorFor(Edge e) => e switch
    {
        Edge.Left or Edge.Right => Cursors.SizeWE,
        Edge.Top or Edge.Bottom => Cursors.SizeNS,
        Edge.Left | Edge.Top or Edge.Right | Edge.Bottom => Cursors.SizeNWSE,
        Edge.Right | Edge.Top or Edge.Left | Edge.Bottom => Cursors.SizeNESW,
        _ => null,
    };

    void Window_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_resizeEdge != Edge.None)
        {
            if (e.LeftButton != MouseButtonState.Pressed) { EndResize(); return; }
            ResizeTo();
            e.Handled = true;
            return;
        }
        if (_titlePressed) return;
        Cursor = Config.Locked ? null : CursorFor(EdgeAt(e.GetPosition(this)));
    }

    void ResizeTo()
    {
        GetCursorPos(out var p);
        int dx = p.X - _resizeCursor.X, dy = p.Y - _resizeCursor.Y;
        double s = Scale;
        int minW = (int)(MinW * s), minH = (int)(MinH * s), th = (int)(SnapDistance * s);
        var r = _resizeRect;
        int left = r.Left, top = r.Top, right = r.Right, bottom = r.Bottom;

        if (_manager.GridActive)
        {
            // On the grid the dragged edge jumps from cell to cell, depending on how far it is pulled.
            var g = GridSnap.At(r, S);
            if (_resizeEdge.HasFlag(Edge.Left)) left = g.LeftKeeping(r.Left + dx, right, minW);
            if (_resizeEdge.HasFlag(Edge.Right)) right = g.RightKeeping(r.Right + dx, left, minW);
            if (_resizeEdge.HasFlag(Edge.Top)) top = g.TopKeeping(r.Top + dy, bottom, minH);
            if (_resizeEdge.HasFlag(Edge.Bottom)) bottom = g.BottomKeeping(r.Bottom + dy, top, minH);
            (left, top, right, bottom) = InsideDesktop(r, left, top, right, bottom, Math.Max(1, (int)Math.Round(g.Cell)), minW, minH);
            if (GetRect() is var now && now.Left == left && now.Top == top && now.Right == right && now.Bottom == bottom) return;
            SetWindowPos(_hwnd, IntPtr.Zero, left, top, right - left, bottom - top, SWP_NOZORDER | SWP_NOACTIVATE);
            return;
        }

        var (xs, ys) = S.SnapToFences ? _manager.EdgeLines(this) : (new List<int>(), new List<int>());
        if (_resizeEdge.HasFlag(Edge.Left)) left = Math.Min(SnapTo(r.Left + dx, xs, th), r.Right - minW);
        if (_resizeEdge.HasFlag(Edge.Right)) right = Math.Max(SnapTo(r.Right + dx, xs, th), r.Left + minW);
        if (_resizeEdge.HasFlag(Edge.Top)) top = Math.Min(SnapTo(r.Top + dy, ys, th), r.Bottom - minH);
        if (_resizeEdge.HasFlag(Edge.Bottom)) bottom = Math.Max(SnapTo(r.Bottom + dy, ys, th), r.Top + minH);
        if (S.SnapToFences)
        {
            // The outer screen edges pull like the edges of other havens.
            DesktopLayer.MonitorRects(new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 }, out _, out var wa);
            if (_resizeEdge.HasFlag(Edge.Left) && Math.Abs(left - wa.Left) <= th) left = wa.Left;
            if (_resizeEdge.HasFlag(Edge.Right) && Math.Abs(right - wa.Right) <= th) right = wa.Right;
            if (_resizeEdge.HasFlag(Edge.Top) && Math.Abs(top - wa.Top) <= th) top = wa.Top;
            if (_resizeEdge.HasFlag(Edge.Bottom) && Math.Abs(bottom - wa.Bottom) <= th) bottom = wa.Bottom;
        }
        (left, top, right, bottom) = InsideDesktop(r, left, top, right, bottom, 1, minW, minH);
        SetWindowPos(_hwnd, IntPtr.Zero, left, top, right - left, bottom - top, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    /// <summary>A dragged edge stops at an outer screen edge (on the grid: at the last whole cell inside).</summary>
    (int, int, int, int) InsideDesktop(RECT r, int left, int top, int right, int bottom, int step, int minW, int minH)
    {
        var center = new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
        DesktopLayer.MonitorRects(center, out var mon, out var wa);
        int cy = Math.Clamp(center.Y, mon.Top, mon.Bottom - 1), cx = Math.Clamp(center.X, mon.Left, mon.Right - 1);
        if (left < wa.Left && left < r.Left && DesktopLayer.IsOutsideDesktop(mon.Left - 2, cy))
            left = Math.Min(r.Left, left + (wa.Left - left + step - 1) / step * step);
        if (right > wa.Right && right > r.Right && DesktopLayer.IsOutsideDesktop(mon.Right + 1, cy))
            right = Math.Max(r.Right, right - (right - wa.Right + step - 1) / step * step);
        if (top < wa.Top && top < r.Top && DesktopLayer.IsOutsideDesktop(cx, mon.Top - 2))
            top = Math.Min(r.Top, top + (wa.Top - top + step - 1) / step * step);
        if (bottom > wa.Bottom && bottom > r.Bottom && DesktopLayer.IsOutsideDesktop(cx, mon.Bottom + 1))
            bottom = Math.Max(r.Bottom, bottom - (bottom - wa.Bottom + step - 1) / step * step);
        return (left, top, right, bottom);
    }

    static int SnapTo(int value, List<int> lines, int th)
    {
        int best = value, bestDist = th + 1;
        foreach (var l in lines)
        {
            int d = Math.Abs(l - value);
            if (d < bestDist) { best = l; bestDist = d; }
        }
        return best;
    }

    void Window_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (Config.Locked) return;
        var edge = EdgeAt(e.GetPosition(this));
        if (edge == Edge.None) return;
        GetCursorPos(out _resizeCursor);
        GetWindowRect(_hwnd, out _resizeRect);
        _resizeEdge = edge;
        _parked = false;
        (WidgetHost.Content as ComboView)?.BeginOuterResize(edge.HasFlag(Edge.Left), edge.HasFlag(Edge.Top), edge.HasFlag(Edge.Right), edge.HasFlag(Edge.Bottom));
        CaptureMouse();
        e.Handled = true;
    }

    void Window_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_resizeEdge == Edge.None) return;
        EndResize();
        e.Handled = true;
    }

    void Window_MouseLeave(object sender, MouseEventArgs e)
    {
        if (_resizeEdge == Edge.None) Cursor = null;
        LinkButton.Visibility = Visibility.Collapsed;
        if (_edgeLink != null) _edgeLink.Visibility = Visibility.Collapsed;
        if (Config.TitleMode != "" && !_titlePressed) PlaceTitle();
        ScheduleCollapse();
    }

    void EndResize()
    {
        _resizeEdge = Edge.None;
        (WidgetHost.Content as ComboView)?.EndOuterResize();
        if (IsMouseCaptured) ReleaseMouseCapture();
        Cursor = null;
        _manager.SaveSoon();
    }

    // ------------------------------------------------------------------ arrangement grid

    /// <summary>Where the haven is now, to undo "align all". Height is the unfolded one.</summary>
    internal (RECT Rect, int Height)? Placement() =>
        _hwnd == IntPtr.Zero || _parked ? null : (GetRect(), Config.Height);

    internal void Restore((RECT Rect, int Height) p)
    {
        if (_hwnd == IntPtr.Zero) return;
        Config.Height = p.Height;
        var r = p.Rect;
        SetWindowPos(_hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, SWP_NOZORDER | SWP_NOACTIVATE);
        CaptureBounds();
    }

    /// <summary>Puts the haven onto whole grid cells. Locked, docked and parked havens stay where they are.</summary>
    internal void AlignToGrid()
    {
        if (_hwnd == IntPtr.Zero || _parked || Config.Locked || !string.IsNullOrEmpty(Config.Dock)) return;
        double s = Scale;
        int minW = (int)(MinW * s), minH = (int)(MinH * s);
        var r = GetRect();
        if (_shownCollapsed)
        {
            // Folded: line up the unfolded size, keep the folded height on screen.
            int shown = r.Bottom - r.Top;
            var full = AnchorBottom
                ? new RECT { Left = r.Left, Right = r.Right, Bottom = r.Bottom, Top = r.Bottom - Config.Height }
                : new RECT { Left = r.Left, Right = r.Right, Top = r.Top, Bottom = r.Top + Config.Height };
            var n = GridSnap.At(full, S).Rect(full, minW, minH);
            Config.Height = n.Bottom - n.Top;
            int top = AnchorBottom ? n.Bottom - shown : n.Top;
            SetWindowPos(_hwnd, IntPtr.Zero, n.Left, top, n.Right - n.Left, shown, SWP_NOZORDER | SWP_NOACTIVATE);
        }
        else
        {
            var n = GridSnap.At(r, S).Rect(r, minW, minH);
            SetWindowPos(_hwnd, IntPtr.Zero, n.Left, n.Top, n.Right - n.Left, n.Bottom - n.Top, SWP_NOZORDER | SWP_NOACTIVATE);
            (WidgetHost.Content as ComboView)?.AlignToGrid(); // the dividers inside too
        }
        CaptureBounds();
    }

    // ------------------------------------------------------------------ title bar: move, attach, stack, tabs

    /// <summary>True if the screen point lies on this fence's title row (drop target for stacking).</summary>
    internal bool TitleContains(POINT p)
    {
        GetWindowRect(_hwnd, out var r);
        if (p.X < r.Left || p.X >= r.Right) return false;
        if (_titleBottomShown)
        {
            int hB = (int)((_look.TitleRowHeight + _look.BorderThickness.Bottom) * Scale);
            return p.Y < r.Bottom && p.Y >= r.Bottom - hB;
        }
        int titleH = (int)((_look.TitleRowHeight + _look.BorderThickness.Top) * Scale);
        return p.Y >= r.Top && p.Y < r.Top + titleH;
    }

    public void SetMergeHighlight(bool on)
    {
        Root.BorderBrush = on ? DropBorder : _normalBorder;
        Root.BorderThickness = on ? new Thickness(2) : _look.BorderThickness;
    }

    int TabIndexFromSource(object? source)
    {
        var d = source as DependencyObject;
        while (d != null && d != TabStrip)
        {
            if (d is Border { Tag: int i } b && VisualTreeHelper.GetParent(b) == TabStrip) return i;
            d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        }
        return -1;
    }

    void TitleArea_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (TitleEdit.Visibility == Visibility.Visible || _resizeEdge != Edge.None) return;
        if (e.ClickCount == 2)
        {
            EndTitlePress();
            ToggleCollapsed();
            e.Handled = true;
            return;
        }
        _pressedTab = TabIndexFromSource(e.OriginalSource);
        GetCursorPos(out _moveCursor);
        GetWindowRect(_hwnd, out _moveRect);
        _titlePressed = true;
        _moving = false;
        _dragHandle = (UIElement)sender; // the title, or the whole haven when there is no fixed title
        _dragHandle.CaptureMouse();
        e.Handled = true;
    }

    void TitleArea_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_titlePressed) return;
        GetCursorPos(out var p);
        int dx = p.X - _moveCursor.X, dy = p.Y - _moveCursor.Y;
        double s = Scale;

        if (!_moving)
        {
            if (Math.Abs(dx) < SystemParameters.MinimumHorizontalDragDistance * s &&
                Math.Abs(dy) < SystemParameters.MinimumVerticalDragDistance * s) return;
            if (Config.Locked) return;
            _moving = true;
            _parked = false;
            // Attached fences move along; with Alt the fence is pulled out of its group.
            _group = Keyboard.Modifiers.HasFlag(ModifierKeys.Alt) || !S.SnapToFences
                ? new List<(FenceWindow, RECT)>()
                : _manager.GetAttachedGroup(this).Select(w => (w, w.GetRect())).ToList();
            foreach (var (w, _) in _group) w.Unpark();
        }

        var r = _moveRect;
        if (_manager.GridActive)
        {
            // On the grid the haven hops from cell to cell; a folded haven that opens upwards keeps its bottom on a line.
            var proposed = new RECT { Left = r.Left + dx, Top = r.Top + dy, Right = r.Right + dx, Bottom = r.Bottom + dy };
            var g = GridSnap.At(proposed, S);
            dx += g.Left(proposed.Left) - proposed.Left;
            dy += _shownCollapsed && AnchorBottom ? g.Bottom(proposed.Bottom) - proposed.Bottom : g.Top(proposed.Top) - proposed.Top;
        }
        else if (S.SnapToFences)
        {
            var proposed = new RECT { Left = r.Left + dx, Top = r.Top + dy, Right = r.Right + dx, Bottom = r.Bottom + dy };
            var exclude = new HashSet<FenceWindow>(_group.Select(g => g.W)) { this };
            var (sx, sy) = _manager.Snap(proposed, exclude, (int)(SnapDistance * s));
            dx += sx;
            dy += sy;
        }
        (dx, dy) = KeepOnDesktop(r, dx, dy);
        SetWindowPos(_hwnd, IntPtr.Zero, r.Left + dx, r.Top + dy, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        foreach (var (w, wr) in _group)
            SetWindowPos(w.Hwnd, IntPtr.Zero, wr.Left + dx, wr.Top + dy, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);

        // Dropping the title onto another fence's title stacks both into one fence with tabs.
        var target = _group.Count == 0 && !Config.IsWidget ? _manager.FenceWithTitleAt(p, this) : null;
        if (target != _mergeTarget)
        {
            _mergeTarget?.SetMergeHighlight(false);
            _mergeTarget = target;
            _mergeTarget?.SetMergeHighlight(true);
        }
    }

    /// <summary>
    /// Havens snap to the outer screen edges and cannot be pushed past them (with or without folding at the edge).
    /// Edges with another screen behind them stay open, so a haven can still move across screens.
    /// </summary>
    (int Dx, int Dy) KeepOnDesktop(RECT r, int dx, int dy)
    {
        var b = r; // the haven together with the havens attached to it
        foreach (var (_, wr) in _group)
        {
            b.Left = Math.Min(b.Left, wr.Left); b.Top = Math.Min(b.Top, wr.Top);
            b.Right = Math.Max(b.Right, wr.Right); b.Bottom = Math.Max(b.Bottom, wr.Bottom);
        }
        var p = new RECT { Left = b.Left + dx, Top = b.Top + dy, Right = b.Right + dx, Bottom = b.Bottom + dy };
        var center = new POINT { X = (p.Left + p.Right) / 2, Y = (p.Top + p.Bottom) / 2 };
        DesktopLayer.MonitorRects(center, out var mon, out var wa);
        int cy = Math.Clamp(center.Y, mon.Top, mon.Bottom - 1), cx = Math.Clamp(center.X, mon.Left, mon.Right - 1);
        bool left = DesktopLayer.IsOutsideDesktop(mon.Left - 2, cy), right = DesktopLayer.IsOutsideDesktop(mon.Right + 1, cy);
        bool top = DesktopLayer.IsOutsideDesktop(cx, mon.Top - 2), bottom = DesktopLayer.IsOutsideDesktop(cx, mon.Bottom + 1);

        // On the grid a haven is pushed back by whole cells, so it stays on the grid.
        int step = _manager.GridActive ? Math.Max(1, (int)Math.Round(GridSnap.At(p, S).Cell)) : 1;
        static int Back(int over, int step) => (over + step - 1) / step * step;

        if (!_manager.GridActive && S.SnapToFences)
        {
            // Magnetic, like the edges of other havens.
            int th = (int)(SnapDistance * Scale);
            if (left && Math.Abs(p.Left - wa.Left) <= th) dx += wa.Left - p.Left;
            else if (right && Math.Abs(p.Right - wa.Right) <= th) dx += wa.Right - p.Right;
            if (top && Math.Abs(p.Top - wa.Top) <= th) dy += wa.Top - p.Top;
            else if (bottom && Math.Abs(p.Bottom - wa.Bottom) <= th) dy += wa.Bottom - p.Bottom;
            p = new RECT { Left = b.Left + dx, Top = b.Top + dy, Right = b.Right + dx, Bottom = b.Bottom + dy };
        }
        if (left && p.Left < wa.Left) dx += Back(wa.Left - p.Left, step);
        else if (right && p.Right > wa.Right) dx -= Back(p.Right - wa.Right, step);
        if (top && p.Top < wa.Top) dy += Back(wa.Top - p.Top, step);
        else if (bottom && p.Bottom > wa.Bottom) dy -= Back(p.Bottom - wa.Bottom, step);
        return (dx, dy);
    }

    void TitleArea_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (!_titlePressed) return;
        bool moved = _moving;
        int tab = _pressedTab;
        var target = _mergeTarget;
        var group = _group;
        EndTitlePress();

        if (!moved)
        {
            if (tab >= 0 && tab != Config.ActiveTab) SwitchTab(tab);
            return;
        }
        if (target != null)
        {
            _manager.MergeInto(this, target);
            return;
        }
        if (group.Count > 0)
        {
            Undock();
            foreach (var (w, _) in group) w.Undock();
        }
        // On the grid, the first cell sits half a gap from the screen edge: that must not fold the haven away.
        else if (EdgeDocking && !_manager.GridActive) UpdateDock();
        else Undock();
        if (group.Count == 0)
        {
            // A detached haven stays detached while it touches others; dropped on its own, it may connect again later.
            if (!_manager.HasNeighbour(this)) Config.Detached = false;
            if (S.SnapToFences && !Config.Detached && !_manager.GridActive && !_shownCollapsed && string.IsNullOrEmpty(Config.Dock))
            {
                var r = _manager.MatchNeighbourSize(this, GetRect());
                SetWindowPos(_hwnd, IntPtr.Zero, r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top, SWP_NOZORDER | SWP_NOACTIVATE);
            }
            UpdateLinkButton();
        }
        _manager.SaveSoon();
    }

    void EndTitlePress()
    {
        _titlePressed = false;
        _moving = false;
        _pressedTab = -1;
        _group = new List<(FenceWindow, RECT)>();
        _mergeTarget?.SetMergeHighlight(false);
        _mergeTarget = null;
        if (_dragHandle?.IsMouseCaptured == true) _dragHandle.ReleaseMouseCapture();
    }

    void TitleArea_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_titlePressed) EndTitlePress();
    }

    internal void ClearSelection()
    {
        if (!_menuOpen && Items.SelectedItems.Count > 0) Items.SelectedItems.Clear();
    }

    // ------------------------------------------------------------------ tabs

    void SwitchTab(int index)
    {
        if (index < 0 || index >= Config.Tabs.Count) return;
        Config.ActiveTab = index;
        _inside.Clear();
        Items.SelectedItems.Clear();
        OnTabsChanged();
        _manager.SaveSoon();
    }

    /// <summary>Tabs or their folders changed: rebuild title, watcher and content.</summary>
    public void OnTabsChanged()
    {
        Config.ActiveTab = Math.Clamp(Config.ActiveTab, 0, Math.Max(0, Config.Tabs.Count - 1));
        UpdateTitle();
        SetupWatcher();
        _items.Clear();
        Refresh();
    }

    public void AddTabs(IReadOnlyList<FenceTab> tabs)
    {
        int first = Config.Tabs.Count;
        Config.Tabs.AddRange(tabs);
        Config.ActiveTab = first;
        OnTabsChanged();
    }

    // ------------------------------------------------------------------ folder content

    void SetupWatcher()
    {
        _watcher?.Dispose();
        _watcher = null;
        if (Config.IsWidget || Config.Tabs.Count == 0 || !Directory.Exists(Folder)) return;
        try
        {
            _watcher = new FileSystemWatcher(Folder)
            {
                IncludeSubdirectories = false,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.Attributes |
                               NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            FileSystemEventHandler changed = (_, _) => Dispatcher.BeginInvoke(RefreshSoon);
            _watcher.Created += changed;
            _watcher.Deleted += changed;
            _watcher.Changed += changed;
            _watcher.Renamed += (_, _) => Dispatcher.BeginInvoke(RefreshSoon);
            _watcher.Error += (_, _) => Dispatcher.BeginInvoke(() => { SetupWatcher(); RefreshSoon(); });
            _watcher.EnableRaisingEvents = true;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    internal void RefreshSoon()
    {
        _refreshTimer.Stop();
        _refreshTimer.Start();
    }

    void Refresh()
    {
        if (_items.Any(i => i.IsEditing))
        {
            RefreshSoon(); // don't disturb an inline rename
            return;
        }
        if (Config.IsWidget || Config.Tabs.Count == 0) return;

        if (_inside.Count > 0 && (!Config.OpenInside || !FileOps.IsSameOrInside(_inside[0], Tab.Folder))) _inside.Clear(); // from another folder
        while (_inside.Count > 0 && !Directory.Exists(_inside[^1])) _inside.RemoveAt(_inside.Count - 1);
        var folder = Folder;
        BackButton.Visibility = _inside.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_inside.Count > 0) BackText.Text = "‹  " + Path.GetFileName(folder);
        if (!Directory.Exists(folder))
        {
            _items.Clear();
            ShowHint(L.F("Ordner nicht gefunden:\n{0}", folder));
            return;
        }

        var selected = new HashSet<string>(Selected().Select(i => i.Path), StringComparer.OrdinalIgnoreCase);
        var entries = new List<FenceItem>();
        try
        {
            foreach (var fsi in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                if ((fsi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                entries.Add(new FenceItem(fsi.FullName, fsi is DirectoryInfo, fsi.LastWriteTimeUtc,
                    fsi is FileInfo fi ? fi.Length : 0));
            }
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            ShowHint(L.T("Ordner kann nicht gelesen werden."));
            return;
        }

        Comparison<FenceItem> byName = (a, b) => StrCmpLogicalW(a.DisplayName, b.DisplayName);
        var played = new Dictionary<string, DateTime>();
        DateTime Played(FenceItem i) => played.TryGetValue(i.Path, out var t) ? t : played[i.Path] = GameInfo.LastPlayed(i.Path);
        Comparison<FenceItem> cmp = Tab.SortBy switch
        {
            "Typ" => (a, b) =>
            {
                int c = string.Compare(Path.GetExtension(a.FileName), Path.GetExtension(b.FileName), StringComparison.OrdinalIgnoreCase);
                return c != 0 ? c : byName(a, b);
            },
            "Datum" => (a, b) => b.Stamp.CompareTo(a.Stamp),
            "Größe" => (a, b) => b.Length.CompareTo(a.Length),
            "Gespielt" => (a, b) =>
            {
                int c = Played(b).CompareTo(Played(a));
                return c != 0 ? c : byName(a, b);
            },
            _ => byName,
        };
        entries.Sort((a, b) => a.IsDirectory != b.IsDirectory ? (a.IsDirectory ? -1 : 1) : cmp(a, b));

        _items.Clear();
        foreach (var it in entries) _items.Add(it);
        foreach (var it in entries.Where(i => selected.Contains(i.Path))) Items.SelectedItems.Add(it);

        if (entries.Count == 0) ShowHint(L.T("Dateien hierher ziehen"));
        else EmptyHint.Visibility = Visibility.Collapsed;

        LoadIcons(entries);
        if (Config.CoverView) LoadCovers(entries);
        if (Config.OpenInside) LoadTiles(entries);
    }

    /// <summary>A sub-haven is drawn as a tile with the first icons that are in it.</summary>
    void LoadTiles(List<FenceItem> entries)
    {
        int px = (int)Math.Ceiling(EffIconSize * VisualTreeHelper.GetDpi(this).DpiScaleX);
        foreach (var item in entries.Where(e => e.IsDirectory))
            Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () =>
            {
                try
                {
                    var inside = new DirectoryInfo(item.Path).EnumerateFileSystemInfos()
                        .Where(f => (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0).Take(4).ToList();
                    var tile = new DrawingGroup();
                    RenderOptions.SetBitmapScalingMode(tile, BitmapScalingMode.Fant);
                    using (var dc = tile.Open())
                    {
                        var back = new SolidColorBrush(Color.FromArgb(0x38, 0xFF, 0xFF, 0xFF));
                        double radius = _look.ItemCorner.TopLeft * 2;
                        dc.DrawRoundedRectangle(back, new Pen(back, 1), new Rect(0, 0, 100, 100), radius, radius);
                        for (int i = 0; i < inside.Count; i++)
                            if (ShellIcons.Get(inside[i].FullName, px / 2 + 8) is { } icon)
                                dc.DrawImage(icon, new Rect(9 + i % 2 * 44, 9 + i / 2 * 44, 38, 38));
                    }
                    item.Icon = new DrawingImage(tile);
                }
                catch (Exception ex) { Log.Error(ex); }
            });
    }

    void GoInside(string folder)
    {
        _inside.Add(folder);
        ShowFolder();
        _manager.SaveSoon();
    }

    void BackButton_Click(object sender, RoutedEventArgs e)
    {
        if (_inside.Count > 0) _inside.RemoveAt(_inside.Count - 1);
        ShowFolder();
        _manager.SaveSoon();
    }

    void ShowFolder()
    {
        Items.SelectedItems.Clear();
        SetupWatcher();
        _items.Clear();
        Refresh();
    }

    void LoadCovers(List<FenceItem> entries)
    {
        int px = (int)Math.Ceiling(EffIconSize * 2 * VisualTreeHelper.GetDpi(this).DpiScaleX);
        foreach (var it in entries)
        {
            var item = it;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, async () =>
            {
                var cover = GameInfo.Cover(item.Path, px) ?? AutoCover.Stored(item.Path, px)
                    ?? (Config.OnlineCovers ? AutoCover.Found(item.DisplayName, px) : null);
                if (cover != null) { item.Cover = cover; return; }
                if (item.IsDirectory) return;
                item.Cover = AutoCover.Paint(item.Path, item.DisplayName, px);
                if (await AutoCover.FetchAsync(item.Path)) item.Cover = AutoCover.Stored(item.Path, px);
                else if (Config.OnlineCovers && await AutoCover.SearchAsync(item.DisplayName)) item.Cover = AutoCover.Found(item.DisplayName, px);
            });
        }
    }

    void ShowHint(string text)
    {
        EmptyHint.Text = text;
        EmptyHint.Visibility = Visibility.Visible;
    }

    void LoadIcons(List<FenceItem> entries)
    {
        int px = (int)Math.Ceiling(EffIconSize * VisualTreeHelper.GetDpi(this).DpiScaleX);
        foreach (var it in entries)
        {
            if (_iconCache.TryGetValue(it.Path, out var c) && c.Stamp == it.Stamp && c.Px == px)
            {
                it.Icon = c.Icon;
                continue;
            }
            var item = it;
            Dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
            {
                var icon = ShellIcons.Get(item.Path, px);
                _iconCache[item.Path] = (item.Stamp, px, icon);
                item.Icon = icon;
            });
        }
    }

    List<FenceItem> Selected() => Items.SelectedItems.Cast<FenceItem>().ToList();

    void Open(FenceItem it)
    {
        if (it.IsDirectory && Config.OpenInside)
        {
            GoInside(it.Path);
            return;
        }
        LaunchLog.Open(it.Path);
        if (Tab.SortBy == "Gespielt") RefreshSoon();
    }

    /// <summary>Delete with the deletion protection: ask first, and only ever to the recycle bin.</summary>
    void DeleteItems(List<FenceItem> sel, bool permanentRequested)
    {
        if (sel.Count == 0) return;
        var paths = sel.Select(i => i.Path).ToList();
        if (S.DeleteProtection)
        {
            string what = sel.Count == 1 ? L.F("„{0}“", sel[0].DisplayName) : L.F("{0} Elemente", sel.Count);
            if (MessageBox.Show(this, L.F("{0} in den Papierkorb verschieben?", what), L.T("DeskHaven – Löschschutz"),
                    MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
            FileOps.Delete(_hwnd, paths, permanent: false, alreadyConfirmed: true);
        }
        else
        {
            FileOps.Delete(_hwnd, paths, permanentRequested);
        }
        RefreshSoon();
    }

    // ------------------------------------------------------------------ mouse & keyboard on items

    static T? FindAncestor<T>(DependencyObject? d) where T : DependencyObject
    {
        while (d != null && d is not T)
            d = d is Visual or System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
        return d as T;
    }

    static FenceItem? ItemFromSource(object? source) =>
        FindAncestor<ListBoxItem>(source as DependencyObject)?.DataContext as FenceItem;

    static bool IsInTextBox(object? source) => FindAncestor<TextBox>(source as DependencyObject) != null;

    void Items_MouseDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || IsInTextBox(e.OriginalSource)) return;
        if (ItemFromSource(e.OriginalSource) is { } it) Open(it);
    }

    void Items_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInTextBox(e.OriginalSource)) return;
        _pressedItem = ItemFromSource(e.OriginalSource);
        _dragStart = _pressedItem != null ? e.GetPosition(Items) : null;
        _deferSelect = false;

        // Keep a multi-selection when pressing one of its items, so all of them can be dragged.
        if (_pressedItem != null && e.ClickCount == 1 && Keyboard.Modifiers == ModifierKeys.None &&
            Items.SelectedItems.Count > 1 && Items.SelectedItems.Contains(_pressedItem))
        {
            _deferSelect = true;
            Items.Focus();
            e.Handled = true;
        }
    }

    void Items_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_deferSelect && _pressedItem != null)
        {
            Items.SelectedItems.Clear();
            Items.SelectedItem = _pressedItem;
        }
        _deferSelect = false;
        _dragStart = null;
        _pressedItem = null;
    }

    void Items_PreviewMouseMove(object sender, MouseEventArgs e)
    {
        if (_dragStart is not Point start || _pressedItem == null || e.LeftButton != MouseButtonState.Pressed) return;
        var pos = e.GetPosition(Items);
        if (Math.Abs(pos.X - start.X) < SystemParameters.MinimumHorizontalDragDistance &&
            Math.Abs(pos.Y - start.Y) < SystemParameters.MinimumVerticalDragDistance) return;

        var paths = Items.SelectedItems.Contains(_pressedItem)
            ? Selected().Select(i => i.Path).ToArray()
            : new[] { _pressedItem.Path };
        _dragStart = null;
        _pressedItem = null;
        _deferSelect = false;

        _draggingOut = true;
        try
        {
            DragDrop.DoDragDrop(Items, new DataObject(DataFormats.FileDrop, paths),
                DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
        finally
        {
            _draggingOut = false;
        }
        RefreshSoon();
        ScheduleCollapse();
    }

    void Items_PreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (IsInTextBox(e.OriginalSource)) return;
        var it = ItemFromSource(e.OriginalSource);
        if (it == null) Items.SelectedItems.Clear();
        else if (!Items.SelectedItems.Contains(it))
        {
            Items.SelectedItems.Clear();
            Items.SelectedItem = it;
        }
    }

    void Root_PreviewMouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (IsInTextBox(e.OriginalSource)) return;
        e.Handled = true;
        int tab = TabIndexFromSource(e.OriginalSource);
        if (tab >= 0 && tab != Config.ActiveTab) SwitchTab(tab); // the menu then acts on that tab
        GetCursorPos(out var pt);
        _menuOpen = true;
        try
        {
            var combo = WidgetHost.Content as ComboView;
            _section = combo?.SectionAt(e.OriginalSource as DependencyObject);
            _channel = ChannelAt(e.OriginalSource as DependencyObject);
            if (_section?.View is FolderPanel panel && FolderPanel.ItemAt(e.OriginalSource) is { } file)
                ShellContextMenu.ShowForItems(_hwnd, panel.Selection(file), pt, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
            else if (ItemFromSource(e.OriginalSource) != null && Items.SelectedItems.Count > 0) ShowItemMenu(pt);
            else ShowFenceMenu(pt);
        }
        finally
        {
            _menuOpen = false;
            ScheduleCollapse();
        }
    }

    void Items_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return;
        var sel = Selected();
        switch (e.Key)
        {
            case Key.Enter:
                foreach (var it in sel) Open(it);
                e.Handled = true;
                break;
            case Key.Delete:
                DeleteItems(sel, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                e.Handled = true;
                break;
            case Key.F2:
                if (sel.Count == 1) BeginRename(sel[0]);
                e.Handled = true;
                break;
            case Key.Back:
                if (_inside.Count > 0) BackButton_Click(this, e);
                e.Handled = true;
                break;
            case Key.F5:
                Refresh();
                e.Handled = true;
                break;
        }
    }

    // ------------------------------------------------------------------ context menus

    (FenceConfig Config, FrameworkElement View)? _section;
    FenceLook.ColorKey? _channel;

    static readonly (string Name, string Hex)[] ChannelPalette =
    {
        ("Grün", "#4CC252"), ("Türkis", "#3FC4D6"), ("Blau", "#4B7BF0"), ("Violett", "#A24BE0"), ("Pink", "#E64BD0"),
        ("Rot", "#F04545"), ("Orange", "#F2843B"), ("Gelb", "#E8BC3A"), ("Weiß", "#F4F4F4"),
    };

    static FenceLook.ColorKey? ChannelAt(DependencyObject? d)
    {
        for (; d != null; d = d is Visual ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
            if (d is FrameworkElement { Tag: FenceLook.ColorKey key }) return key;
        return null;
    }

    void SetChannelColor(string? hex)
    {
        if (_channel == null) return;
        if (hex == null) TargetConfig.ChannelColors.Remove(_channel.Key);
        else TargetConfig.ChannelColors[_channel.Key] = hex;
        (TargetView as MixerView)?.Rebuild();
        (TargetView as SystemView)?.Build();
        _manager.SaveSoon();
    }
    FenceConfig TargetConfig => _section?.Config ?? Config;
    object? TargetView => _section?.View ?? WidgetHost.Content;

    void SectionChanged()
    {
        if (WidgetHost.Content is ComboView combo)
        {
            if (_section is { } s) combo.Rebuild(s.Config);
            else combo.Build();
        }
        else LookChanged();
        _manager.SaveSoon();
    }

    void AddSection(string kind)
    {
        if (WidgetHost.Content is not ComboView combo) return;
        var section = new FenceConfig { Widget = kind };
        if (kind != "") { combo.Add(section); MakeRoom(section); return; }
        _manager.PickSectionFolder(this, FenceManager.Root, folder =>
        {
            section.Tabs.Add(new FenceTab { Title = Path.GetFileName(folder), Folder = folder });
            combo.Add(section);
            MakeRoom(section);
        });
    }

    /// <summary>
    /// A combo haven grows when a section is added, so the new one is not squeezed in or cut off at the edge.
    /// </summary>
    void MakeRoom(FenceConfig added)
    {
        if (_hwnd == IntPtr.Zero || _parked || _shownCollapsed || !string.IsNullOrEmpty(Config.Dock) || Config.Sections.Count < 2) return;
        var r = GetRect();
        var center = new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
        double scale = DesktopLayer.ScaleAt(center, out var wa);
        int extra = (int)(Math.Clamp(added.Weight * 100, 120, 260) * scale);
        int w = r.Right - r.Left, h = r.Bottom - r.Top;
        if (Config.SectionsStacked) h = Math.Max(h, Math.Min(h + extra, wa.Bottom - wa.Top));
        else w = Math.Max(w, Math.Min(w + extra, wa.Right - wa.Left));
        int x = Math.Max(wa.Left, Math.Min(r.Left, wa.Right - w));
        int y = Math.Max(wa.Top, Math.Min(r.Top, wa.Bottom - h));
        SetWindowPos(_hwnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        CaptureBounds();
        _manager.SaveSoon();
    }

    /// <summary>After a section's folder was renamed outside DeskHaven.</summary>
    internal void RebuildSections() => (WidgetHost.Content as ComboView)?.Build();

    void NewSubHaven()
    {
        if (!Directory.Exists(Folder)) return;
        try
        {
            var name = L.T("Unter-Haven");
            var path = Path.Combine(Folder, name);
            for (int i = 2; Directory.Exists(path) || File.Exists(path); i++) path = Path.Combine(Folder, $"{name} {i}");
            Directory.CreateDirectory(path);
            Config.OpenInside = true;
            _manager.SaveSoon();
            Refresh();
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    void ShowItemMenu(POINT pt)
    {
        var sel = Selected();
        if (sel.Count == 0) return;
        List<MenuEntry>? cover = null;
        if (Config.CoverView && sel.Count == 1)
        {
            cover = new List<MenuEntry> { new(CmdPickCover, L.T("Eigenes Cover wählen…")) };
            if (GameInfo.OwnCover(sel[0].Path) != null) cover.Add(new(CmdClearCover, L.T("Eigenes Cover entfernen")));
        }
        var picked = ShellContextMenu.ShowForItems(_hwnd, sel.Select(i => i.Path).ToList(), pt,
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift), verb =>
            {
                if (string.Equals(verb, "rename", StringComparison.OrdinalIgnoreCase))
                {
                    BeginRename(sel[0]);
                    return true;
                }
                if (string.Equals(verb, "delete", StringComparison.OrdinalIgnoreCase) && S.DeleteProtection)
                {
                    DeleteItems(sel, false);
                    return true;
                }
                return false;
            }, cover);
        if (picked.CustomId == CmdPickCover)
        {
            var dlg = new OpenFileDialog { Filter = L.T("Bilder") + "|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.webp" };
            if (dlg.ShowDialog(this) == true) GameInfo.SetOwnCover(sel[0].Path, dlg.FileName);
        }
        else if (picked.CustomId == CmdClearCover)
        {
            GameInfo.SetOwnCover(sel[0].Path, null);
            sel[0].Cover = null;
        }
        if (Config.CoverView) LoadCovers(_items.ToList());
        RefreshSoon();
    }

    void ShowFenceMenu(POINT pt)
    {
        var (all, run) = BuildMenu();
        var custom = ShortMenu(all);
        var folder = !Config.IsWidget && Directory.Exists(Folder) ? Folder : null;
        var res = ShellContextMenu.ShowForFolderBackground(_hwnd, folder, pt, custom,
            Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
        if (res.CustomId is not int id)
        {
            if (res.Verb != null) RefreshSoon();
            return;
        }
        run(id);
    }

    /// <summary>
    /// The right-click menu: what belongs to the clicked spot and what is needed often.
    /// Everything one sets up once is in the setup window.
    /// </summary>
    List<MenuEntry> ShortMenu(List<MenuEntry> all)
    {
        var menu = new List<MenuEntry>();
        void Take(params int[] ids)
        {
            foreach (var id in ids)
                if (all.FirstOrDefault(m => m.Id == id && m.Sub == null) is { } entry) menu.Add(entry);
        }
        void Line()
        {
            if (menu.Count > 0 && menu[^1] != MenuEntry.Separator) menu.Add(MenuEntry.Separator);
        }

        if (_channel != null && all.FirstOrDefault(m => m.Sub?.Any(s => s.Id == CmdChannelReset) == true) is { } color) menu.Add(color);
        Take(CmdEditCountdown);
        if (_section != null) Take(CmdRemoveSection);
        if (Config.Widget == "Calendar") Take(CmdRefresh);
        Line();
        Take(CmdLookPanel);
        Line();
        Take(CmdLock, CmdLinkToggle, CmdCollapse, CmdGridEditor);
        Line();
        if (!Config.IsWidget) Take(CmdOpenFolder, CmdAddTab);
        Take(CmdDetachTab, CmdRemoveTab);
        Line();
        var add = all.Where(m => m.Id is CmdNewFence or CmdNewMedia or CmdNewCalendar).ToList();
        if (all.FirstOrDefault(m => m.Sub?.Any(s => s.Id == CmdNewInbox) == true) is { } more) add.AddRange(more.Sub!);
        menu.Add(new(0, L.T("Neu hinzufügen"), Sub: add));
        Take(CmdRenameFence, CmdSettings, CmdRemoveFence);
        return menu;
    }

    /// <summary>All commands of this haven and what runs them; used by the menu and by the setup window.</summary>
    (List<MenuEntry> Entries, Action<int> Run) BuildMenu()
    {
        var styleSub = new List<MenuEntry>
        {
            new(CmdStyleDefault, L.F("Standard ({0})", L.T(FenceLook.StyleName(S.Style))), Config.Style == null),
            MenuEntry.Separator,
        };
        for (int i = 0; i < FenceLook.Styles.Length; i++)
            styleSub.Add(new(CmdStyleBase + i, L.T(FenceLook.Styles[i].Name), Config.Style == FenceLook.Styles[i].Id));

        bool paletteColor = FenceLook.Palette.Any(p => string.Equals(p.Hex, Config.Color, StringComparison.OrdinalIgnoreCase));
        var colorSub = new List<MenuEntry> { new(CmdColorDefault, L.T("Standard (aus den Einstellungen)"), Config.Color == null), MenuEntry.Separator };
        for (int i = 0; i < FenceLook.Palette.Length; i++)
            colorSub.Add(new(CmdColorBase + i, L.T(FenceLook.Palette[i].Name),
                string.Equals(FenceLook.Palette[i].Hex, Config.Color, StringComparison.OrdinalIgnoreCase)));
        colorSub.Add(MenuEntry.Separator);
        colorSub.Add(new(CmdCustomColor, L.T("Eigene Farbe…"), Config.Color != null && !paletteColor));

        var opacitySub = new List<MenuEntry> { new(CmdOpacityDefault, L.F("Standard ({0})", $"{S.Opacity} %"), Config.Opacity == null), MenuEntry.Separator };
        opacitySub.AddRange(OpacitySteps.Select(v =>
            new MenuEntry(CmdOpacityBase + v, v == 0 ? L.T("Nur Symbole (0 %)") : $"{v} %", Config.Opacity == v)));

        var iconSub = new List<MenuEntry> { new(CmdIconDefault, L.T("Standardgröße (aus den Einstellungen)"), Config.IconSize == null), MenuEntry.Separator };
        iconSub.AddRange(FenceLook.IconSizes.Select(s => new MenuEntry(CmdIconBase + s.Size, L.T(s.Name), Config.IconSize == s.Size)));
        iconSub.Add(MenuEntry.Separator);
        iconSub.Add(new(CmdLabels, L.T("Beschriftung anzeigen"), EffLabels));

        var titleSub = new List<MenuEntry>
        {
            new(CmdTitleDefault, L.F("Standard ({0})", S.TitleBottom ? L.T("unten") : L.T("oben")), Config.TitleBottom == null),
            MenuEntry.Separator,
            new(CmdTitleTop, L.T("Oben"), Config.TitleBottom == false),
            new(CmdTitleBottom, L.T("Unten"), Config.TitleBottom == true),
            MenuEntry.Separator,
            new(CmdTitleAlways, L.T("Immer anzeigen"), Config.TitleMode == ""),
            new(CmdTitleHover, L.T("Nur beim Drüberfahren"), Config.TitleMode == "Hover"),
            new(CmdTitleNone, L.T("Kein Titel"), Config.TitleMode == "Hidden"),
        };
        var alignSub = new List<MenuEntry>
        {
            new(CmdAlignLeft, L.T("Linksbündig"), Config.Align == ""),
            new(CmdAlignCenter, L.T("Zentriert"), Config.Align == "Center"),
            new(CmdAlignRight, L.T("Rechtsbündig"), Config.Align == "Right"),
        };

        var sortSub = SortModes.Select((m, i) => new MenuEntry(CmdSortBase + i, L.T(m.Name), Tab.SortBy == m.Id)).ToList();

        var target = _section?.Config ?? Config;
        bool clock = target.Widget == "Clock";
        var zoneSub = Zones.All.Select((z, i) =>
            new MenuEntry(CmdZoneBase + i, L.T(z.Name), target.ClockZones.Any(k => Zones.KeyOf(k) == z.Key))).ToList();
        List<MenuEntry> Choices((string Id, string Name)[] options, int command, string current) =>
            options.Select((o, i) => new MenuEntry(command + i, L.T(o.Name), current == o.Id)).ToList();

        bool removeBlocked = Config.Locked && S.DeleteProtection;
        // Also here, not only as the chain in the title: havens without a visible title have no chain.
        bool linkable = S.SnapToFences && !Config.Locked && (Config.Detached || _manager.HasNeighbour(this));
        var custom = new List<MenuEntry>
        {
            new(CmdCollapse, L.T("Einklappen (Doppelklick auf Titel)"), Config.Collapsed),
            new(CmdEdgeDock, L.T("Am Bildschirmrand automatisch einklappen"), EdgeDocking, Enabled: S.DockAtScreenEdge),
            new(CmdLock, L.T("Position und Größe sperren"), Config.Locked),
            new(CmdGridEditor, L.T("Anordnen mit Raster…")),
            MenuEntry.Separator,
            new(CmdLookPanel, L.T("Haven einrichten…")),
            new(0, L.T("Design"), Sub: styleSub),
            new(0, L.T("Farbe"), Sub: colorSub),
            new(0, L.T("Deckkraft"), Sub: opacitySub),
            new(0, L.T("Symbole"), Sub: iconSub),
            new(0, L.T("Titel"), Sub: titleSub),
            new(0, L.T("Ausrichtung"), Sub: alignSub),
            new(0, L.T("Sortieren nach"), Sub: sortSub),
            new(CmdCoverView, L.T("Spiele-Cover anzeigen"), Config.CoverView),
            new(CmdOnlineCovers, L.T("Fehlende Cover online suchen (Steam)"), Config.OnlineCovers, Enabled: Config.CoverView),
            MenuEntry.Separator,
            new(CmdRenameFence, Config.Tabs.Count > 1 ? L.T("Tab umbenennen") : Config.IsWidget ? L.T("Widget umbenennen") : L.T("DeskHaven umbenennen")),
        };
        if (linkable)
            custom.Insert(custom.FindIndex(m => m.Id == CmdLock) + 1,
                new(CmdLinkToggle, Config.Detached ? L.T("Wieder mit Nachbarn verbinden") : L.T("Von Nachbarn lösen (allein verschieben)")));
        if (Config.Widget == "Combo")
        {
            var kinds = ComboView.Kinds.Select((k, i) => new MenuEntry(CmdSectionBase + i, L.T(k.Name))).ToList();
            var own = new List<MenuEntry>
            {
                new(0, L.T("Bereich hinzufügen"), Sub: kinds, Enabled: !Config.Locked),
                new(CmdRemoveSection, L.T("Diesen Bereich entfernen"), Enabled: _section != null && !Config.Locked),
                new(CmdSideBySide, L.T("Bereiche nebeneinander"), !Config.SectionsStacked),
                new(CmdStacked, L.T("Bereiche untereinander"), Config.SectionsStacked),
            };
            if (_section?.View is FolderPanel) own.Add(new(CmdSectionFolder, L.T("Ordner dieses Bereichs ändern…")));
            own.Add(MenuEntry.Separator);
            custom.InsertRange(0, own);
        }
        if (clock)
            custom.InsertRange(0, new MenuEntry[]
            {
                new(0, L.T("Ziffernblatt"), Sub: Choices(ClockView.Layouts, CmdClockLayout, target.ClockLayout)),
                new(0, L.T("Schriftstärke"), Sub: Choices(ClockView.Weights, CmdClockWeight, target.ClockWeight)),
                new(0, L.T("Schriftart"), Sub: Choices(ClockView.Fonts, CmdClockFont, target.ClockFont)),
                new(0, L.T("Akzentfarbe"), Sub: Choices(ClockView.Accents, CmdClockAccent, target.ClockAccent)),
                new(CmdSeconds, L.T("Sekunden anzeigen"), target.ClockSeconds),
                new(CmdNoDate, L.T("Datum anzeigen"), !target.ClockNoDate),
                new(Cmd12h, L.T("12-Stunden-Anzeige"), target.Clock12h),
                new(0, L.T("Zeitzonen"), Sub: zoneSub),
                new(CmdConverter, L.T("Zeit umrechnen"), target.ClockConverter),
                MenuEntry.Separator,
            });
        List<string> blockIds = new();
        if (target.Widget == "System")
        {
            var blocks = new List<MenuEntry>();
            foreach (var (key, name) in SystemView.Blocks)
            {
                blocks.Add(new(CmdBlockBase + blockIds.Count, L.T(name), target.SystemBlocks.Contains(key)));
                blockIds.Add(key);
            }
            blocks.Add(MenuEntry.Separator);
            foreach (var drive in SystemView.Drives().Concat(target.SystemBlocks.Where(b => b.StartsWith("drive:")).Select(b => b[6..])).Distinct())
            {
                blocks.Add(new(CmdBlockBase + blockIds.Count, L.F("Laufwerk {0}", drive), target.SystemBlocks.Contains("drive:" + drive)));
                blockIds.Add("drive:" + drive);
            }
            custom.InsertRange(0, new MenuEntry[]
            {
                new(0, L.T("Werte anzeigen"), Sub: blocks),
                new(CmdArrangeBlocks, L.T("Werte anordnen…"), Enabled: !Config.Locked && target.SystemBlocks.Count > 1),
                new(0, L.T("Balken-Design"), Sub: Choices(SystemView.Bars, CmdBarBase, target.BarStyle)),
                new(CmdGetHwInfo, L.T("HWiNFO laden (für CPU-Temperatur)…")),
                new(CmdFpsSetup, L.T("FPS einrichten…")),
                MenuEntry.Separator,
            });
        }
        if (target.Widget == "Mixer")
            custom.Insert(0, new(CmdMixerBrightness, L.T("Bildschirmhelligkeit mit anzeigen"), target.MixerBrightness));
        if (target.Widget is "Mixer" or "Brightness")
            custom.InsertRange(0, new MenuEntry[]
            {
                new(CmdMixerLying, L.T("Regler liegend"), !target.MixerUpright),
                new(CmdMixerUpright, L.T("Regler hochkant"), target.MixerUpright),
                MenuEntry.Separator,
            });
        if (target.Widget == "Countdown")
            custom.InsertRange(0, new MenuEntry[] { new(CmdEditCountdown, L.T("Release ändern…")), MenuEntry.Separator });
        List<Action<FenceConfig>> playerActions = new();
        if (target.Widget == "Media")
        {
            int Add(Action<FenceConfig> action) { playerActions.Add(action); return CmdPlayerBase + playerActions.Count - 1; }
            var player = new List<MenuEntry>
            {
                new(0, L.T("Player-Vorlage"), Sub: PlayerDesign.Presets.Select((p, i) =>
                    new MenuEntry(Add(cfg => PlayerDesign.Apply(cfg, i)), L.T(p.Name), PlayerDesign.Is(target, i))).ToList()),
            };
            foreach (var part in PlayerDesign.Parts)
                player.Add(new(0, L.T(part.Name), Sub: part.Options.Select(o =>
                    new MenuEntry(Add(cfg => part.Set(cfg, o.Id)), L.T(o.Name), part.Get(target) == o.Id)).ToList()));
            player.Add(MenuEntry.Separator);
            custom.InsertRange(0, player);
        }
        if (_channel != null)
        {
            var own = target.ChannelColors.GetValueOrDefault(_channel.Key);
            var colors = ChannelPalette.Select((p, i) => new MenuEntry(CmdChannelBase + i, L.T(p.Name), own == p.Hex)).ToList();
            colors.Add(MenuEntry.Separator);
            colors.Add(new(CmdChannelCustom, L.T("Eigene Farbe…")));
            colors.Add(new(CmdChannelReset, L.T("Zurücksetzen"), Enabled: own != null));
            custom.InsertRange(0, new MenuEntry[] { new(0, L.F("Farbe: {0}", _channel.Name), Sub: colors), MenuEntry.Separator });
        }
        if (!Config.IsWidget)
        {
            custom.Add(new(CmdNewSubHaven, L.T("Neues Unter-Haven")));
            custom.Add(new(CmdOpenInside, L.T("Ordner im Haven öffnen"), Config.OpenInside));
            custom.Add(new(CmdAddTab, L.T("Neuer Tab")));
        }
        if (Config.Tabs.Count > 1)
        {
            custom.Add(new(CmdDetachTab, L.T("Tab als eigenes DeskHaven lösen")));
            custom.Add(new(CmdRemoveTab, L.T("Tab entfernen…"), Enabled: !(Config.Locked && S.DeleteProtection)));
        }
        custom.AddRange(new[]
        {
            MenuEntry.Separator,
            new MenuEntry(CmdChangeFolder, L.T("Anderen Ordner anzeigen…")),
            new MenuEntry(CmdOpenFolder, L.T("Ordner im Explorer öffnen")),
            new MenuEntry(CmdRefresh, L.T("Aktualisieren")),
            MenuEntry.Separator,
            new MenuEntry(CmdNewFence, L.T("Neues DeskHaven")),
            new MenuEntry(CmdNewMedia, L.T("Neuer Media-Player")),
            new MenuEntry(CmdNewCalendar, L.T("Neuer Kalender")),
            new MenuEntry(0, L.T("Weitere Widgets"), Sub: new List<MenuEntry>
            {
                new(CmdNewInbox, L.T("Eingang")),
                new(CmdNewClock, L.T("Uhr")),
                new(CmdNewCountdown, L.T("Countdown")),
                new(CmdNewNote, L.T("Notiz")),
                new(CmdNewSystem, L.T("System")),
                new(CmdNewMixer, L.T("Lautstärkemixer")),
                new(CmdNewDevices, L.T("Audioausgabe")),
                new(CmdNewBrightness, L.T("Bildschirmhelligkeit")),
                new(CmdNewCombo, L.T("Kombi-Haven (mehrere Bereiche)")),
            }),
            new MenuEntry(CmdSettings, L.T("Einstellungen…")),
            new MenuEntry(CmdRemoveFence, removeBlocked ? L.T("DeskHaven entfernen (gesperrt)") : Config.IsWidget ? L.T("Widget entfernen…") : L.T("DeskHaven entfernen…"), Enabled: !removeBlocked),
        });
        if (Config.IsWidget)
        {
            // a widget has no folder, icons or sort order
            custom.RemoveAll(m => ReferenceEquals(m.Sub, iconSub) || ReferenceEquals(m.Sub, sortSub) ||
                                  m.Id is CmdChangeFolder or CmdOpenFolder or CmdRefresh or CmdCoverView or CmdOnlineCovers);
            if (Config.Widget == "Calendar")
                custom.InsertRange(0, new[] { new MenuEntry(CmdCalendarSetup, L.T("Kalender einrichten…")), new MenuEntry(CmdRefresh, L.T("Aktualisieren")), MenuEntry.Separator });
        }

        void Run(int id)
        {
            if (id >= CmdOpacityBase && id <= CmdOpacityBase + 100) { Config.Opacity = id - CmdOpacityBase; LookChanged(); return; }
            if (id >= CmdStyleBase && id < CmdStyleBase + FenceLook.Styles.Length) { Config.Style = FenceLook.Styles[id - CmdStyleBase].Id; LookChanged(); return; }
            if (id >= CmdColorBase && id < CmdColorBase + FenceLook.Palette.Length) { Config.Color = FenceLook.Palette[id - CmdColorBase].Hex; LookChanged(); return; }
            if (id >= CmdIconBase && id < CmdSortBase) { Config.IconSize = id - CmdIconBase; LookChanged(); return; }
            if (id >= CmdSortBase && id < CmdSortBase + SortModes.Length)
            {
                Tab.SortBy = SortModes[id - CmdSortBase].Id;
                Refresh();
                _manager.SaveSoon();
                return;
            }

            switch (id)
            {
                case CmdCollapse: ToggleCollapsed(); break;
                case CmdLock: SetLocked(!Config.Locked); break;
                case CmdGridEditor: _manager.OpenGridEditor(); break;
                case CmdLinkToggle: LinkButton_Click(this, new RoutedEventArgs()); break;
                case CmdEdgeDock:
                    Config.NoEdgeDock = !Config.NoEdgeDock;
                    if (Config.NoEdgeDock) Undock();
                    else UpdateDock();
                    _manager.SaveSoon();
                    break;
                case CmdStyleDefault: Config.Style = null; LookChanged(); break;
                case CmdColorDefault: Config.Color = null; LookChanged(); break;
                case CmdOpacityDefault: Config.Opacity = null; LookChanged(); break;
                case CmdIconDefault: Config.IconSize = null; LookChanged(); break;
                case CmdLabels: Config.ShowLabels = !EffLabels; LookChanged(); break;
                case CmdTitleDefault: Config.TitleBottom = null; LookChanged(); break;
                case CmdTitleTop: Config.TitleBottom = false; LookChanged(); break;
                case CmdTitleBottom: Config.TitleBottom = true; LookChanged(); break;
                case CmdCustomColor: PickCustomColor(); break;
                case CmdRenameFence: BeginTitleEdit(); break;
                case CmdDetachTab: _manager.DetachTab(this, Config.ActiveTab); break;
                case CmdChangeFolder: ChangeFolder(); break;
                case CmdOpenFolder:
                    var folder = !Config.IsWidget && Directory.Exists(Folder) ? Folder : null;
                    if (folder != null)
                        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
                    break;
                case CmdRefresh:
                    if (Config.Widget == "Calendar") _ = Agenda.CalendarService.RefreshAsync();
                    else Refresh();
                    break;
                case CmdNewFence: _manager.CreateFence(null); break;
                case CmdNewMedia: _manager.CreateWidget("Media"); break;
                case CmdNewCalendar: _manager.CreateWidget("Calendar"); break;
                case CmdNewInbox: _manager.CreateWidget("Inbox"); break;
                case CmdNewClock: _manager.CreateWidget("Clock"); break;
                case CmdNewNote: _manager.CreateWidget("Note"); break;
                case CmdNewSystem: _manager.CreateWidget("System"); break;
                case CmdCoverView:
                    Config.CoverView = !Config.CoverView;
                    _items.Clear();
                    LookChanged();
                    break;
                case CmdLookPanel: LookWindow.Open(this, _manager); break;
                case CmdSeconds: TargetConfig.ClockSeconds = !TargetConfig.ClockSeconds; ClockChanged(); break;
                case CmdConverter: TargetConfig.ClockConverter = !TargetConfig.ClockConverter; ClockChanged(); break;
                case int z when z >= CmdZoneBase && z < CmdZoneBase + Zones.All.Length:
                    var zone = Zones.All[z - CmdZoneBase].Key;
                    if (TargetConfig.ClockZones.RemoveAll(k => Zones.KeyOf(k) == zone) == 0) TargetConfig.ClockZones.Add(zone);
                    ClockChanged();
                    break;
                case int v when v >= CmdClockLayout && v < CmdClockLayout + ClockView.Layouts.Length:
                    TargetConfig.ClockLayout = ClockView.Layouts[v - CmdClockLayout].Id; ClockChanged(); break;
                case int v when v >= CmdClockWeight && v < CmdClockWeight + ClockView.Weights.Length:
                    TargetConfig.ClockWeight = ClockView.Weights[v - CmdClockWeight].Id; ClockChanged(); break;
                case int v when v >= CmdClockFont && v < CmdClockFont + ClockView.Fonts.Length:
                    TargetConfig.ClockFont = ClockView.Fonts[v - CmdClockFont].Id; ClockChanged(); break;
                case int v when v >= CmdClockAccent && v < CmdClockAccent + ClockView.Accents.Length:
                    TargetConfig.ClockAccent = ClockView.Accents[v - CmdClockAccent].Id; ClockChanged(); break;
                case CmdNoDate: TargetConfig.ClockNoDate = !TargetConfig.ClockNoDate; ClockChanged(); break;
                case Cmd12h: TargetConfig.Clock12h = !TargetConfig.Clock12h; ClockChanged(); break;
                case CmdEditCountdown: (TargetView as CountdownView)?.Edit(); break;
                case CmdNewCountdown: _manager.CreateWidget("Countdown"); break;
                case int v when v >= CmdBlockBase && v < CmdBlockBase + blockIds.Count:
                    var block = blockIds[v - CmdBlockBase];
                    if (!TargetConfig.SystemBlocks.Remove(block)) TargetConfig.SystemBlocks.Add(block);
                    (TargetView as SystemView)?.Build();
                    _manager.SaveSoon();
                    break;
                case int v when v >= CmdBarBase && v < CmdBarBase + SystemView.Bars.Length:
                    TargetConfig.BarStyle = SystemView.Bars[v - CmdBarBase].Id;
                    SectionChanged();
                    break;
                case CmdArrangeBlocks: (TargetView as SystemView)?.StartArranging(); break;
                case CmdGetHwInfo:
                    Process.Start(new ProcessStartInfo("https://www.hwinfo.com/download/") { UseShellExecute = true });
                    break;
                case CmdNewMixer: _manager.CreateWidget("Mixer"); break;
                case CmdNewDevices: _manager.CreateWidget("Devices"); break;
                case CmdNewBrightness: _manager.CreateWidget("Brightness"); break;
                case CmdMixerBrightness:
                    TargetConfig.MixerBrightness = !TargetConfig.MixerBrightness;
                    (TargetView as MixerView)?.Rebuild();
                    _manager.SaveSoon();
                    break;
                case CmdMixerLying:
                case CmdMixerUpright:
                    TargetConfig.MixerUpright = id == CmdMixerUpright;
                    (TargetView as MixerView)?.Rebuild();
                    _manager.SaveSoon();
                    break;
                case CmdNewCombo: _manager.CreateWidget("Combo"); break;
                case int v when v >= CmdSectionBase && v < CmdSectionBase + ComboView.Kinds.Length:
                    AddSection(ComboView.Kinds[v - CmdSectionBase].Id);
                    break;
                case CmdRemoveSection:
                    if (_section is { } gone) (WidgetHost.Content as ComboView)?.Remove(gone.Config);
                    break;
                case CmdSideBySide:
                case CmdStacked:
                    Config.SectionsStacked = id == CmdStacked;
                    (WidgetHost.Content as ComboView)?.Build();
                    _manager.SaveSoon();
                    break;
                case CmdSectionFolder:
                    if (_section is { } folderSection) (WidgetHost.Content as ComboView)?.ChangeFolder(folderSection.Config);
                    break;
                case CmdFpsSetup: _ = Fps.SetupAsync(); break;
                case int v when v >= CmdPlayerBase && v < CmdPlayerBase + playerActions.Count:
                    playerActions[v - CmdPlayerBase](TargetConfig);
                    SectionChanged();
                    break;
                case CmdNewSubHaven: NewSubHaven(); break;
                case CmdOpenInside:
                    Config.OpenInside = !Config.OpenInside;
                    _inside.Clear();
                    _iconCache.Clear();
                    ShowFolder();
                    _manager.SaveSoon();
                    break;
                case CmdOnlineCovers:
                    Config.OnlineCovers = !Config.OnlineCovers;
                    Refresh();
                    _manager.SaveSoon();
                    break;
                case int v when v >= CmdChannelBase && v < CmdChannelBase + ChannelPalette.Length:
                    SetChannelColor(ChannelPalette[v - CmdChannelBase].Hex);
                    break;
                case CmdChannelReset: SetChannelColor(null); break;
                case CmdChannelCustom:
                {
                    using var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true };
                    if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
                        SetChannelColor(FenceLook.ToHex(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B)));
                    break;
                }
                case CmdTitleAlways: Config.TitleMode = ""; LookChanged(); break;
                case CmdTitleHover: Config.TitleMode = "Hover"; LookChanged(); break;
                case CmdTitleNone: Config.TitleMode = "Hidden"; LookChanged(); break;
                case CmdAlignLeft: Config.Align = ""; LookChanged(); break;
                case CmdAlignCenter: Config.Align = "Center"; LookChanged(); break;
                case CmdAlignRight: Config.Align = "Right"; LookChanged(); break;
                case CmdAddTab: _manager.AddTab(this); break;
                case CmdRemoveTab: ConfirmRemoveTab(); break;
                case CmdCalendarSetup: Agenda.CalendarSetup.Open(); break;
                case CmdSettings: _manager.OpenSettings(); break;
                case CmdRemoveFence: ConfirmRemove(); break;
            }
        }
        return (custom, Run);
    }

    // ------------------------------------------------------------------ setup window

    /// <summary>The section of a combo haven the setup window was opened for.</summary>
    internal FenceConfig? SetupSection => _section?.Config;

    /// <summary>
    /// The settings out of the menu, sorted for the setup window: extra look choices, content of the haven,
    /// and the options of the widget (or combo section) it was opened for.
    /// </summary>
    internal (List<MenuEntry> Look, List<MenuEntry> Content, List<MenuEntry> Widget, Action<int> Run) SetupEntries(FenceConfig? section)
    {
        _section = (WidgetHost.Content as ComboView)?.Part(section);
        _channel = null;
        var (all, run) = BuildMenu();
        var look = new List<MenuEntry>();
        var content = new List<MenuEntry>();
        var widget = new List<MenuEntry>();
        foreach (var m in all)
        {
            if (m.Id == 0 && m.Sub == null) continue; // separators
            var first = m.Sub?.FirstOrDefault(s => s.Id != 0)?.Id ?? 0;
            if (first == CmdTitleDefault)
                look.Add(m with { Sub = m.Sub!.Where(s => s.Id is CmdTitleAlways or CmdTitleHover or CmdTitleNone).ToList() });
            else if (first == CmdAlignLeft) look.Add(m);
            else if (first == CmdSortBase || m.Id is CmdCoverView or CmdOnlineCovers or CmdOpenInside or CmdChangeFolder or CmdCalendarSetup
                     or CmdRefresh or CmdNewSubHaven
                     || (m.Id == CmdEdgeDock && m.Enabled))
                content.Add(m);
            else if (first is CmdStyleDefault or CmdColorDefault or CmdOpacityDefault or CmdIconDefault or CmdNewInbox) continue;
            else if (m.Id is CmdCollapse or CmdEdgeDock or CmdLock or CmdGridEditor or CmdLinkToggle or CmdLookPanel or CmdRenameFence
                     or CmdAddTab or CmdDetachTab or CmdRemoveTab or CmdOpenFolder or CmdRemoveSection
                     or CmdNewFence or CmdNewMedia or CmdNewCalendar or CmdSettings or CmdRemoveFence) continue;
            else widget.Add(m);
        }
        // the player parts of a whole media haven already are on the look page
        if (section == null && Config.Widget == "Media") widget.RemoveAll(m => m.Sub != null);
        return (look, content, widget, run);
    }

    /// <summary>Commands that go on on the haven itself, where the setup window would be in the way.</summary>
    internal static bool ClosesSetup(int id) => id == CmdArrangeBlocks;

    /// <summary>Checked entries that are a plain on/off switch.</summary>
    internal static bool IsSwitch(int id) =>
        id is CmdSeconds or CmdConverter or CmdNoDate or Cmd12h or CmdCoverView or CmdOnlineCovers or CmdOpenInside or CmdEdgeDock or CmdMixerBrightness;

    void ClockChanged()
    {
        (TargetView as ClockView)?.Build();
        _manager.SaveSoon();
    }

    internal void LookChanged()
    {
        ApplyAppearance();
        (WidgetHost.Content as ComboView)?.Restyle();
        (WidgetHost.Content as MediaView)?.Restyle();
        (TargetView as SystemView)?.Build();
        (WidgetHost.Content as MixerView)?.Rebuild();
        _manager.SaveSoon();
    }

    void PickCustomColor()
    {
        var c = EffColor;
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            AnyColor = true,
            Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B),
        };
        if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
        Config.Color = FenceLook.ToHex(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
        LookChanged();
    }

    /// <summary>A new tab with its own folder; the name can be typed right away.</summary>
    internal void ShowNewTab()
    {
        SwitchTab(Config.Tabs.Count - 1);
        BeginTitleEdit();
    }

    void ConfirmRemoveTab()
    {
        if (MessageBox.Show(this,
                L.F("Tab „{0}“ entfernen?\n\nEs wird nichts gelöscht. Wiederherstellen kannst du ihn über das DeskHaven-Symbol in der Taskleiste → „Entfernte DeskHavens wiederherstellen“.", Tab.Title),
                "DeskHaven", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            _manager.RemoveTab(this, Config.ActiveTab);
    }

    void ConfirmRemove()
    {
        if (Config.IsWidget)
        {
            if (MessageBox.Show(this, L.F("Widget „{0}“ entfernen?\n\nWiederherstellen kannst du es über das DeskHaven-Symbol in der Taskleiste.", DisplayTitle),
                    "DeskHaven", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
                _manager.RemoveFence(this);
            return;
        }
        bool managed = Config.Tabs.Any(t => _manager.IsManaged(t.Folder));
        string where = managed
            ? L.T("Der Ordner wird in DeskHaven\\.entfernt geparkt.")
            : L.T("Der Ordner bleibt, wo er ist.");
        if (MessageBox.Show(this,
                L.F("DeskHaven „{0}“ entfernen?\n\nEs wird nichts gelöscht. {1}\nWiederherstellen kannst du es über das DeskHaven-Symbol in der Taskleiste → „Entfernte DeskHavens wiederherstellen“.", DisplayTitle, where),
                "DeskHaven", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            _manager.RemoveFence(this);
    }

    void ChangeFolder()
    {
        var dlg = new OpenFolderDialog { Title = L.T("Ordner für dieses DeskHaven wählen") };
        if (Directory.Exists(Tab.Folder)) dlg.InitialDirectory = Tab.Folder;
        if (dlg.ShowDialog(this) != true) return;
        Tab.Folder = dlg.FolderName;
        _inside.Clear(); // sub-havens belonged to the old folder
        OnTabsChanged();
        _manager.SaveSoon();
    }

    // ------------------------------------------------------------------ inline rename (items)

    void BeginRename(FenceItem it)
    {
        foreach (var i in _items) i.IsEditing = false;
        it.IsEditing = true;
    }

    void RenameBox_IsVisibleChanged(object sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox tb || tb.DataContext is not FenceItem it || !tb.IsVisible) return;
        tb.Text = it.FileName;
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            Activate();
            Keyboard.Focus(tb);
            int len = it.IsDirectory ? tb.Text.Length : Path.GetFileNameWithoutExtension(tb.Text).Length;
            tb.Select(0, len);
        });
    }

    void RenameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (sender is not TextBox tb || tb.DataContext is not FenceItem it) return;
        if (e.Key == Key.Enter)
        {
            CommitRename(tb, it);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            it.IsEditing = false;
            Items.Focus();
            e.Handled = true;
        }
    }

    void RenameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (sender is TextBox tb && tb.DataContext is FenceItem { IsEditing: true } it) CommitRename(tb, it);
    }

    void CommitRename(TextBox tb, FenceItem it)
    {
        it.IsEditing = false;
        var name = tb.Text.Trim();
        if (name.Length == 0 || name == it.FileName) return;
        if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            MessageBox.Show(this, L.T("Ein Dateiname darf keines dieser Zeichen enthalten:\n\\ / : * ? \" < > |"), "DeskHaven",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        FileOps.Rename(_hwnd, it.Path, Path.Combine(Path.GetDirectoryName(it.Path)!, name));
        RefreshSoon();
    }

    // ------------------------------------------------------------------ inline rename (fence / tab title)

    void BeginTitleEdit()
    {
        TitleEdit.Text = Tab.Title;
        TitleEdit.Visibility = Visibility.Visible;
        PlaceTitle();
        UpdateTitle();
        Dispatcher.BeginInvoke(DispatcherPriority.Input, () =>
        {
            Activate();
            Keyboard.Focus(TitleEdit);
            TitleEdit.SelectAll();
        });
    }

    void EndTitleEdit(bool commit)
    {
        if (TitleEdit.Visibility != Visibility.Visible) return;
        TitleEdit.Visibility = Visibility.Collapsed;
        var title = TitleEdit.Text.Trim();
        if (commit && title.Length > 0 && title != Tab.Title)
        {
            var old = Tab.Title;
            Tab.Title = title;
            // Fences in the DeskHaven folder keep their folder name in sync with the title.
            if (_manager.RenameTabFolder(Tab, old)) OnTabsChanged();
            _manager.SaveSoon();
        }
        PlaceTitle();
        UpdateTitle();
    }

    void TitleEdit_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) { EndTitleEdit(true); e.Handled = true; }
        else if (e.Key == Key.Escape) { EndTitleEdit(false); e.Handled = true; }
    }

    void TitleEdit_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => EndTitleEdit(true);

    // ------------------------------------------------------------------ drop target

    DragDropEffects ComputeDrop(DragEventArgs e, out string[] src, out string target)
    {
        src = Array.Empty<string>();
        target = !Config.IsWidget && Config.Tabs.Count > 0 ? Folder : "";
        if (!Directory.Exists(target) || !e.Data.GetDataPresent(DataFormats.FileDrop)) return DragDropEffects.None;
        src = e.Data.GetData(DataFormats.FileDrop) as string[] ?? Array.Empty<string>();
        if (src.Length == 0) return DragDropEffects.None;

        // Dropping onto a folder inside the fence moves into that folder.
        var over = ItemFromSource(e.OriginalSource);
        var dragged = src;
        if (over is { IsDirectory: true } && !dragged.Any(p => FileOps.PathsEqual(p, over.Path)))
            target = over.Path;

        var t = target;
        if (dragged.All(p => FileOps.PathsEqual(Path.GetDirectoryName(p), t))) return DragDropEffects.None; // already here
        if (dragged.Any(p => FileOps.IsSameOrInside(t, p))) return DragDropEffects.None;                     // folder into itself

        bool ctrl = (e.KeyStates & DragDropKeyStates.ControlKey) != 0;
        bool shift = (e.KeyStates & DragDropKeyStates.ShiftKey) != 0;
        DragDropEffects want;
        if (ctrl && !shift) want = DragDropEffects.Copy;
        else if (shift && !ctrl) want = DragDropEffects.Move;
        else
        {
            // Explorer rule: same drive = move, other drive = copy.
            bool sameDrive = string.Equals(Path.GetPathRoot(dragged[0]), Path.GetPathRoot(t), StringComparison.OrdinalIgnoreCase);
            want = sameDrive ? DragDropEffects.Move : DragDropEffects.Copy;
        }
        if ((e.AllowedEffects & want) == 0)
            want = (e.AllowedEffects & DragDropEffects.Copy) != 0 ? DragDropEffects.Copy
                 : (e.AllowedEffects & DragDropEffects.Move) != 0 ? DragDropEffects.Move
                 : DragDropEffects.None;
        return want;
    }

    void Root_DragOver(object sender, DragEventArgs e)
    {
        // Files dragged over a rolled-up fence open it, so they can be dropped inside.
        _collapseTimer.Stop();
        if (CollapseMode && _shownCollapsed) SetShownCollapsed(false);
        e.Effects = ComputeDrop(e, out _, out _);
        Root.BorderBrush = e.Effects == DragDropEffects.None ? _normalBorder : DropBorder;
        e.Handled = true;
    }

    void Root_DragLeave(object sender, DragEventArgs e)
    {
        Root.BorderBrush = _normalBorder;
        ScheduleCollapse();
    }

    void Root_Drop(object sender, DragEventArgs e)
    {
        Root.BorderBrush = _normalBorder;
        ScheduleCollapse();
        var effect = ComputeDrop(e, out var src, out var target);
        // For a move we do the work ourselves ("optimized move"), so the source must not delete anything.
        e.Effects = effect == DragDropEffects.Move ? DragDropEffects.None : effect;
        e.Handled = true;
        if (effect == DragDropEffects.None) return;

        // Run after the drop returns so the drag source (e.g. Explorer) is not blocked.
        Dispatcher.BeginInvoke(() =>
        {
            if (effect == DragDropEffects.Move) FileOps.Move(_hwnd, src, target);
            else FileOps.Copy(_hwnd, src, target);
            RefreshSoon();
        });
    }

    // ------------------------------------------------------------------ helpers

    static Brush Frozen(Brush b)
    {
        b.Freeze();
        return b;
    }

    static DropShadowEffect MakeShadow()
    {
        var e = new DropShadowEffect { ShadowDepth = 0, BlurRadius = 5, Opacity = 0.75, Color = Colors.Black };
        e.Freeze();
        return e;
    }
}
