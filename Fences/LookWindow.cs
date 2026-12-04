using System;
using System.Collections.Generic;
using DeskHaven.Native;
using System.Linq;
using DeskHaven.Extras;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;

namespace DeskHaven.Fences;

/// <summary>
/// Everything one sets up once for a haven, on three pages: look, content and widget.
/// Every click shows on the haven itself at once.
/// </summary>
internal sealed class LookWindow : Window
{
    static LookWindow? _open;

    readonly FenceWindow _fence;
    readonly FenceManager _manager;
    readonly StackPanel _panel = new() { Margin = new Thickness(12, 12, 12, 12) };
    /// <summary>The card new rows go into; every card has the next of Studio's colors.</summary>
    StackPanel? _card;
    Color _accent;
    int _cards;
    readonly (string? Style, string? Color, int? Opacity, int? Icon, bool? Labels, bool? Bottom) _before;
    readonly (string Scroll, string? ScrollColor, (string, string, string, string, string, string) Player, string Bar) _beforeParts;

    string _page = "look";
    readonly FenceConfig? _section;

    public static void Open(FenceWindow fence, FenceManager manager)
    {
        _open?.Close();
        _open = new LookWindow(fence, manager);
        _open.Closed += (s, _) => { if (_open == s) _open = null; };
        _open.Show();
        _open.Activate();
    }

    LookWindow(FenceWindow fence, FenceManager manager)
    {
        _fence = fence;
        _manager = manager;
        _section = fence.SetupSection;
        var c = fence.Config;
        _before = (c.Style, c.Color, c.Opacity, c.IconSize, c.ShowLabels, c.TitleBottom);
        _beforeParts = (c.ScrollStyle, c.ScrollColor, (c.PlayerCover, c.PlayerArrange, c.PlayerText, c.PlayerButtons, c.PlayerArtist, c.PlayerSource), c.BarStyle);
        Title = L.F("{0} einrichten", c.IsWidget || c.Tabs.Count == 0 ? c.Tabs.FirstOrDefault()?.Title ?? "Widget" : c.Tabs[Math.Clamp(c.ActiveTab, 0, c.Tabs.Count - 1)].Title);
        Width = 380;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = Brush(Color.FromRgb(0x0F, 0x0F, 0x12));
        Foreground = Brush(Color.FromRgb(0xF4, 0xF4, 0xF6));
        Resources.Add(typeof(ScrollBar), StudioControls.ScrollBar);
        SourceInitialized += (_, _) => StudioControls.DarkTitle(this);
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        // The window changes its height with the page: it must not grow past the screen, or it cannot be scrolled.
        SizeChanged += (_, _) => KeepOnScreen();
        Build();
    }

    /// <summary>No taller than the work area of the screen it is on, and moved up if it hangs below.</summary>
    void KeepOnScreen()
    {
        var hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !NativeMethods.GetWindowRect(hwnd, out var r)) return;
        var top = new NativeMethods.POINT { X = (r.Left + r.Right) / 2, Y = r.Top + 10 }; // the title bar is always visible
        double scale = DesktopLayer.ScaleAt(top, out var wa);
        double max = (wa.Bottom - wa.Top) / scale;
        if (Math.Abs(MaxHeight - max) > 0.5) MaxHeight = max; // sizes the window again, which comes back here
        int y = Math.Max(wa.Top, Math.Min(r.Top, wa.Bottom - (r.Bottom - r.Top)));
        if (y != r.Top)
            NativeMethods.SetWindowPos(hwnd, IntPtr.Zero, r.Left, y, 0, 0, NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
    }

    GlobalSettings S => _manager.Settings;

    void Changed(bool rebuild = true)
    {
        _fence.LookChanged();
        if (rebuild) Build();
    }

