using System;
using System.Linq;
using DeskHaven.Extras;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace DeskHaven.Fences;

/// <summary>Try design, color and opacity of one haven: every click shows on the haven itself at once.</summary>
internal sealed class LookWindow : Window
{
    static LookWindow? _open;

    readonly FenceWindow _fence;
    readonly FenceManager _manager;
    readonly StackPanel _panel = new() { Margin = new Thickness(16, 6, 16, 14) };
    readonly (string? Style, string? Color, int? Opacity, int? Icon, bool? Labels, bool? Bottom) _before;
    readonly (string Scroll, string? ScrollColor, (string, string, string, string, string, string) Player, string Bar) _beforeParts;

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
        var c = fence.Config;
        _before = (c.Style, c.Color, c.Opacity, c.IconSize, c.ShowLabels, c.TitleBottom);
        _beforeParts = (c.ScrollStyle, c.ScrollColor, (c.PlayerCover, c.PlayerArrange, c.PlayerText, c.PlayerButtons, c.PlayerArtist, c.PlayerSource), c.BarStyle);
        Title = L.T("Aussehen anpassen");
        Width = 340;
        SizeToContent = SizeToContent.Height;
        MaxHeight = SystemParameters.WorkArea.Height;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
        Foreground = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xED));
        Content = new ScrollViewer { Content = _panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Build();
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

        Head("Design");
        var styles = new WrapPanel();
        foreach (var (id, name) in FenceLook.Styles)
            styles.Children.Add(Choice(L.T(name), (c.Style ?? S.Style) == id, () => { c.Style = id; Changed(); }));
        _panel.Children.Add(styles);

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
        _panel.Children.Add(colors);

        Head("Deckkraft");
        var slider = PanelSlider.Apply(new Slider { Minimum = 0, Maximum = 100, Value = c.Opacity ?? S.Opacity, IsSnapToTickEnabled = true, TickFrequency = 1 });
        slider.ValueChanged += (_, _) => { c.Opacity = (int)slider.Value; Changed(false); };
        _panel.Children.Add(slider);

        if (!c.IsWidget)
        {
            Head("Symbole");
            var sizes = new WrapPanel();
            foreach (var (name, size) in FenceLook.IconSizes)
                sizes.Children.Add(Choice(L.T(name), (c.IconSize ?? S.IconSize) == size, () => { c.IconSize = size; Changed(); }));
            _panel.Children.Add(sizes);
            _panel.Children.Add(Check("Beschriftung anzeigen", c.ShowLabels ?? S.ShowLabels, v => c.ShowLabels = v));
        }
        _panel.Children.Add(Check("Titel unten statt oben anzeigen", c.TitleBottom ?? S.TitleBottom, v => c.TitleBottom = v));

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
            _panel.Children.Add(tints);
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
            _panel.Children.Add(presets);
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

        var buttons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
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

    void Options((string Id, string Name)[] options, string current, Action<string> set)
    {
        var row = new WrapPanel();
        foreach (var (id, name) in options)
            row.Children.Add(Choice(L.T(name), current == id, () => { set(id); Changed(); }));
        _panel.Children.Add(row);
    }

    void Head(string text) => _panel.Children.Add(new TextBlock
    {
        Text = L.T(text), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6),
    });

    CheckBox Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = L.T(text), IsChecked = value, Foreground = Foreground, Margin = new Thickness(0, 10, 0, 0) };
        box.Click += (_, _) => { set(box.IsChecked == true); Changed(false); };
        return box;
    }

    static Button Choice(string text, bool selected, Action click)
    {
        var b = new Button
        {
            Content = text, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 5, 5),
            BorderThickness = new Thickness(2), BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(0x5A, 0xA0, 0xFF)) : Brushes.Transparent,
            FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
        };
        b.Click += (_, _) => click();
        return b;
    }
}
