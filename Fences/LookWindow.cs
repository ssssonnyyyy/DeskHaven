using System;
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
        Title = L.T("Aussehen anpassen");
        Width = 340;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
        Foreground = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xED));
        Content = _panel;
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
        var slider = new Slider { Minimum = 0, Maximum = 100, Value = c.Opacity ?? S.Opacity, IsSnapToTickEnabled = true, TickFrequency = 1 };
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

        var buttons = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
        buttons.Children.Add(Choice(L.T("Fertig"), false, Close));
        buttons.Children.Add(Choice(L.T("Rückgängig"), false, () =>
        {
            (c.Style, c.Color, c.Opacity, c.IconSize, c.ShowLabels, c.TitleBottom) = _before;
            Changed();
        }));
        buttons.Children.Add(Choice(L.T("Standard"), false, () =>
        {
            (c.Style, c.Color, c.Opacity, c.IconSize, c.ShowLabels, c.TitleBottom) = (null, null, null, null, null, null);
            Changed();
        }));
        _panel.Children.Add(buttons);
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
