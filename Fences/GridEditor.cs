using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Native;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Fences;

/// <summary>
/// The edit mode: shows the grid on every screen and a small panel to set it up.
/// While it is open, havens and widgets hop from cell to cell when moved or resized.
/// </summary>
internal sealed class GridEditor : Window
{
    readonly FenceManager _manager;
    readonly Dictionary<FenceWindow, (RECT Rect, int Height)> _before;
    readonly Button _undo;
    bool _aligned;

    GlobalSettings S => _manager.Settings;

    public GridEditor(FenceManager manager)
    {
        _manager = manager;
        _before = manager.Placements();

        Title = L.T("Bearbeitungsmodus");
        Width = 330;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        ShowInTaskbar = false;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
        Foreground = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xED));
        var wa = SystemParameters.WorkArea;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = wa.Left + (wa.Width - Width) / 2;
        Top = wa.Top + 24;

        var panel = new StackPanel { Margin = new Thickness(16, 12, 16, 14) };
        panel.Children.Add(Hint(L.T("Ziehe Havens und Widgets: Sie springen von Zelle zu Zelle. Ziehst du am Rand, wächst oder schrumpft ein Haven um ganze Zellen.")));

        panel.Children.Add(Slider(L.T("Zellengröße"), GridSnap.MinSize, GridSnap.MaxSize, 4, GridSnap.Size(S), v => S.GridSize = v));
        panel.Children.Add(Slider(L.T("Abstand zwischen Havens"), 0, GridSnap.MaxGap, 2, GridSnap.Gap(S), v => S.GridGap = v));

        var keep = new CheckBox
        {
            Content = L.T("Auch nach dem Bearbeiten am Raster einrasten"), IsChecked = S.SnapToGrid,
            Foreground = Foreground, Margin = new Thickness(0, 12, 0, 0),
        };
        keep.Click += (_, _) => { S.SnapToGrid = keep.IsChecked == true; _manager.SaveSoon(); };
        panel.Children.Add(keep);

        var align = PanelButton(L.T("Alle ans Raster ausrichten"), () =>
        {
            _manager.AlignAllToGrid();
            _aligned = true;
            _undo!.IsEnabled = true;
        });
        align.Margin = new Thickness(0, 14, 0, 0);
        panel.Children.Add(align);
        panel.Children.Add(Hint(L.T("Gesperrte und eingeklappte Havens am Bildschirmrand bleiben, wo sie sind.")));

        _undo = PanelButton(L.T("Anordnung von vorher wiederherstellen"), () =>
        {
            _manager.RestorePlacements(_before);
            _aligned = false;
        });
        _undo.IsEnabled = false;
        _undo.Margin = new Thickness(0, 10, 0, 0);
        panel.Children.Add(_undo);

        var done = PanelButton(L.T("Fertig"), Close);
        done.IsDefault = true;
        done.HorizontalAlignment = HorizontalAlignment.Right;
        done.Margin = new Thickness(0, 16, 0, 0);
        done.MinWidth = 90;
        panel.Children.Add(done);

        Content = panel;
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) Close(); };
        Loaded += (_, _) => ShowOverlays();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += DisplayChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= DisplayChanged;
        CloseOverlays();
        _manager.SaveSoon();
        base.OnClosed(e);
    }

    void DisplayChanged(object? sender, EventArgs e) =>
        Dispatcher.BeginInvoke(() => { CloseOverlays(); ShowOverlays(); });

    GridOverlay? _overlay;

    void ShowOverlays()
    {
        _overlay = new GridOverlay(S);
        // however it closes (also when the app quits): the havens go back to the desktop first
        _overlay.Closing += (_, _) => _manager.OwnHavens(IntPtr.Zero);
        _overlay.Show();
        _manager.OwnHavens(_overlay.Handle);
        _overlay.ToBottom(); // the havens, owned by it, come along above it
    }

    void CloseOverlays()
    {
        if (_overlay == null) return;
        _manager.OwnHavens(IntPtr.Zero); // first: closing an owner would close the havens with it
        _overlay.Close();
        _overlay = null;
    }

    void GridChanged()
    {
        _overlay?.Redraw();
        if (_aligned) _manager.AlignAllToGrid(); // once aligned, everything follows the grid live
        _manager.SaveSoon();
    }

    // ------------------------------------------------------------------ panel parts

    FrameworkElement Slider(string label, int min, int max, int step, int value, Action<int> set)
    {
        var head = new DockPanel { Margin = new Thickness(0, 12, 0, 2) };
        var number = new TextBlock { Text = value.ToString(), Opacity = 0.75 };
        DockPanel.SetDock(number, Dock.Right);
        head.Children.Add(number);
        head.Children.Add(new TextBlock { Text = label, FontWeight = FontWeights.SemiBold });

        var slider = new Slider
        {
            Style = DeskHaven.Extras.PanelSlider.Style,
            Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true,
            SmallChange = step, LargeChange = step * 4,
        };
        slider.ValueChanged += (_, _) =>
        {
            int v = (int)Math.Round(slider.Value);
            number.Text = v.ToString();
            set(v);
            GridChanged();
        };
        var box = new StackPanel();
        box.Children.Add(head);
        box.Children.Add(slider);
        return box;
    }

    TextBlock Hint(string text) => new()
    {
        Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.7, FontSize = 12, Margin = new Thickness(0, 4, 0, 0),
    };

    static Button PanelButton(string text, Action click)
    {
        var b = new Button { Content = text, Padding = new Thickness(12, 5, 12, 5), HorizontalAlignment = HorizontalAlignment.Stretch };
        b.Click += (_, _) => click();
        return b;
    }
}

