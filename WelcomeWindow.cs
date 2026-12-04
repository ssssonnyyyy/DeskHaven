using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DeskHaven.Fences;

namespace DeskHaven;

/// <summary>
/// First start (and later from the tray menu): pick the default look with a sample haven that follows
/// every click, and switch the main features on or off. Changes apply at once.
/// </summary>
internal sealed class WelcomeWindow : Window
{
    readonly FenceManager _manager;
    readonly Grid _preview = new() { Height = 170 };
    readonly StackPanel _choices = new();

    GlobalSettings S => _manager.Settings;

    public WelcomeWindow(FenceManager manager)
    {
        _manager = manager;
        Title = L.T("Willkommen bei DeskHaven");
        Width = 460;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 13;
        Background = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
        Foreground = new SolidColorBrush(Color.FromRgb(0xED, 0xED, 0xED));

        var panel = new StackPanel { Margin = new Thickness(20, 12, 20, 16) };
        panel.Children.Add(new TextBlock
        {
            Text = L.T("So sollen deine DeskHavens aussehen. Jeder Klick ist sofort in der Vorschau zu sehen; ändern kannst du alles auch später."),
            TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10),
        });
        var backdrop = new LinearGradientBrush(Color.FromRgb(0x1D, 0x3B, 0x5C), Color.FromRgb(0x5A, 0x2E, 0x52), 35);
        panel.Children.Add(new Border { Background = backdrop, Padding = new Thickness(20, 14, 20, 14), Child = _preview });
        panel.Children.Add(_choices);

        Head(panel, "Verhalten");
        panel.Children.Add(Check("Schnellsuche mit Strg+Alt+Leertaste", S.QuickSearch, v => { S.QuickSearch = v; _manager.ApplySettings(); }));
        panel.Children.Add(Check("Farbe passend zum Hintergrundbild", S.WallpaperColor, v => { S.WallpaperColor = v; _manager.ApplySettings(); Build(); }));
        panel.Children.Add(Check("Auf dem Desktop aufziehen erstellt ein DeskHaven", S.DrawToCreate, v => { S.DrawToCreate = v; _manager.ApplySettings(); }));
        var autostart = Check("Mit Windows starten", Autostart.IsEnabled(), _ => { });
        autostart.Click += (_, _) =>
        {
            try
            {
                Autostart.Set(autostart.IsChecked == true);
                S.Autostart = autostart.IsChecked == true;
                _manager.SaveSoon();
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                autostart.IsChecked = Autostart.IsEnabled();
            }
        };
        panel.Children.Add(autostart);

