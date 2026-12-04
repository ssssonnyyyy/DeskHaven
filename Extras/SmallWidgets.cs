using System;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

internal static class WidgetUi
{
    public static TextBlock Text(double size, double opacity, FontWeight? weight = null)
    {
        var t = new TextBlock { FontSize = size, Opacity = opacity, FontWeight = weight ?? FontWeights.Normal, TextTrimming = TextTrimming.CharacterEllipsis };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        return t;
    }

    /// <summary>
    /// Numbers that change every second keep one width: equal-width digits where the font has them,
    /// and room for the widest digits, so a clock in a Viewbox does not grow and shrink.
    /// </summary>
    public static void SteadyDigits(TextBlock t, int digits)
    {
        System.Windows.Documents.Typography.SetNumeralAlignment(t, FontNumeralAlignment.Tabular);
        var face = new Typeface(t.FontFamily, t.FontStyle, t.FontWeight, t.FontStretch);
        double widest = 0;
        for (char c = '0'; c <= '9'; c++)
            widest = Math.Max(widest, new FormattedText(c.ToString(), CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                face, t.FontSize, Brushes.White, 1.0).WidthIncludingTrailingWhitespace);
        t.MinWidth = Math.Ceiling(widest * digits);
        t.TextAlignment = TextAlignment.Center;
    }

    /// <summary>A text field drawn like the haven, not as a white Windows box.</summary>
    public static TextBox Input(string text, double width)
    {
        var box = new TextBox { Text = text, Width = width, VerticalContentAlignment = VerticalAlignment.Center };
        box.SetResourceReference(FrameworkElement.StyleProperty, "HavenInput");
        return box;
    }

    /// <summary>A drop-down list drawn like the haven.</summary>
    public static ComboBox Choice()
    {
        var box = new ComboBox { Margin = new Thickness(5, 0, 0, 0), MinWidth = 74 };
        box.SetResourceReference(FrameworkElement.StyleProperty, "HavenChoice");
        return box;
    }

    /// <summary>Runs only while the widget is on screen.</summary>
    public static DispatcherTimer Ticker(FrameworkElement owner, TimeSpan every, Action tick)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = every };
        timer.Tick += (_, _) => tick();
        owner.IsVisibleChanged += (_, _) => { if (owner.IsVisible) { tick(); timer.Start(); } else timer.Stop(); };
        return timer;
    }
}

internal sealed class NoteView : Grid, IDisposable
{
    public NoteView(FenceConfig config, Action changed)
    {
        Margin = new Thickness(8, 4, 8, 8);
        var box = new TextBox
        {
            Text = config.Note ?? "", AcceptsReturn = true, AcceptsTab = true, TextWrapping = TextWrapping.Wrap,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), FontSize = 13,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        box.SetResourceReference(Control.ForegroundProperty, "TextBrush");
        box.SetResourceReference(System.Windows.Controls.Primitives.TextBoxBase.CaretBrushProperty, "TextBrush");
        box.TextChanged += (_, _) => { config.Note = box.Text; changed(); };
        Children.Add(box);
    }

    public void Dispose() { }
}

/// <summary>
/// A system overview put together from single blocks. Everything is read without driver and admin rights;
/// the processor temperature comes from HWiNFO if the user shares it there.
/// </summary>
internal sealed class SystemView : ScrollViewer, IDisposable
{
    public static readonly (string Id, string Name)[] Blocks =
    {
        ("cpu", "Prozessor"), ("ram", "Arbeitsspeicher"), ("gpu", "Grafikkarte"), ("gputemp", "GPU-Temperatur"),
        ("cputemp", "CPU-Temperatur (HWiNFO)"), ("fps", "FPS (PresentMon)"), ("net", "Netzwerk"), ("uptime", "Laufzeit"),
    };

    public static readonly (string Id, string Name)[] Bars =
        { ("", "Wie das Design"), ("Thick", "Breit"), ("Segments", "Segmente"), ("Line", "Feine Linie"), ("Ring", "Ringe") };

    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    const double GB = 1024.0 * 1024 * 1024;

    readonly FenceConfig _config;
    readonly List<(string Id, Meter Meter)> _meters = new();
    readonly DispatcherTimer _timer;
    long _idle, _total;

    // Arranging: the values can be dragged into a new order.
    bool _arranging;
    Panel? _panel;
    readonly Dictionary<FrameworkElement, string> _ids = new();
    FrameworkElement? _dragged, _swapped;

    public bool Arranging => _arranging;

