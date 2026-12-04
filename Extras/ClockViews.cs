using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>Time zones as game announcements name them, plus a few cities.</summary>
internal static class Zones
{
    // "PT", "ET", "CET" follow summer time by themselves, which announcements often get wrong
    public static readonly (string Key, string Windows, string Name)[] All =
    {
        ("UTC", "UTC", "UTC / GMT"),
        ("CET", "W. Europe Standard Time", "CET / CEST (Berlin)"),
        ("UK", "GMT Standard Time", "UK: GMT / BST (London)"),
        ("EET", "GTB Standard Time", "EET / EEST (Athen)"),
        ("ET", "Eastern Standard Time", "ET: EST / EDT (New York)"),
        ("CT", "Central Standard Time", "CT: CST / CDT (Chicago)"),
        ("MT", "Mountain Standard Time", "MT: MST / MDT (Denver)"),
        ("PT", "Pacific Standard Time", "PT: PST / PDT (Los Angeles)"),
        ("BRT", "E. South America Standard Time", "BRT (São Paulo)"),
        ("MSK", "Russian Standard Time", "MSK (Moskau)"),
        ("GST", "Arabian Standard Time", "GST (Dubai)"),
        ("IST", "India Standard Time", "IST (Indien)"),
        ("HKT", "China Standard Time", "HKT / CST (Hongkong, Peking)"),
        ("JST", "Tokyo Standard Time", "JST (Tokio)"),
        ("KST", "Korea Standard Time", "KST (Seoul)"),
        ("AET", "AUS Eastern Standard Time", "AEST / AEDT (Sydney)"),
    };

    /// <summary>Accepts the short key and, from older layouts, the Windows id.</summary>
    public static TimeZoneInfo? Find(string key)
    {
        var id = All.FirstOrDefault(z => z.Key == key).Windows ?? key;
        return TimeZoneInfo.TryFindSystemTimeZoneById(id, out var zone) ? zone : null;
    }

    public static string KeyOf(string stored) => All.FirstOrDefault(z => z.Windows == stored).Key ?? stored;

    public static CultureInfo Culture => CultureInfo.GetCultureInfo(L.IsEnglish ? "en-US" : "de-DE");
}

internal sealed class ClockView : DockPanel, IDisposable
{
    public static readonly (string Id, string Name)[] Layouts =
        { ("", "Klassisch"), ("Stacked", "Gestapelt"), ("Analog", "Analog") };
    public static readonly (string Id, string Name)[] Weights =
        { ("", "Dünn"), ("BoldHours", "Stunden fett"), ("BoldMinutes", "Minuten fett"), ("Bold", "Alles fett") };
    public static readonly (string Id, string Name)[] Fonts =
        { ("", "Segoe"), ("Bahnschrift", "Bahnschrift"), ("Consolas", "Consolas"), ("Georgia", "Georgia"), ("Impact", "Impact") };
    public static readonly (string Id, string Name)[] Accents =
        { ("", "Wie der Text"), ("#5AA0FF", "Blau"), ("#4ADE80", "Grün"), ("#FF6B6B", "Rot"), ("#FFB020", "Orange"), ("#C084FC", "Violett") };

    readonly FenceConfig _config;
    readonly DispatcherTimer _timer;
    readonly List<(TimeZoneInfo Zone, TextBlock Text)> _rows = new();
    TextBlock? _hours, _minutes, _seconds, _date, _ampm;
    RotateTransform? _hourTurn, _minuteTurn, _secondTurn;
    Line? _hourHand, _minuteHand, _secondHand;

    static CultureInfo Culture => Zones.Culture;

