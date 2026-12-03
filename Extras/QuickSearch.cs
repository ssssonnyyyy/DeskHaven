using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using DeskHaven.Fences;
using DeskHaven.Native;

namespace DeskHaven.Extras;

/// <summary>Global shortcut Ctrl+Alt+Space.</summary>
internal sealed class HotKey : IDisposable
{
    [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr hwnd, int id);

    readonly HwndSource _window;

    public HotKey(Action pressed)
    {
        _window = new HwndSource(new HwndSourceParameters("DeskHaven.HotKey") { ParentWindow = new IntPtr(-3) /* message only */ });
        _window.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
        {
            if (msg == 0x0312 /* WM_HOTKEY */) { handled = true; pressed(); }
            return IntPtr.Zero;
        });
        // fails quietly if another program owns the combination; the tray menu still opens the search
        RegisterHotKey(_window.Handle, 1, 0x0001 | 0x0002 | 0x4000 /* Alt, Ctrl, no repeat */, 0x20 /* space */);
    }

    public void Dispose()
    {
        UnregisterHotKey(_window.Handle, 1);
        _window.Dispose();
    }
}

internal sealed record SearchEntry(string Path, string Name, string Haven);

internal sealed class QuickSearch : Window
{
    static QuickSearch? _open;

    readonly List<SearchEntry> _all;
    readonly TextBox _box = new() { FontSize = 18, Padding = new Thickness(8, 6, 8, 6), BorderThickness = new Thickness(0) };
    readonly ListBox _results = new() { BorderThickness = new Thickness(0), Margin = new Thickness(0, 6, 0, 0), MaxHeight = 360 };
    bool _closing;

    public static void Toggle(Func<IEnumerable<(string Folder, string Title)>> havens)
    {
        if (_open != null) { _open.Shut(); return; }
        _open = new QuickSearch(Collect(havens()));
        _open.Closed += (_, _) => _open = null;
        _open.Show();
        _open.Activate();
        NativeMethods.SetForegroundWindow(new WindowInteropHelper(_open).Handle);
        _open._box.Focus();
    }

    static List<SearchEntry> Collect(IEnumerable<(string Folder, string Title)> havens)
    {
        var list = new List<SearchEntry>();
        foreach (var (folder, title) in havens)
        {
            try
            {
                if (!Directory.Exists(folder)) continue;
                foreach (var f in new DirectoryInfo(folder).EnumerateFileSystemInfos())
                    if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0)
                        list.Add(new SearchEntry(f.FullName, new FenceItem(f.FullName, f is DirectoryInfo, default, 0).DisplayName, title));
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        return list;
    }

    /// <summary>Lower is better, -1 = no match: start, word start, anywhere, letters in order.</summary>
    internal static int Score(string name, string query)
    {
        if (query.Length == 0) return 0;
        int at = name.IndexOf(query, StringComparison.CurrentCultureIgnoreCase);
        if (at == 0) return 0;
        if (at > 0) return !char.IsLetterOrDigit(name[at - 1]) ? 1 : 2;
        int i = 0;
        foreach (var c in name)
            if (i < query.Length && char.ToLowerInvariant(c) == char.ToLowerInvariant(query[i])) i++;
        return i == query.Length ? 3 : -1;
    }

    QuickSearch(List<SearchEntry> all)
    {
        _all = all;
        Title = "DeskHaven";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        var dark = new SolidColorBrush(Color.FromRgb(0x1E, 0x1E, 0x1E));
        var text = new SolidColorBrush(Color.FromRgb(0xEE, 0xEE, 0xEE));
        Background = dark;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        _box.Background = new SolidColorBrush(Color.FromRgb(0x2C, 0x2C, 0x2C));
        _box.Foreground = _box.CaretBrush = text;
        _results.Background = dark;
        _results.Foreground = text;
        ScrollViewer.SetHorizontalScrollBarVisibility(_results, ScrollBarVisibility.Disabled);

        // the usual light list highlight would hide the light text
        var item = new Style(typeof(ListBoxItem));
        var template = new ControlTemplate(typeof(ListBoxItem));
        var border = new FrameworkElementFactory(typeof(Border), "b");
        border.SetValue(Border.PaddingProperty, new Thickness(8, 4, 8, 4));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        border.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
        template.VisualTree = border;
        var selected = new Trigger { Property = ListBoxItem.IsSelectedProperty, Value = true };
        selected.Setters.Add(new Setter(Border.BackgroundProperty, new SolidColorBrush(Color.FromArgb(0x70, 0x5A, 0xA0, 0xFF)), "b"));
        template.Triggers.Add(selected);
        item.Setters.Add(new Setter(Control.TemplateProperty, template));
        _results.ItemContainerStyle = item;

        var panel = new StackPanel { Margin = new Thickness(10) };
        panel.Children.Add(_box);
        panel.Children.Add(_results);
        Content = new Border { BorderBrush = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55)), BorderThickness = new Thickness(1), Child = panel };

        var area = SystemParameters.WorkArea;
        Left = area.Left + (area.Width - Width) / 2;
        Top = area.Top + area.Height * 0.22;

        _box.TextChanged += (_, _) => Filter();
        _box.PreviewKeyDown += OnKey;
        _results.MouseLeftButtonUp += (_, _) => Run();
        Deactivated += (_, _) => Shut();
        Closing += (_, _) => _closing = true;
        Filter();
    }

    void Shut()
    {
        if (!_closing) Close();
    }

    void Filter()
    {
        var query = _box.Text.Trim();
        _results.Items.Clear();
        foreach (var e in _all.Select(e => (E: e, S: Score(e.Name, query))).Where(x => x.S >= 0)
                     .OrderBy(x => x.S).ThenByDescending(x => LaunchLog.LastOpened(x.E.Path)).ThenBy(x => x.E.Name)
                     .Take(8).Select(x => x.E))
        {
            var row = new DockPanel { Width = 470 };
            var icon = new Image { Source = ShellIcons.Get(e.Path, 32), Width = 24, Height = 24, Margin = new Thickness(0, 0, 10, 0) };
            var haven = new TextBlock { Text = e.Haven, Opacity = 0.55, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(icon, Dock.Left);
            DockPanel.SetDock(haven, Dock.Right);
            row.Children.Add(icon);
            row.Children.Add(haven);
            row.Children.Add(new TextBlock { Text = e.Name, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            _results.Items.Add(new ListBoxItem { Content = row, Tag = e });
        }
        if (_results.Items.Count > 0) _results.SelectedIndex = 0;
    }

    void OnKey(object sender, KeyEventArgs e)
    {
        int n = _results.Items.Count;
        if (e.Key == Key.Escape) Shut();
        else if (e.Key == Key.Enter) Run();
        else if (e.Key == Key.Down && n > 0) _results.SelectedIndex = (_results.SelectedIndex + 1) % n;
        else if (e.Key == Key.Up && n > 0) _results.SelectedIndex = (_results.SelectedIndex + n - 1) % n;
        else return;
        e.Handled = true;
    }

    void Run()
    {
        if (_results.SelectedItem is not ListBoxItem { Tag: SearchEntry entry }) return;
        Shut();
        LaunchLog.Open(entry.Path);
    }
}