    public static List<string> Drives() =>
        DriveInfo.GetDrives().Where(d => d.DriveType is DriveType.Fixed or DriveType.Removable && d.IsReady)
            .Select(d => d.Name.TrimEnd('\\')).ToList();

    public SystemView(FenceConfig config)
    {
        _config = config;
        Focusable = false;
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto;
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled;
        SetResourceReference(TemplateProperty, "HavenScrollViewer");
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(2), Update);
        Loaded += (_, _) => Build(); // only here: the design (Studio or not) is known once the view is in its window
    }

    public void Build()
    {
        _meters.Clear();
        _ids.Clear();
        bool ring = _config.BarStyle == "Ring";
        Panel panel = ring ? new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center } : new StackPanel();
        panel.Margin = new Thickness(12, 0, 14, 10);
        bool studio = TryFindResource("StudioLook") is true;
        int color = 0;
        foreach (var id in _config.SystemBlocks)
        {
            var name = id.StartsWith("drive:") ? L.F("Laufwerk {0}", id[6..]) : L.T(Blocks.FirstOrDefault(b => b.Id == id).Name ?? id);
            if (id == "cputemp") name = L.T("CPU-Temperatur");
            if (id == "fps") name = "FPS";
            bool bar = id is not ("net" or "uptime" or "fps");
            var meter = new Meter(panel, name, _config.BarStyle, bar);
            var value = (StackPanel)panel.Children[^1];
            value.Background = Brushes.Transparent;
            value.Tag = new FenceLook.ColorKey(id, name);
            if (bar) FenceLook.ColorRow(value, _config, id, studio, color++, false);
            if (studio)
            {
                // the same card behind each value as behind each mixer channel
                var box = (FrameworkElement)panel.Children[^1];
                bool round = _config.BarStyle == "Ring" && bar;
                panel.Children.RemoveAt(panel.Children.Count - 1);
                box.Margin = new Thickness(0);
                panel.Children.Add(new Border
                {
                    Child = box, CornerRadius = new CornerRadius(10), Background = new SolidColorBrush(Color.FromArgb(0x12, 0xFF, 0xFF, 0xFF)),
                    Padding = round ? new Thickness(0, 7, 0, 5) : new Thickness(10, 5, 10, 7),
                    Margin = new Thickness(0, 5, round ? 5 : 0, 0),
                });
            }
            _meters.Add((id, meter));
            var item = (FrameworkElement)panel.Children[^1];
            if (_arranging) item = ArrangeFrame(panel, item);
            _ids[item] = id;
        }
        _panel = panel;
        Content = _arranging ? ArrangeBox(panel) : panel;
        Update();
    }

    /// <summary>Lets the values be dragged into another order, in every design and bar style.</summary>
    public void StartArranging()
    {
        _arranging = true;
        Build();
    }

    void StopArranging()
    {
        _arranging = false;
        _dragged = null;
        Build();
    }

    /// <summary>A light frame around each value shows that it can be picked up.</summary>
    FrameworkElement ArrangeFrame(Panel panel, FrameworkElement item)
    {
        int at = panel.Children.IndexOf(item);
        panel.Children.RemoveAt(at);
        var frame = new Border
        {
            Child = item, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
            Background = new SolidColorBrush(Color.FromArgb(0x10, 0xFF, 0xFF, 0xFF)),
            Padding = new Thickness(3), Margin = new Thickness(0, 4, 4, 0), Cursor = Cursors.SizeAll,
        };
        panel.Children.Insert(at, frame);
        frame.PreviewMouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true; // the haven itself must not move now
            _dragged = frame;
            frame.Opacity = 0.55;
            panel.CaptureMouse(); // the panel, not the value: moving the value in the list would drop the capture
        };
        return frame;
    }

    FrameworkElement ArrangeBox(Panel panel)
    {
        panel.MouseMove += (_, e) =>
        {
            if (_dragged == null || e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(panel);
            var over = panel.Children.OfType<FrameworkElement>().FirstOrDefault(c => _ids.ContainsKey(c)
                && c.TransformToAncestor(panel).TransformBounds(new Rect(c.RenderSize)).Contains(p));
            // after a swap the mouse may still be over the value that just moved: wait until it leaves,
            // otherwise values of different widths would swap back and forth
            if (over == null || over == _dragged || over == _swapped) { if (over != _swapped) _swapped = null; return; }
            int to = panel.Children.IndexOf(over);
            panel.Children.Remove(_dragged);
            panel.Children.Insert(to, _dragged);
            _swapped = over;
        };
        panel.MouseLeftButtonUp += (_, _) => DropValue(panel);
        panel.LostMouseCapture += (_, _) => DropValue(panel);

        var done = new Button { Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(14, 3, 14, 3), HorizontalAlignment = HorizontalAlignment.Center };
        var doneText = WidgetUi.Text(12, 1);
        doneText.Text = L.T("Fertig");
        doneText.SetResourceReference(TextBlock.ForegroundProperty, "PlayForeground");
        done.Content = doneText;
        done.SetResourceReference(StyleProperty, "HavenTextButton");
        done.Click += (_, _) => StopArranging();
        var hint = WidgetUi.Text(11, 0.7);
        hint.Text = L.T("Werte an die gewünschte Stelle ziehen.");
        hint.TextWrapping = TextWrapping.Wrap;
        hint.HorizontalAlignment = HorizontalAlignment.Center;
        hint.Margin = new Thickness(12, 4, 12, 0);

        var all = new StackPanel();
        all.Children.Add(hint);
        all.Children.Add(panel);
        all.Children.Add(done);
        return all;
    }

    void DropValue(Panel panel)
    {
        if (_dragged == null) return;
        _dragged.Opacity = 1;
        _dragged = _swapped = null;
        if (panel.IsMouseCaptured) panel.ReleaseMouseCapture();
        var order = panel.Children.OfType<FrameworkElement>().Where(_ids.ContainsKey).Select(c => _ids[c]).ToList();
        if (order.SequenceEqual(_config.SystemBlocks)) return;
        _config.SystemBlocks.Clear();
        _config.SystemBlocks.AddRange(order);
        (Window.GetWindow(this) as FenceWindow)?.SaveLayoutSoon();
    }

    void Update()
    {
        if (!IsVisible) return;
        foreach (var (id, meter) in _meters)
        {
            try { Fill(id, meter); }
            catch (Exception ex) { Log.Error(ex); }
        }
    }

    void Fill(string id, Meter meter)
    {
        switch (id)
        {
            case "cpu":
                if (GetSystemTimes(out long idle, out long kernel, out long user))
                {
                    long total = kernel + user, dTotal = total - _total, dIdle = idle - _idle;
                    if (_total != 0 && dTotal > 0) meter.Set(100.0 * (dTotal - dIdle) / dTotal, $"{100.0 * (dTotal - dIdle) / dTotal:0} %");
                    else if (_total == 0) meter.Set(0, "…");
                    _total = total;
                    _idle = idle;
                }
                break;
            case "ram":
                var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
                if (GlobalMemoryStatusEx(ref m))
                    meter.Set(m.Load, $"{(m.TotalPhys - m.AvailPhys) / GB:0.0} / {m.TotalPhys / GB:0} GB");
                break;
            case "gpu":
                if (SystemStats.GpuLoad() is { } load) meter.Set(load, $"{load:0} %");
                else meter.Set(0, "–");
                break;
            case "gputemp":
                Temperature(meter, SystemStats.GpuTemperature(), L.T("Direkt nur bei NVIDIA. Für andere Grafikkarten im HWiNFO-Sensorfenster die GPU-Temperatur für „Gadget“ freigeben."));
                break;
            case "cputemp":
                Temperature(meter, SystemStats.CpuTemperature(), L.T("Dafür wird HWiNFO benötigt: im Sensorfenster die CPU-Temperatur für „Gadget“ freigeben. Rechtsklick → HWiNFO laden."));
                break;
            case "fps":
                var fps = Fps.Read();
                meter.Set(0, fps.Text);
                meter.Hint(fps.Hint);
                break;
            case "net":
                var (name, down, up) = SystemStats.Network();
                meter.Set(0, name.Length == 0 ? L.T("nicht verbunden") : $"{name}  ↓ {Rate(down)}  ↑ {Rate(up)}");
                break;
            case "uptime":
                var t = TimeSpan.FromMilliseconds(Environment.TickCount64);
                meter.Set(0, (t.Days > 0 ? L.F("{0} T ", t.Days) : "") + $"{t.Hours}:{t.Minutes:00} h");
                break;
            default:
                var d = new DriveInfo(id[6..]);
                if (d.IsReady && d.TotalSize > 0) meter.Set(100.0 * (d.TotalSize - d.AvailableFreeSpace) / d.TotalSize, L.F("{0} GB frei", (d.AvailableFreeSpace / GB).ToString("0")));
                else meter.Set(0, "–");
                break;
        }
    }

    static void Temperature(Meter meter, double? celsius, string hint)
    {
        meter.Set(celsius ?? 0, celsius is { } c ? $"{c:0} °C" : "–");
        meter.Hint(celsius == null ? hint : "");
    }

    static string Rate(double bytes) => bytes >= 1024 * 1024 ? $"{bytes / 1024 / 1024:0.0} MB/s" : $"{bytes / 1024:0} KB/s";

    public void Dispose() => _timer.Stop();
}

