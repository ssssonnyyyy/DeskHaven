using System;
using System.Globalization;
using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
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

    /// <summary>Runs only while the widget is on screen.</summary>
    public static DispatcherTimer Ticker(FrameworkElement owner, TimeSpan every, Action tick)
    {
        var timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = every };
        timer.Tick += (_, _) => tick();
        owner.IsVisibleChanged += (_, _) => { if (owner.IsVisible) { tick(); timer.Start(); } else timer.Stop(); };
        return timer;
    }
}

internal sealed class ClockView : Viewbox, IDisposable
{
    readonly TextBlock _time = WidgetUi.Text(48, 1, FontWeights.Light);
    readonly TextBlock _date = WidgetUi.Text(14, 0.7);
    readonly DispatcherTimer _timer;

    public ClockView()
    {
        Margin = new Thickness(12, 4, 12, 10);
        var panel = new StackPanel();
        _time.HorizontalAlignment = _date.HorizontalAlignment = HorizontalAlignment.Center;
        panel.Children.Add(_time);
        panel.Children.Add(_date);
        Child = panel;
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(1), Update);
        Update();
    }

    void Update()
    {
        var culture = CultureInfo.GetCultureInfo(L.IsEnglish ? "en-US" : "de-DE");
        _time.Text = DateTime.Now.ToString("t", culture);
        _date.Text = DateTime.Now.ToString(L.IsEnglish ? "dddd, MMMM d" : "dddd, d. MMMM", culture);
    }

    public void Dispose() => _timer.Stop();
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

/// <summary>Processor, memory and system drive; read with plain Windows calls, no driver, no admin rights.</summary>
internal sealed class SystemView : StackPanel, IDisposable
{
    [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

    [StructLayout(LayoutKind.Sequential)]
    struct MemoryStatus
    {
        public uint Length, Load;
        public ulong TotalPhys, AvailPhys, TotalPage, AvailPage, TotalVirtual, AvailVirtual, AvailExtended;
    }

    [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

    readonly Meter _cpu, _ram, _disk;
    readonly DispatcherTimer _timer;
    long _idle, _total;

    sealed class Meter
    {
        readonly TextBlock _value = WidgetUi.Text(12, 0.8);
        readonly ColumnDefinition _used = new(), _free = new();

        public Meter(Panel parent, string name)
        {
            var head = new DockPanel { Margin = new Thickness(0, 6, 0, 3) };
            DockPanel.SetDock(_value, Dock.Right);
            head.Children.Add(_value);
            var label = WidgetUi.Text(12, 1, FontWeights.SemiBold);
            label.Text = name;
            head.Children.Add(label);

            var rail = new Border();
            rail.SetResourceReference(FrameworkElement.HeightProperty, "ProgressHeight");
            rail.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
            rail.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
            var fill = new Border();
            fill.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
            fill.SetResourceReference(Border.BackgroundProperty, "ProgressFill");
            var split = new Grid();
            split.ColumnDefinitions.Add(_used);
            split.ColumnDefinitions.Add(_free);
            split.Children.Add(fill);
            var bar = new Grid();
            bar.Children.Add(rail);
            bar.Children.Add(split);
            parent.Children.Add(head);
            parent.Children.Add(bar);
            Set(0, "");
        }

        public void Set(double percent, string text)
        {
            percent = Math.Clamp(percent, 0, 100);
            _used.Width = new GridLength(percent, GridUnitType.Star);
            _free.Width = new GridLength(100 - percent, GridUnitType.Star);
            _value.Text = text;
        }
    }

    public SystemView()
    {
        Margin = new Thickness(12, 0, 12, 10);
        _cpu = new Meter(this, L.T("Prozessor"));
        _ram = new Meter(this, L.T("Arbeitsspeicher"));
        _disk = new Meter(this, L.T("Systemlaufwerk"));
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(2), Update);
    }

    void Update()
    {
        if (GetSystemTimes(out long idle, out long kernel, out long user))
        {
            long total = kernel + user, dTotal = total - _total, dIdle = idle - _idle;
            if (_total != 0 && dTotal > 0)
            {
                double p = 100.0 * (dTotal - dIdle) / dTotal;
                _cpu.Set(p, $"{p:0} %");
            }
            _total = total;
            _idle = idle;
        }
        var m = new MemoryStatus { Length = (uint)Marshal.SizeOf<MemoryStatus>() };
        const double GB = 1024.0 * 1024 * 1024;
        if (GlobalMemoryStatusEx(ref m))
            _ram.Set(m.Load, $"{(m.TotalPhys - m.AvailPhys) / GB:0.0} / {m.TotalPhys / GB:0} GB");
        try
        {
            var d = new DriveInfo(Path.GetPathRoot(Environment.SystemDirectory)!);
            _disk.Set(100.0 * (d.TotalSize - d.AvailableFreeSpace) / d.TotalSize, L.F("{0} GB frei", (d.AvailableFreeSpace / GB).ToString("0")));
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    public void Dispose() => _timer.Stop();
}