    public ClockView(FenceConfig config)
    {
        _config = config;
        Margin = new Thickness(12, 4, 12, 10);
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(1), Update);
        Build();
    }

    public void Build()
    {
        Children.Clear();
        _rows.Clear();
        _hours = _minutes = _seconds = _date = _ampm = null;
        _hourHand = _minuteHand = _secondHand = null;
        _hourTurn = _minuteTurn = _secondTurn = null;

        var below = new StackPanel();
        foreach (var key in _config.ClockZones)
        {
            if (Zones.Find(key) is not { } zone) continue;
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            var value = WidgetUi.Text(13, 1, FontWeights.SemiBold);
            SetDock(value, Dock.Right);
            var name = WidgetUi.Text(13, 0.75);
            name.Text = Zones.KeyOf(key);
            row.Children.Add(value);
            row.Children.Add(name);
            below.Children.Add(row);
            _rows.Add((zone, value));
        }
        if (_config.ClockConverter) below.Children.Add(Converter());
        SetDock(below, Dock.Bottom);
        Children.Add(below);

        var face = _config.ClockLayout == "Analog" ? Analog() : Digital(_config.ClockLayout == "Stacked");
        var panel = new StackPanel();
        panel.Children.Add(face);
        if (!_config.ClockNoDate)
        {
            _date = WidgetUi.Text(14, 0.7);
            _date.HorizontalAlignment = HorizontalAlignment.Center;
            panel.Children.Add(_date);
        }
        Children.Add(new Viewbox { Child = panel });
        Update();
    }

    string Time(DateTime t) => _config.Clock12h ? t.ToString("h:mm tt", CultureInfo.InvariantCulture) : t.ToString("t", Culture);

    TextBlock Part(double size, bool bold, bool accent)
    {
        var t = WidgetUi.Text(size, 1, bold ? FontWeights.Bold : FontWeights.Light);
        if (_config.ClockFont.Length > 0) t.FontFamily = new FontFamily(_config.ClockFont);
        if (accent && _config.ClockAccent.Length > 0) t.Foreground = new SolidColorBrush(FenceLook.ParseColor(_config.ClockAccent, Colors.White));
        t.HorizontalAlignment = HorizontalAlignment.Center;
        return t;
    }

    FrameworkElement Digital(bool stacked)
    {
        bool boldH = _config.ClockWeight is "BoldHours" or "Bold", boldM = _config.ClockWeight is "BoldMinutes" or "Bold";
        _hours = Part(48, boldH, false);
        _minutes = Part(48, boldM, true);
        WidgetUi.SteadyDigits(_hours, 2);
        WidgetUi.SteadyDigits(_minutes, 2);
        var panel = new StackPanel
        {
            Orientation = stacked ? Orientation.Vertical : Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
        };
        panel.Children.Add(_hours);
        if (!stacked) panel.Children.Add(Colon());
        else _minutes.Margin = new Thickness(0, -18, 0, 0);
        panel.Children.Add(_minutes);
        if (_config.ClockSeconds)
        {
            if (!stacked) panel.Children.Add(Colon());
            _seconds = Part(stacked ? 22 : 48, false, false);
            _seconds.Opacity = 0.7;
            WidgetUi.SteadyDigits(_seconds, 2);
            panel.Children.Add(_seconds);
        }
        if (_config.Clock12h)
        {
            _ampm = Part(stacked ? 18 : 16, false, false);
            _ampm.Opacity = 0.7;
            if (!stacked) { _ampm.VerticalAlignment = VerticalAlignment.Bottom; _ampm.Margin = new Thickness(6, 0, 0, 12); }
            panel.Children.Add(_ampm);
        }
        return panel;

        TextBlock Colon()
        {
            var c = Part(48, false, false);
            c.Text = ":";
            return c;
        }
    }

    FrameworkElement Analog()
    {
        var canvas = new Canvas { Width = 100, Height = 100, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(4) };
        Line Hand(double length, double width, bool accent)
        {
            var line = new Line
            {
                X1 = 50, Y1 = 50, X2 = 50, Y2 = 50 - length, StrokeThickness = width,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            };
            if (accent && _config.ClockAccent.Length > 0) line.Stroke = new SolidColorBrush(FenceLook.ParseColor(_config.ClockAccent, Colors.White));
            else line.SetResourceReference(Shape.StrokeProperty, "TextBrush");
            canvas.Children.Add(line);
            return line;
        }
        var ring = new Ellipse { Width = 98, Height = 98, StrokeThickness = 1.5, Opacity = 0.5 };
        ring.SetResourceReference(Shape.StrokeProperty, "TextBrush");
        Canvas.SetLeft(ring, 1);
        Canvas.SetTop(ring, 1);
        canvas.Children.Add(ring);
        for (int i = 0; i < 12; i++)
        {
            var tick = new Line { X1 = 50, Y1 = 5, X2 = 50, Y2 = i % 3 == 0 ? 12 : 9, StrokeThickness = i % 3 == 0 ? 2.5 : 1, RenderTransform = new RotateTransform(i * 30, 50, 50) };
            tick.SetResourceReference(Shape.StrokeProperty, "TextBrush");
            canvas.Children.Add(tick);
        }
        bool bold = _config.ClockWeight is "Bold" or "BoldHours";
        _hourHand = Hand(26, bold ? 6 : 4, false);
        _minuteHand = Hand(38, _config.ClockWeight is "Bold" or "BoldMinutes" ? 4 : 2.5, true);
        if (_config.ClockSeconds) _secondHand = Hand(42, 1, true);
        return canvas;
    }

    /// <summary>"The drop is at 14:00 PT, when is that here?" Takes the next such time.</summary>
    FrameworkElement Converter()
    {
        var input = WidgetUi.Input("14:00", 64);
        var zones = WidgetUi.Choice();
        foreach (var z in Zones.All) zones.Items.Add(z.Key);
        zones.SelectedItem = "PT";
        var result = WidgetUi.Text(13, 1, FontWeights.SemiBold);
        result.Margin = new Thickness(0, 3, 0, 0);

        void Convert()
        {
            result.Text = "";
            if (!TimeSpan.TryParse(input.Text.Contains(':') ? input.Text : input.Text + ":00", CultureInfo.InvariantCulture, out var time)
                || time < TimeSpan.Zero || time.TotalHours >= 24) return;
            if (zones.SelectedItem is not string key || Zones.Find(key) is not { } zone) return;
            var there = TimeZoneInfo.ConvertTime(DateTime.UtcNow, TimeZoneInfo.Utc, zone);
            var when = there.Date + time;
            if (when < there) when = when.AddDays(1);
            if (zone.IsInvalidTime(when)) return; // skipped hour at the switch to summer time
            var here = TimeZoneInfo.ConvertTime(when, zone, TimeZoneInfo.Local);
            result.Text = L.F("= {0} bei dir", here.ToString("ddd ", Culture) + Time(here));
        }
        input.TextChanged += (_, _) => Convert();
        zones.SelectionChanged += (_, _) => Convert();
        Convert();

        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(input);
        line.Children.Add(zones);
        var panel = new StackPanel { Margin = new Thickness(0, 8, 0, 0) };
        panel.Children.Add(line);
        panel.Children.Add(result);
        return panel;
    }

    void Update()
    {
        var now = DateTime.Now;
        if (_hours != null)
        {
            _hours.Text = _config.Clock12h ? now.ToString("%h", Culture) : now.ToString("HH", Culture);
            _minutes!.Text = now.ToString("mm", Culture);
            if (_seconds != null) _seconds.Text = now.ToString("ss", Culture);
            if (_ampm != null) _ampm.Text = now.ToString("tt", CultureInfo.InvariantCulture);
        }
        if (_hourHand != null)
        {
            // the same transforms every second, only their angle moves
            _hourHand.RenderTransform = _hourTurn ??= new RotateTransform(0, 50, 50);
            _minuteHand!.RenderTransform = _minuteTurn ??= new RotateTransform(0, 50, 50);
            _hourTurn.Angle = (now.Hour % 12 + now.Minute / 60.0) * 30;
            _minuteTurn.Angle = (now.Minute + now.Second / 60.0) * 6;
            if (_secondHand != null)
            {
                _secondHand.RenderTransform = _secondTurn ??= new RotateTransform(0, 50, 50);
                _secondTurn.Angle = now.Second * 6;
            }
        }
        if (_date != null) _date.Text = now.ToString(L.IsEnglish ? "dddd, MMMM d" : "dddd, d. MMMM", Culture);
        foreach (var (zone, text) in _rows)
        {
            var there = TimeZoneInfo.ConvertTime(now, TimeZoneInfo.Local, zone);
            text.Text = (there.Date == now.Date ? "" : there.ToString("ddd ", Culture)) + Time(there);
        }
    }

    public void Dispose() => _timer.Stop();
}