/// <summary>One labelled value with a bar or ring in the chosen style.</summary>
internal sealed class Meter
{
    readonly TextBlock _value;
    readonly TextBlock _hint = WidgetUi.Text(11, 0.65);
    readonly ColumnDefinition _used = new(), _free = new();
    readonly List<Border> _segments = new();
    readonly System.Windows.Shapes.Path? _arc;

    public Meter(Panel parent, string name, string style, bool bar)
    {
        var box = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        _hint.TextWrapping = TextWrapping.Wrap;
        _hint.Visibility = Visibility.Collapsed;
        var label = WidgetUi.Text(12, 1, FontWeights.SemiBold);
        label.Text = name;

        if (style == "Ring" && bar)
        {
            box.Width = 96;
            _value = WidgetUi.Text(11, 1, FontWeights.SemiBold);
            _value.HorizontalAlignment = HorizontalAlignment.Center;
            _value.VerticalAlignment = VerticalAlignment.Center;
            _value.TextWrapping = TextWrapping.Wrap;
            _value.TextAlignment = TextAlignment.Center;
            _value.MaxWidth = 50;
            var ring = new Grid { Width = 70, Height = 70, HorizontalAlignment = HorizontalAlignment.Center };
            var rail = new System.Windows.Shapes.Ellipse { StrokeThickness = 6 };
            rail.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "HoverBrush");
            _arc = new System.Windows.Shapes.Path { StrokeThickness = 6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            _arc.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "ProgressFill");
            ring.Children.Add(rail);
            ring.Children.Add(_arc);
            ring.Children.Add(_value);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.FontSize = 11;
            box.Children.Add(ring);
            box.Children.Add(label);
        }
        else
        {
            _value = WidgetUi.Text(12, 0.8);
            if (style == "Ring") box.Width = 230; // network and uptime get their own line under the rings
            label.Margin = new Thickness(0, 0, 8, 0);
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 3) };
            DockPanel.SetDock(_value, Dock.Right);
            head.Children.Add(_value);
            head.Children.Add(label);
            box.Children.Add(head);
            if (bar) box.Children.Add(Bar(style));
        }
        box.Children.Add(_hint);
        parent.Children.Add(box);
    }

    FrameworkElement Bar(string style)
    {
        if (style == "Segments")
        {
            var row = new System.Windows.Controls.Primitives.UniformGrid { Rows = 1, Height = 8 };
            for (int i = 0; i < 20; i++)
            {
                var s = new Border { Margin = new Thickness(0, 0, 2, 0), CornerRadius = new CornerRadius(1) };
                _segments.Add(s);
                row.Children.Add(s);
            }
            return row;
        }
        Border Part(string brush)
        {
            var b = new Border();
            b.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
            b.SetResourceReference(Border.BackgroundProperty, brush);
            return b;
        }
        var rail = Part("HoverBrush");
        if (style == "Thick") rail.Height = 12;
        else if (style == "Line") rail.Height = 2;
        else rail.SetResourceReference(FrameworkElement.HeightProperty, "ProgressHeight");
        var split = new Grid();
        split.ColumnDefinitions.Add(_used);
        split.ColumnDefinitions.Add(_free);
        split.Children.Add(Part("ProgressFill"));
        var grid = new Grid();
        grid.Children.Add(rail);
        grid.Children.Add(split);
        return grid;
    }

    public void Set(double percent, string text)
    {
        percent = Math.Clamp(percent, 0, 100);
        _value.Text = text;
        _used.Width = new GridLength(percent, GridUnitType.Star);
        _free.Width = new GridLength(100 - percent, GridUnitType.Star);
        for (int i = 0; i < _segments.Count; i++)
            _segments[i].SetResourceReference(Border.BackgroundProperty, i < Math.Round(percent / 5) ? "ProgressFill" : "HoverBrush");
        if (_arc != null)
        {
            double angle = Math.Min(percent, 99.9) / 100 * 2 * Math.PI;
            var figure = new PathFigure { StartPoint = new Point(35, 3) };
            figure.Segments.Add(new ArcSegment(new Point(35 + 32 * Math.Sin(angle), 35 - 32 * Math.Cos(angle)), new Size(32, 32), 0,
                angle > Math.PI, SweepDirection.Clockwise, true));
            _arc.Data = percent < 0.5 ? null : new PathGeometry(new[] { figure });
        }
    }

    public void Hint(string text)
    {
        _hint.Text = text;
        _hint.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
    }
}