        var buttons = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
        buttons.Children.Add(Choice(L.T("Fertig"), false, Close));
        buttons.Children.Add(Choice(L.T("Desktop automatisch sortieren…"), false, () => { Close(); _manager.OpenSortWizard(); }));
        panel.Children.Add(buttons);
        // small screens or large scaling: scroll instead of losing the buttons
        MaxHeight = SystemParameters.WorkArea.Height;
        Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        Build();
    }

    /// <summary>Preview and look buttons, rebuilt after every choice.</summary>
    void Build()
    {
        string color = _manager.WallpaperHex ?? S.Color;
        var look = FenceLook.Build(S.Style, FenceLook.ParseColor(color, Colors.Black), S.Opacity);

        var title = new Border
        {
            Background = look.TitleBackground, CornerRadius = look.TitleCorners, Margin = look.TitleMargin,
            Height = look.TitleRowHeight,
            Child = new TextBlock
            {
                Text = look.Uppercase ? L.T("Beispiel").ToUpper() : L.T("Beispiel"), Foreground = look.TitleForeground,
                FontWeight = look.TitleWeight, FontSize = look.TitleFontSize,
                HorizontalAlignment = look.TitleAlign, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 10, 0),
            },
        };
        var icons = new WrapPanel { Margin = new Thickness(8) };
        foreach (var (name, file) in new[] { ("Editor", "notepad.exe"), ("Explorer", @"..\explorer.exe"), ("Terminal", "cmd.exe") })
        {
            var item = new StackPanel { Width = Math.Max(76, S.IconSize + 36), Margin = new Thickness(2) };
            var path = System.IO.Path.GetFullPath(System.IO.Path.Combine(Environment.SystemDirectory, file));
            item.Children.Add(new Image { Source = Native.ShellIcons.Get(path, S.IconSize * 2), Width = S.IconSize, Height = S.IconSize });
            if (S.ShowLabels)
                item.Children.Add(new TextBlock { Text = name, Foreground = look.Text, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 3, 0, 0) });
            icons.Children.Add(item);
        }
        var dock = new DockPanel();
        DockPanel.SetDock(title, S.TitleBottom ? Dock.Bottom : Dock.Top);
        if (S.TitleBottom) look.FlipTitle();
        title.CornerRadius = look.TitleCorners;
        title.Margin = look.TitleMargin;
        dock.Children.Add(title);
        dock.Children.Add(icons);
        _preview.Children.Clear();
        _preview.Children.Add(new Border
        {
            Background = look.Background, BorderBrush = look.Border, BorderThickness = look.BorderThickness,
            CornerRadius = look.Outer, Child = dock,
        });

        _choices.Children.Clear();
        Head(_choices, "Design");
        var styles = new WrapPanel();
        foreach (var (id, name) in FenceLook.Styles)
            styles.Children.Add(Choice(L.T(name), S.Style == id, () => { S.Style = id; Changed(); }));
        _choices.Children.Add(styles);

        Head(_choices, "Farbe");
        var colors = new WrapPanel();
        foreach (var (name, hex) in FenceLook.Palette)
        {
            bool selected = string.Equals(hex, S.Color, StringComparison.OrdinalIgnoreCase);
            var dot = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 7, 5),
                Background = new SolidColorBrush(FenceLook.ParseColor(hex, Colors.Black)), Cursor = Cursors.Hand, ToolTip = L.T(name),
                BorderThickness = new Thickness(selected ? 3 : 1), BorderBrush = selected ? Brushes.White : Brushes.Gray,
            };
            dot.MouseLeftButtonUp += (_, _) => { S.Color = hex; Changed(); };
            colors.Children.Add(dot);
        }
        _choices.Children.Add(colors);

        Head(_choices, "Deckkraft");
        var slider = DeskHaven.Extras.PanelSlider.Apply(new Slider { Minimum = 0, Maximum = 100, Value = S.Opacity, IsSnapToTickEnabled = true, TickFrequency = 1 });
        // rebuilding while dragging would take the slider away from the mouse: only the preview follows
        slider.ValueChanged += (_, _) =>
        {
            S.Opacity = (int)slider.Value;
            _manager.ApplySettings();
            var now = FenceLook.Build(S.Style, FenceLook.ParseColor(_manager.WallpaperHex ?? S.Color, Colors.Black), S.Opacity);
            ((Border)_preview.Children[0]).Background = now.Background;
        };
        _choices.Children.Add(slider);

        Head(_choices, "Symbole");
        var sizes = new WrapPanel();
        foreach (var (name, size) in FenceLook.IconSizes)
            sizes.Children.Add(Choice(L.T(name), S.IconSize == size, () => { S.IconSize = size; Changed(); }));
        _choices.Children.Add(sizes);
        _choices.Children.Add(Check("Beschriftung anzeigen", S.ShowLabels, v => { S.ShowLabels = v; Changed(); }));
        _choices.Children.Add(Check("Titel unten statt oben anzeigen", S.TitleBottom, v => { S.TitleBottom = v; Changed(); }));
    }

    void Changed()
    {
        _manager.ApplySettings();
        Build();
    }

    static void Head(Panel parent, string text) => parent.Children.Add(new TextBlock
    {
        Text = L.T(text), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 6),
    });

    CheckBox Check(string text, bool value, Action<bool> set)
    {
        var box = new CheckBox { Content = L.T(text), IsChecked = value, Foreground = Foreground, Margin = new Thickness(0, 6, 0, 0) };
        box.Click += (_, _) => set(box.IsChecked == true);
        return box;
    }

    static Button Choice(string text, bool selected, Action click)
    {
        var b = new Button
        {
            Content = text, Padding = new Thickness(10, 3, 10, 3), Margin = new Thickness(0, 0, 6, 5),
            BorderThickness = new Thickness(2), BorderBrush = selected ? new SolidColorBrush(Color.FromRgb(0x5A, 0xA0, 0xFF)) : Brushes.Transparent,
            FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal,
        };
        b.Click += (_, _) => click();
        return b;
    }
}