/// <summary>Counts down to a release: name, date and time in the zone of the announcement.</summary>
internal sealed class CountdownView : Grid, IDisposable
{
    readonly FenceConfig _config;
    readonly Action _changed;
    readonly DispatcherTimer _timer;
    readonly TextBlock _name = WidgetUi.Text(15, 0.85, FontWeights.SemiBold);
    readonly TextBlock _left = WidgetUi.Text(34, 1, FontWeights.Light);
    readonly TextBlock _when = WidgetUi.Text(12, 0.7);
    bool _editing;

    public CountdownView(FenceConfig config, Action changed)
    {
        _config = config;
        _changed = changed;
        Margin = new Thickness(12, 4, 12, 10);
        _timer = WidgetUi.Ticker(this, TimeSpan.FromSeconds(1), Update);
        _editing = Target() == null;
        Build();
    }

    public void Edit()
    {
        _editing = true;
        Build();
    }

    DateTime? Target()
    {
        if (!DateTime.TryParseExact(_config.CountdownAt, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var local)) return null;
        return ToUtc(local, _config.CountdownZone);
    }

    static DateTime ToUtc(DateTime announced, string zoneKey)
    {
        var zone = Zones.Find(zoneKey) ?? TimeZoneInfo.Local;
        announced = DateTime.SpecifyKind(announced, DateTimeKind.Unspecified);
        if (zone.IsInvalidTime(announced)) announced = announced.AddHours(1); // skipped by daylight saving time
        return TimeZoneInfo.ConvertTimeToUtc(announced, zone);
    }

