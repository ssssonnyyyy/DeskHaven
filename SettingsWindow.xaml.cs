using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using DeskHaven.Fences;
using Microsoft.Win32;

namespace DeskHaven;

public partial class SettingsWindow : Window
{
    readonly FenceManager _manager;
    bool _loading = true;

    GlobalSettings S => _manager.Settings;

    public SettingsWindow(FenceManager manager)
    {
        InitializeComponent();
        _manager = manager;

        foreach (var (id, name) in FenceLook.Styles)
            StyleBox.Items.Add(new ComboBoxItem { Content = L.T(name), Tag = id, IsSelected = id == S.Style });
        foreach (var (name, size) in FenceLook.IconSizes)
            IconBox.Items.Add(new ComboBoxItem { Content = L.T(name), Tag = size, IsSelected = size == S.IconSize });
        if (IconBox.SelectedIndex < 0) IconBox.SelectedIndex = 1;

        OpacitySlider.Value = S.Opacity;
        OpacityText.Text = $"{S.Opacity} %";
        LabelsBox.IsChecked = S.ShowLabels;
        TitleBottomBox.IsChecked = S.TitleBottom;
        DockBox.IsChecked = S.DockAtScreenEdge;
        DrawBox.IsChecked = S.DrawToCreate;
        SnapBox.IsChecked = S.SnapToFences;
        GridBox.IsChecked = S.SnapToGrid;
        OpacitySlider.Style = DeskHaven.Extras.PanelSlider.Style;
        ProtectBox.IsChecked = S.DeleteProtection;
        AutostartBox.IsChecked = Autostart.IsEnabled();
        SearchBox.IsChecked = S.QuickSearch;
        WallpaperBox.IsChecked = S.WallpaperColor;
        foreach (var (id, name) in L.Languages)
            LanguageBox.Items.Add(new ComboBoxItem { Content = id == "" ? L.T(name) : name, Tag = id, IsSelected = id == (S.Language ?? "") });
        if (LanguageBox.SelectedIndex < 0) LanguageBox.SelectedIndex = 0;
        BuildSwatches();
        _loading = false;
    }

    void Language_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_loading || LanguageBox.SelectedItem is not ComboBoxItem { Tag: string lang } || lang == (S.Language ?? "")) return;
        // Defer: the window is closed and reopened in the new language.
        Dispatcher.BeginInvoke(() => _manager.SetLanguage(lang));
    }

    void BuildSwatches()
    {
        Swatches.Children.Clear();
        foreach (var (name, hex) in FenceLook.Palette)
            Swatches.Children.Add(Swatch(L.T(name), FenceLook.ParseColor(hex, Colors.Black),
                string.Equals(hex, S.Color, StringComparison.OrdinalIgnoreCase), () => SetColor(hex)));

        bool custom = !FenceLook.Palette.Any(p => string.Equals(p.Hex, S.Color, StringComparison.OrdinalIgnoreCase));
        var more = Swatch(L.T("Eigene Farbe…"), FenceLook.ParseColor(S.Color, Colors.Black), custom, PickColor);
        ((Border)more).Child = new TextBlock
        {
            Text = "+", FontSize = 16, Foreground = Brushes.White,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        Swatches.Children.Add(more);
    }

    static FrameworkElement Swatch(string tip, Color color, bool selected, Action onClick)
    {
        var b = new Border
        {
            Width = 28, Height = 28, Margin = new Thickness(0, 0, 6, 6), CornerRadius = new CornerRadius(14),
            Background = new SolidColorBrush(color), Cursor = Cursors.Hand, ToolTip = tip,
            BorderThickness = new Thickness(selected ? 3 : 1),
            BorderBrush = selected ? Brushes.White : new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xFF, 0xFF)),
        };
        b.MouseLeftButtonUp += (_, _) => onClick();
        return b;
    }

    void SetColor(string hex)
    {
        S.Color = hex;
        _manager.ApplySettings();
        BuildSwatches();
    }

    void PickColor()
    {
        var c = FenceLook.ParseColor(S.Color, Colors.Black);
        using var dlg = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true, AnyColor = true, Color = System.Drawing.Color.FromArgb(c.R, c.G, c.B),
        };
        if (dlg.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            SetColor(FenceLook.ToHex(Color.FromRgb(dlg.Color.R, dlg.Color.G, dlg.Color.B)));
    }

    void Grid_Click(object sender, RoutedEventArgs e) => _manager.OpenGridEditor();

    void AnyChanged(object sender, RoutedEventArgs e)
    {
        if (_loading) return;
        if (StyleBox.SelectedItem is ComboBoxItem { Tag: string style }) S.Style = style;
        if (IconBox.SelectedItem is ComboBoxItem { Tag: int size }) S.IconSize = size;
        S.ShowLabels = LabelsBox.IsChecked == true;
        S.TitleBottom = TitleBottomBox.IsChecked == true;
        S.DockAtScreenEdge = DockBox.IsChecked == true;
        S.DrawToCreate = DrawBox.IsChecked == true;
        S.SnapToFences = SnapBox.IsChecked == true;
        if (sender == GridBox) S.SnapToGrid = GridBox.IsChecked == true; // the edit mode panel can change it too
        S.DeleteProtection = ProtectBox.IsChecked == true;
        S.QuickSearch = SearchBox.IsChecked == true;
        S.WallpaperColor = WallpaperBox.IsChecked == true;
        _manager.ApplySettings();
    }

    void OpacitySlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (OpacityText == null) return;
        OpacityText.Text = $"{(int)OpacitySlider.Value} %";
        if (_loading) return;
        S.Opacity = (int)OpacitySlider.Value;
        _manager.ApplySettings();
    }

    void ResetOverrides_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, L.T("Alle DeskHavens übernehmen wieder Design, Farbe, Deckkraft, Symbolgröße und Beschriftung von hier. Was du einzeln eingestellt hast, geht dabei verloren.\n\nFortfahren?"), "DeskHaven",
                MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes)
            _manager.ResetOverrides();
    }

    void Autostart_Click(object sender, RoutedEventArgs e)
    {
        bool on = AutostartBox.IsChecked == true;
        try
        {
            Autostart.Set(on);
            S.Autostart = on;
            _manager.SaveSoon();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            AutostartBox.IsChecked = Autostart.IsEnabled();
            MessageBox.Show(this, L.T("Der Autostart konnte nicht geändert werden.\n\n") + ex.Message, "DeskHaven");
        }
    }

    void OpenRoot_Click(object sender, RoutedEventArgs e)
    {
        Directory.CreateDirectory(FenceManager.Root);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{FenceManager.Root}\"") { UseShellExecute = true });
    }

    void Sort_Click(object sender, RoutedEventArgs e) => _manager.OpenSortWizard();

    void Close_Click(object sender, RoutedEventArgs e) => Close();
}

/// <summary>Start with Windows via the current user's Run key.</summary>
internal static class Autostart
{
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    const string ValueName = "DeskHaven";

    public static bool IsEnabled()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string;
    }

    public static void Set(bool on)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (on) key.SetValue(ValueName, $"\"{Environment.ProcessPath}\"");
        else key.DeleteValue(ValueName, false);
    }
}