/// <summary>
/// The visible grid: one click-through window over all screens on the desktop layer. It exists only
/// while the edit mode is open. Each screen gets its own cells, measured from its work area.
/// </summary>
internal sealed class GridOverlay : Window
{
    const long WS_EX_TRANSPARENT = 0x20, WS_EX_LAYERED = 0x80000, WS_EX_NOACTIVATE = 0x08000000;
    const int WM_DPICHANGED = 0x02E0;

    readonly RECT _area;
    readonly GridCanvas _canvas;
    IntPtr _hwnd;

    public IntPtr Handle => _hwnd;

    public GridOverlay(GlobalSettings settings)
    {
        var screens = System.Windows.Forms.Screen.AllScreens;
        _area = new RECT
        {
            Left = screens.Min(s => s.Bounds.Left), Top = screens.Min(s => s.Bounds.Top),
            Right = screens.Max(s => s.Bounds.Right), Bottom = screens.Max(s => s.Bounds.Bottom),
        };
        var works = screens.Select(s =>
        {
            var wa = s.WorkingArea;
            double scale = DesktopLayer.ScaleAt(new POINT { X = wa.Left + wa.Width / 2, Y = wa.Top + wa.Height / 2 }, out _);
            return (new RECT { Left = wa.Left - _area.Left, Top = wa.Top - _area.Top, Right = wa.Right - _area.Left, Bottom = wa.Bottom - _area.Top }, scale);
        }).ToList();

        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        ResizeMode = ResizeMode.NoResize;
        Focusable = false;
        IsHitTestVisible = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; // placed in pixels once the handle exists
        Top = -32000;
        Width = 10;
        Height = 10;
        Content = _canvas = new GridCanvas(settings, works);
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        _hwnd = new WindowInteropHelper(this).Handle;
        DesktopLayer.Attach(_hwnd); // owned by the desktop: Win+D leaves it alone
        long ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
        SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TRANSPARENT | WS_EX_LAYERED | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        Place();
    }

    void Place() =>
        SetWindowPos(_hwnd, HWND_BOTTOM, _area.Left, _area.Top, _area.Right - _area.Left, _area.Bottom - _area.Top, SWP_NOACTIVATE);

    IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_WINDOWPOSCHANGING) DesktopLayer.EnforceBottom(lParam);
        // Moving onto a screen with other scaling makes WPF pick a new size: put it back over everything.
        else if (msg == WM_DPICHANGED) Dispatcher.BeginInvoke(() => { Place(); _canvas.InvalidateVisual(); }, DispatcherPriority.Background);
        return IntPtr.Zero;
    }

    public void ToBottom()
    {
        if (_hwnd != IntPtr.Zero)
            SetWindowPos(_hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
    }

    public void Redraw() => _canvas.InvalidateVisual();
}