    void Build()
    {
        Children.Clear();
        if (_editing)
        {
            Children.Add(Editor());
            return;
        }
        foreach (var t in new[] { _name, _left, _when })
        {
            (t.Parent as Panel)?.Children.Remove(t);
            t.HorizontalAlignment = HorizontalAlignment.Center;
        }
        var panel = new StackPanel();
        panel.Children.Add(_name);
        // equal-width digits: the countdown in its Viewbox keeps its size every second
        System.Windows.Documents.Typography.SetNumeralAlignment(_left, FontNumeralAlignment.Tabular);
        panel.Children.Add(_left);
        panel.Children.Add(_when);
        Children.Add(new Viewbox { Child = panel });
        Update();
    }

    FrameworkElement Editor()
    {
        var name = WidgetUi.Input(_config.CountdownName, double.NaN);
        var at = Target();
        var day0 = at == null ? DateTime.Today.AddDays(7) : DateTime.ParseExact(_config.CountdownAt[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture);
        var date = WidgetUi.Input(day0.ToString("d", Zones.Culture), double.NaN);
        date.ToolTip = L.IsEnglish ? "MM/DD/YYYY" : "TT.MM.JJJJ";
        var time = WidgetUi.Input(at == null ? "18:00" : _config.CountdownAt[11..], 64);
        var zone = WidgetUi.Choice();
        foreach (var z in Zones.All) zone.Items.Add(z.Key);
        zone.SelectedItem = Zones.All.Any(z => z.Key == _config.CountdownZone) ? _config.CountdownZone : "CET";
        var error = WidgetUi.Text(12, 0.9);

        // what the entered time means here, while typing
        var preview = WidgetUi.Text(12, 0.7);
        preview.Margin = new Thickness(0, 6, 0, 0);
        preview.TextWrapping = TextWrapping.Wrap;
        void Preview()
        {
            if (zone.SelectedItem is string key && DateTime.TryParse(date.Text.Trim(), Zones.Culture, DateTimeStyles.None, out var d)
                && TimeSpan.TryParse(time.Text, CultureInfo.InvariantCulture, out var at2) && at2 >= TimeSpan.Zero && at2.TotalHours < 24)
                preview.Text = L.F("Bei dir: {0}", Local(ToUtc(d.Date + at2, key)));
            else preview.Text = "";
        }
        date.TextChanged += (_, _) => Preview();
        time.TextChanged += (_, _) => Preview();
        zone.SelectionChanged += (_, _) => Preview();
        Preview();

        var ok = new Button { Margin = new Thickness(0, 8, 0, 0), Padding = new Thickness(14, 3, 14, 3), HorizontalAlignment = HorizontalAlignment.Left };
        var okText = WidgetUi.Text(12, 1);
        okText.Text = L.T("Fertig");
        okText.SetResourceReference(TextBlock.ForegroundProperty, "PlayForeground");
        ok.Content = okText;
        ok.SetResourceReference(StyleProperty, "HavenTextButton");
        ok.Click += (_, _) =>
        {
            if (!DateTime.TryParse(date.Text.Trim(), Zones.Culture, DateTimeStyles.None, out var day) || !TimeSpan.TryParse(time.Text, CultureInfo.InvariantCulture, out var t) || t < TimeSpan.Zero || t.TotalHours >= 24)
            {
                error.Text = L.T("Bitte Datum und Uhrzeit (z. B. 18:00) angeben.");
                return;
            }
            _config.CountdownName = name.Text.Trim();
            _config.CountdownAt = (day.Date + t).ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);
            _config.CountdownZone = (string)zone.SelectedItem;
            _editing = false;
            _changed();
            Build();
        };

        var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        line.Children.Add(time);
        line.Children.Add(zone);
        var panel = new StackPanel();
        var label = WidgetUi.Text(12, 0.7);
        label.Text = L.T("Was erscheint?");
        panel.Children.Add(label);
        panel.Children.Add(name);
        date.Margin = new Thickness(0, 4, 0, 0);
        panel.Children.Add(date);
        panel.Children.Add(line);
        panel.Children.Add(preview);
        panel.Children.Add(ok);
        panel.Children.Add(error);
        return new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
    }