    void Build()
    {
        var c = _fence.Config;
        _panel.Children.Clear();
        _card = null;
        _cards = 0;

        var (look, content, widget, _) = _fence.SetupEntries(_section);
        var pages = new List<(string Id, string Name)> { ("look", "Aussehen") };
        if (content.Count > 0) pages.Add(("content", "Inhalt"));
        if (widget.Count > 0) pages.Add(("widget", "Widget"));
        if (pages.All(p => p.Id != _page)) _page = "look";
        if (pages.Count > 1)
        {
            var tabs = new UniformGrid { Rows = 1 };
            foreach (var (id, name) in pages)
            {
                var tab = Choice(L.T(name), _page == id, () => { _page = id; Build(); }, Colors.White);
                tab.Margin = new Thickness(2, 0, 2, 0);
                tab.Padding = new Thickness(10, 6, 10, 6);
                if (_page == id) { tab.Background = Brushes.White; tab.Foreground = Brush(Color.FromRgb(0x12, 0x12, 0x14)); }
                else tab.Background = Brushes.Transparent;
                tabs.Children.Add(tab);
            }
            _panel.Children.Add(Panel(tabs, new Thickness(4)));
        }
        if (_page != "look")
        {
            Entries(_page == "content" ? content : widget);
            _card = null;
            var close = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            close.Children.Add(Choice(L.T("Fertig"), false, Close));
            _panel.Children.Add(close);
            return;
        }

        Head("Design");
        var styles = new WrapPanel();
        foreach (var (id, name) in FenceLook.Styles)
            styles.Children.Add(Choice(L.T(name), (c.Style ?? S.Style) == id, () => { c.Style = id; Changed(); }));
        Add(styles);

        Head("Farbe");
        var colors = new WrapPanel();
        foreach (var (name, hex) in FenceLook.Palette)
        {
            bool selected = string.Equals(hex, c.Color ?? S.Color, StringComparison.OrdinalIgnoreCase);
            var dot = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 5, 5),
                Background = new SolidColorBrush(FenceLook.ParseColor(hex, Colors.Black)), Cursor = Cursors.Hand, ToolTip = L.T(name),
                BorderThickness = new Thickness(selected ? 3 : 1), BorderBrush = selected ? Brushes.White : Brushes.Gray,
            };
            dot.MouseLeftButtonUp += (_, _) => { c.Color = hex; Changed(); };
            colors.Children.Add(dot);
        }
        colors.Children.Add(Choice("+", false, () =>
        {
            using var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true };
            if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            c.Color = FenceLook.ToHex(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
            Changed();
        }));
        Add(colors);

        Head("Deckkraft");
        var slider = PanelSlider.Apply(new Slider { Minimum = 0, Maximum = 100, Value = c.Opacity ?? S.Opacity, IsSnapToTickEnabled = true, TickFrequency = 1 }, _accent);
        slider.ValueChanged += (_, _) => { c.Opacity = (int)slider.Value; Changed(false); };
        Add(slider);

        if (!c.IsWidget)
        {
            Head("Symbole");
            var sizes = new WrapPanel();
            foreach (var (name, size) in FenceLook.IconSizes)
                sizes.Children.Add(Choice(L.T(name), (c.IconSize ?? S.IconSize) == size, () => { c.IconSize = size; Changed(); }));
            Add(sizes);
            Add(Check("Beschriftung anzeigen", c.ShowLabels ?? S.ShowLabels, v => c.ShowLabels = v));
        }
        Add(Check("Titel unten statt oben anzeigen", c.TitleBottom ?? S.TitleBottom, v => c.TitleBottom = v));

        if (c.Widget is not ("Clock" or "Countdown" or "Note"))
        {
            Head("Scrollleiste");
            Options(FenceWindow.ScrollStyles, c.ScrollStyle, v => c.ScrollStyle = v);
            var tints = new WrapPanel();
            tints.Children.Add(Choice(L.T("Wie das Design"), c.ScrollColor == null, () => { c.ScrollColor = null; Changed(); }));
            foreach (var hex in new[] { "#FFFFFF", "#5AA0FF", "#46C7A0", "#F0B34A", "#E86A92", "#9B7BEA" })
            {
                var dot = new Border
                {
                    Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Margin = new Thickness(0, 1, 5, 5),
                    Background = new SolidColorBrush(FenceLook.ParseColor(hex, Colors.Gray)), Cursor = Cursors.Hand,
                    BorderThickness = new Thickness(c.ScrollColor == hex ? 3 : 1), BorderBrush = c.ScrollColor == hex ? Brushes.White : Brushes.Gray,
                };
                dot.MouseLeftButtonUp += (_, _) => { c.ScrollColor = hex; Changed(); };
                tints.Children.Add(dot);
            }
            tints.Children.Add(Choice("+", false, () =>
            {
                using var dlg = new System.Windows.Forms.ColorDialog { FullOpen = true };
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                c.ScrollColor = FenceLook.ToHex(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B));
                Changed();
            }));
            Add(tints);
        }
        if (c.Widget == "Media")
        {
            Head("Player-Vorlage");
            var presets = new WrapPanel();
            for (int i = 0; i < PlayerDesign.Presets.Length; i++)
            {
                int preset = i;
                presets.Children.Add(Choice(L.T(PlayerDesign.Presets[i].Name), PlayerDesign.Is(c, i), () => { PlayerDesign.Apply(c, preset); Changed(); }));
            }
            Add(presets);
            foreach (var part in PlayerDesign.Parts)
            {
                Head(part.Name);
                Options(part.Options, part.Get(c), v => part.Set(c, v));
            }
        }
        if (c.Widget is "System" or "Mixer")
        {
            Head("Balken-Design");
            Options(c.Widget == "System" ? SystemView.Bars
                : SystemView.Bars.Where(b => b.Id is "" or "Thick" or "Line").ToArray(), c.BarStyle, v => c.BarStyle = v);
        }

        Entries(look);
        _card = null;

        var buttons = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
        buttons.Children.Add(Choice(L.T("Fertig"), false, Close));
        buttons.Children.Add(Choice(L.T("Rückgängig"), false, () =>
        {
            (c.Style, c.Color, c.Opacity, c.IconSize, c.ShowLabels, c.TitleBottom) = _before;
            (c.ScrollStyle, c.ScrollColor, (c.PlayerCover, c.PlayerArrange, c.PlayerText, c.PlayerButtons, c.PlayerArtist, c.PlayerSource), c.BarStyle) = _beforeParts;
            Changed();
        }));
        buttons.Children.Add(Choice(L.T("Standard"), false, () =>
        {
            (c.Style, c.Color, c.Opacity, c.IconSize, c.ShowLabels, c.TitleBottom) = (null, null, null, null, null, null);
            (c.ScrollStyle, c.ScrollColor, (c.PlayerCover, c.PlayerArrange, c.PlayerText, c.PlayerButtons, c.PlayerArtist, c.PlayerSource), c.BarStyle) = ("", null, ("", "", "", "", "", ""), "");
            Changed();
        }));
        _panel.Children.Add(buttons);
    }

    /// <summary>Menu entries as rows: a heading with choices, a check box, or a button. Texts are translated already.</summary>
    void Entries(List<MenuEntry> entries)
    {
        _card = null;
        foreach (var m in entries)
        {
            if (m.Sub != null)
            {
                Card(m.Text);
                var row = new WrapPanel();
                foreach (var s in m.Sub.Where(s => s.Id != 0))
                {
                    var b = Choice(s.Text, s.Checked, () => Run(s.Id));
                    b.IsEnabled = m.Enabled && s.Enabled;
                    row.Children.Add(b);
                }
                Add(row);
                _card = null; // what follows is not part of this choice
            }
            else if (FenceWindow.IsSwitch(m.Id))
            {
                var box = Switch(m.Text, m.Checked);
                box.IsEnabled = m.Enabled;
                box.Click += (_, _) => Run(m.Id);
                Add(box);
            }
            else
            {
                var b = Choice(m.Text, m.Checked, () => Run(m.Id));
                b.IsEnabled = m.Enabled;
                b.HorizontalAlignment = HorizontalAlignment.Left;
                b.Margin = new Thickness(0, 3, 0, 5);
                Add(b);
            }
        }
    }

    void Run(int id)
    {
        // dialogs a command opens must not hide behind this window
        Topmost = false;
        _fence.SetupEntries(_section).Run(id); // fresh, so the command acts on the section of this window
        Topmost = true;
        if (FenceWindow.ClosesSetup(id)) Close();
        else Build();
    }

    void Options((string Id, string Name)[] options, string current, Action<string> set)
    {
        var row = new WrapPanel();
        foreach (var (id, name) in options)
            row.Children.Add(Choice(L.T(name), current == id, () => { set(id); Changed(); }));
        Add(row);
    }

    void Head(string text) => Card(L.T(text));

    /// <summary>Starts a new card, with a heading if there is one (already translated).</summary>
    void Card(string? heading)
    {
        _accent = FenceLook.Accents[(_cards++ + 2) % FenceLook.Accents.Length];
        _card = new StackPanel();
        if (heading != null)
        {
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
            head.Children.Add(new Ellipse { Width = 8, Height = 8, Fill = Brush(_accent), Margin = new Thickness(0, 1, 7, 0), VerticalAlignment = VerticalAlignment.Center });
            head.Children.Add(new TextBlock { Text = heading, FontWeight = FontWeights.SemiBold });
            _card.Children.Add(head);
        }
        _panel.Children.Add(Panel(_card, new Thickness(12, 10, 8, 6)));
    }

    static Border Panel(UIElement child, Thickness padding) => new()
    {
        Child = child, Padding = padding, Margin = new Thickness(0, 0, 0, 8), CornerRadius = new CornerRadius(12),
        Background = Brush(Color.FromRgb(0x1C, 0x1C, 0x20)),
    };

    void Add(UIElement element)
    {
        if (_card == null) Card(null);
        _card!.Children.Add(element);
    }

    CheckBox Check(string text, bool value, Action<bool> set)
    {
        var box = Switch(L.T(text), value);
        box.Click += (_, _) => { set(box.IsChecked == true); Changed(false); };
        return box;
    }

    CheckBox Switch(string text, bool value)
    {
        if (_card == null) Card(null); // so that the switch gets the color of its card
        return new CheckBox
        {
            Content = text, IsChecked = value, Style = StudioControls.Switch, Foreground = Foreground,
            Tag = Brush(_accent), Margin = new Thickness(0, 3, 0, 5),
        };
    }

    Button Choice(string text, bool selected, Action click, Color? color = null)
    {
        var accent = color ?? (_card == null ? FenceLook.Accents[0] : _accent);
        var b = new Button
        {
            Content = text, Style = StudioControls.Button, Padding = new Thickness(11, 4, 11, 4), Margin = new Thickness(0, 0, 5, 5),
            Foreground = Foreground,
            Background = Brush(selected ? Color.FromArgb(0x45, accent.R, accent.G, accent.B) : Color.FromArgb(0x14, 0xFF, 0xFF, 0xFF)),
            BorderBrush = selected ? Brush(accent) : Brushes.Transparent,
            FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
        };
        b.Click += (_, _) => click();
        return b;
    }

    static SolidColorBrush Brush(Color c) => new(c);
}