/// <summary>Draws the cells as faint rounded slots, exactly where havens land, screen by screen.</summary>
internal sealed class GridCanvas : FrameworkElement
{
    // Light on purpose: the wallpaper stays visible, the slots only hint at the places.
    static readonly Brush Dim = Frozen(new SolidColorBrush(Color.FromArgb(0x12, 0, 0, 0)));
    static readonly Brush Fill = Frozen(new SolidColorBrush(Color.FromArgb(0x08, 0xFF, 0xFF, 0xFF)));
    static readonly Brush Line = Frozen(new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)));

    readonly GlobalSettings _settings;
    readonly List<(RECT Work, double Scale)> _screens;

    /// <param name="screens">Work areas in pixels, relative to the window, with their scaling.</param>
    public GridCanvas(GlobalSettings settings, List<(RECT Work, double Scale)> screens)
    {
        _settings = settings;
        _screens = screens;
    }

    static Brush Frozen(Brush b) { b.Freeze(); return b; }

    protected override void OnRender(DrawingContext dc)
    {
        double own = VisualTreeHelper.GetDpi(this).DpiScaleX; // pixels per DIP of this window
        double px = 1 / own;
        var pen = new Pen(Line, px);
        pen.Freeze();
        int size = GridSnap.Size(_settings), gapDip = GridSnap.Gap(_settings);

        foreach (var (work, scale) in _screens)
        {
            // everything in this screen's pixels, then into this window's units
            double cell = size * scale, gap = gapDip * scale;
            double side = Math.Max(1, cell - gap);
            double radius = gap > 0 ? Math.Min(6 * scale, side * 0.18) : 0; // small: a big radius on a small slot looks like an oval
            var area = new Rect(work.Left / own, work.Top / own, (work.Right - work.Left) / own, (work.Bottom - work.Top) / own);
            dc.DrawRectangle(Dim, null, area);

            var geo = new StreamGeometry();
            using (var g = geo.Open())
            {
                for (double y = work.Top; y + cell <= work.Bottom + gap / 2 + 0.5; y += cell)
                    for (double x = work.Left; x + cell <= work.Right + gap / 2 + 0.5; x += cell)
                    {
                        // the same rounding as GridSnap, so the slots sit exactly where havens land
                        double l = Math.Round(x + gap / 2), t = Math.Round(y + gap / 2);
                        double r = Math.Round(x + cell - gap / 2), b = Math.Round(y + cell - gap / 2);
                        AddSlot(g, new Rect((l + 0.5) / own, (t + 0.5) / own, Math.Max(px, (r - l - 1) / own), Math.Max(px, (b - t - 1) / own)), radius / own);
                    }
            }
            geo.Freeze();
            dc.DrawGeometry(Fill, pen, geo);
        }
    }

    static void AddSlot(StreamGeometryContext g, Rect r, double radius)
    {
        if (radius <= 0)
        {
            g.BeginFigure(r.TopLeft, true, true);
            g.PolyLineTo(new[] { r.TopRight, r.BottomRight, r.BottomLeft }, true, false);
            return;
        }
        var arc = new Size(radius, radius);
        g.BeginFigure(new Point(r.Left + radius, r.Top), true, true);
        g.LineTo(new Point(r.Right - radius, r.Top), true, false);
        g.ArcTo(new Point(r.Right, r.Top + radius), arc, 0, false, SweepDirection.Clockwise, true, false);
        g.LineTo(new Point(r.Right, r.Bottom - radius), true, false);
        g.ArcTo(new Point(r.Right - radius, r.Bottom), arc, 0, false, SweepDirection.Clockwise, true, false);
        g.LineTo(new Point(r.Left + radius, r.Bottom), true, false);
        g.ArcTo(new Point(r.Left, r.Bottom - radius), arc, 0, false, SweepDirection.Clockwise, true, false);
        g.LineTo(new Point(r.Left, r.Top + radius), true, false);
        g.ArcTo(new Point(r.Left + radius, r.Top), arc, 0, false, SweepDirection.Clockwise, true, false);
    }
}
