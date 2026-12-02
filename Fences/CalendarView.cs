using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Agenda;

namespace DeskHaven.Fences;

/// <summary>Calendar widget: the appointments of the next two weeks, grouped by day.</summary>
internal sealed class CalendarView : Grid, IDisposable
{
    const int Days = 14;

    // one color per subscribed calendar
    static readonly Brush[] Colors = new[] { "#5AA0FF", "#4CD08A", "#FFB454", "#E879C8", "#B494FF" }
        .Select(h => { var b = new SolidColorBrush(FenceLook.ParseColor(h, System.Windows.Media.Colors.White)); b.Freeze(); return (Brush)b; })
        .ToArray();

    readonly StackPanel _list = new() { Margin = new Thickness(0, 0, 10, 0) };
    readonly DispatcherTimer _tick;
    string _shown = "";

    public CalendarView()
    {
        Margin = new Thickness(10, 4, 4, 8);
        Background = Brushes.Transparent;
        var scroll = new ScrollViewer
        {
            Content = _list,
            Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        scroll.SetResourceReference(Control.TemplateProperty, "HavenScrollViewer");
        Children.Add(scroll);

        // Once a minute: drop finished appointments, follow the day change. Redraws only if something differs.
        _tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
        _tick.Tick += (_, _) => Render();
        IsVisibleChanged += (_, _) => { if (IsVisible) { Render(); _tick.Start(); } else _tick.Stop(); };

        CalendarService.Changed += Render;
        CalendarService.Attach();
        Render();
    }

    void Render()
    {
        if (CalendarService.Addresses.Count == 0)
        {
            ShowMessage(L.T("Noch kein Kalender verbunden."), L.T("Kalender einrichten…"));
            return;
        }
        if (!CalendarService.Loaded)
        {
            ShowMessage(L.T("Kalender wird geladen…"), null);
            return;
        }

        var today = DateTime.Today;
        var items = CalendarService.Upcoming(Days);
        var culture = L.IsEnglish ? CultureInfo.GetCultureInfo("en-US") : CultureInfo.GetCultureInfo("de-DE");

        var key = today.ToString("d") + culture.Name + CalendarService.Error + string.Join(";", items);
        if (key == _shown) return;
        _shown = key;

        _list.Children.Clear();
        if (CalendarService.Error.Length > 0) _list.Children.Add(Text(CalendarService.Error, 11, 0.7));
        if (items.Count == 0 && CalendarService.Error.Length == 0)
            _list.Children.Add(Text(L.F("Keine Termine in den nächsten {0} Tagen.", Days), 12, 0.65));

        foreach (var day in items.GroupBy(a => a.Start.Date < today ? today : a.Start.Date))
        {
            var name = day.Key == today ? L.T("Heute") : day.Key == today.AddDays(1) ? L.T("Morgen") : day.Key.ToString("dddd", culture);
            var header = Text($"{name}  ·  {day.Key.ToString(L.IsEnglish ? "MMM d" : "d. MMM", culture)}", 11, day.Key == today ? 1 : 0.65);
            header.FontWeight = FontWeights.SemiBold;
            header.Margin = new Thickness(2, 6, 0, 2);
            _list.Children.Add(header);
            foreach (var a in day) _list.Children.Add(Row(a, day.Key, culture));
        }
    }

    FrameworkElement Row(Appointment a, DateTime day, CultureInfo culture)
    {
        // an all-day appointment ends at midnight after its last day
        var lastDay = (a.AllDay || a.End.TimeOfDay == TimeSpan.Zero) && a.End > a.Start ? a.End.AddDays(-1).Date : a.End.Date;
        string when = a.AllDay ? L.T("ganztägig")
            : a.Start.Date < day ? L.T("läuft")
            : a.Start.ToString("t", culture) + (a.End > a.Start && a.End.Date == a.Start.Date ? " – " + a.End.ToString("t", culture) : "");
        if (lastDay > day) when += "  " + L.F("bis {0}", lastDay.ToString(L.IsEnglish ? "MMM d" : "d. MMM", culture));
        if (a.Location.Length > 0) when += "  ·  " + a.Location;

        var texts = new StackPanel();
        var title = Text(a.Title.Length > 0 ? a.Title : L.T("(ohne Titel)"), 12.5, 1);
        title.TextWrapping = TextWrapping.NoWrap;
        var detail = Text(when, 11, 0.65);
        detail.TextWrapping = TextWrapping.NoWrap;
        texts.Children.Add(title);
        texts.Children.Add(detail);

        var mark = new Border { Width = 4, Margin = new Thickness(0, 1, 8, 1), Background = Colors[a.Calendar % Colors.Length] };
        mark.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
        var dock = new DockPanel();
        DockPanel.SetDock(mark, Dock.Left);
        dock.Children.Add(mark);
        dock.Children.Add(texts);

        // the card shape and outline follow the fence design
        var card = new Border { Child = dock, Padding = new Thickness(6, 3, 6, 3), Margin = new Thickness(0, 1, 0, 1), ToolTip = $"{title.Text}\n{when}" };
        card.SetResourceReference(Border.CornerRadiusProperty, "ItemCorner");
        card.SetResourceReference(Border.BorderBrushProperty, "ControlBorder");
        card.SetResourceReference(Border.BorderThicknessProperty, "ControlBorderThickness");
        card.SetResourceReference(Border.BackgroundProperty, day == DateTime.Today ? "HoverBrush" : "ScrollTrackBrush");
        return card;
    }

    void ShowMessage(string message, string? button)
    {
        var key = message + button;
        if (key == _shown) return;
        _shown = key;
        _list.Children.Clear();
        var text = Text(message, 12, 0.7);
        text.TextAlignment = TextAlignment.Center;
        text.Margin = new Thickness(0, 16, 0, 10);
        _list.Children.Add(text);
        if (button == null) return;

        var label = Text(button, 12, 1);
        label.SetResourceReference(TextBlock.ForegroundProperty, "PlayForeground");
        var b = new Button { Content = label, Padding = new Thickness(14, 6, 14, 6), HorizontalAlignment = HorizontalAlignment.Center };
        b.SetResourceReference(StyleProperty, "HavenTextButton");
        b.Click += (_, _) => CalendarSetup.Open();
        _list.Children.Add(b);
    }

    static TextBlock Text(string text, double size, double opacity)
    {
        var t = new TextBlock { Text = text, FontSize = size, Opacity = opacity, TextWrapping = TextWrapping.Wrap, TextTrimming = TextTrimming.CharacterEllipsis };
        t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        return t;
    }

    public void Dispose()
    {
        _tick.Stop();
        CalendarService.Changed -= Render;
        CalendarService.Detach();
    }
}