    void Update()
    {
        if (_editing || Target() is not { } target) return;
        var left = target - DateTime.UtcNow;
        _name.Text = _config.CountdownName.Length > 0 ? _config.CountdownName : "Release";
        _left.Text = left <= TimeSpan.Zero ? L.T("Jetzt da!")
            : (left.Days > 0 ? L.F("{0} T ", left.Days) : "") + $"{left.Hours:00}:{left.Minutes:00}:{left.Seconds:00}";
        var text = L.F("Bei dir: {0}", Local(target));
        // the announced time too, if it was given for another clock than the own one
        if (DateTime.TryParseExact(_config.CountdownAt, "yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var given)
            && given != target.ToLocalTime())
            text += Environment.NewLine + L.F("Angekündigt: {0} {1}", given.ToString("t", Zones.Culture), _config.CountdownZone);
        _when.Text = text;
        _when.TextAlignment = TextAlignment.Center;
    }

    /// <summary>A moment as date and time on this PC's clock.</summary>
    static string Local(DateTime utc)
    {
        var here = utc.ToLocalTime();
        return here.ToString(L.IsEnglish ? "ddd, MMM d, " : "ddd, d. MMM, ", Zones.Culture) + here.ToString("t", Zones.Culture);
    }

    public void Dispose() => _timer.Stop();
}
