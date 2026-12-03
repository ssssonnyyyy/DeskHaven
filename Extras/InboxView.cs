using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Fences;
using DeskHaven.Native;
using DeskHaven.Sorting;

namespace DeskHaven.Extras;

/// <summary>
/// Lists what is new in Downloads and on the desktop and suggests a haven for it.
/// Nothing is ever moved without a click.
/// </summary>
internal sealed class InboxView : Grid, IDisposable
{
    const int Days = 7, Max = 30;

    static readonly string[] Unfinished = { ".crdownload", ".part", ".partial", ".tmp", ".download", ".opdownload" };

    readonly Func<List<(string Folder, string Title)>> _havens;
    readonly StackPanel _list = new() { Margin = new Thickness(0, 0, 10, 0) };
    readonly List<FileSystemWatcher> _watchers = new();
    readonly DispatcherTimer _later;
    (string From, string To)? _last;

    static string IgnorePath => Path.Combine(LayoutStore.Dir, "inbox-ignored.json");

    static IEnumerable<string> Sources() => new[]
    {
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"),
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
    }.Where(Directory.Exists);

    public InboxView(Func<List<(string Folder, string Title)>> havens)
    {
        _havens = havens;
        Margin = new Thickness(8, 4, 4, 8);
        Background = Brushes.Transparent;
        var scroll = new ScrollViewer
        {
            Content = _list, Focusable = false,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        scroll.SetResourceReference(Control.TemplateProperty, "HavenScrollViewer");
        Children.Add(scroll);

        _later = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _later.Tick += (_, _) => { _later.Stop(); Render(); };
        foreach (var dir in Sources())
        {
            try
            {
                var w = new FileSystemWatcher(dir) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName };
                FileSystemEventHandler changed = (_, _) => Dispatcher.BeginInvoke(Soon);
                w.Created += changed;
                w.Deleted += changed;
                w.Renamed += (_, _) => Dispatcher.BeginInvoke(Soon);
                w.EnableRaisingEvents = true;
                _watchers.Add(w);
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        // after the fence is loaded the other havens exist, so suggestions find them
        Loaded += (_, _) => Soon();
    }

    void Soon()
    {
        _later.Stop();
        _later.Start();
    }

    static HashSet<string> Ignored()
    {
        try
        {
            if (File.Exists(IgnorePath))
                return new HashSet<string>(JsonSerializer.Deserialize<string[]>(File.ReadAllText(IgnorePath))!, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception ex) { Log.Error(ex); }
        return new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    void Ignore(string path)
    {
        var set = Ignored();
        set.Add(path);
        try
        {
            Directory.CreateDirectory(LayoutStore.Dir);
            File.WriteAllText(IgnorePath, JsonSerializer.Serialize(set.Where(p => File.Exists(p) || Directory.Exists(p))));
        }
        catch (Exception ex) { Log.Error(ex); }
        Render();
    }

    static List<FileSystemInfo> Recent()
    {
        var ignored = Ignored();
        var since = DateTime.UtcNow.AddDays(-Days);
        var result = new List<FileSystemInfo>();
        foreach (var dir in Sources())
        {
            try
            {
                result.AddRange(new DirectoryInfo(dir).EnumerateFileSystemInfos().Where(f =>
                    (f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) == 0 &&
                    f.CreationTimeUtc >= since && !ignored.Contains(f.FullName) &&
                    !Unfinished.Contains(f.Extension.ToLowerInvariant())));
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        return result.OrderByDescending(f => f.CreationTimeUtc).Take(Max).ToList();
    }

    /// <summary>The haven whose title matches the group the sort assistant would choose.</summary>
    static (string Folder, string Title)? Suggest(FileSystemInfo f, List<(string Folder, string Title)> havens)
    {
        var item = new SortItem
        {
            Path = f.FullName, IsDirectory = f is DirectoryInfo,
            Name = f.Extension.ToLowerInvariant() is ".lnk" or ".url" ? Path.GetFileNameWithoutExtension(f.Name) : f.Name,
        };
        Classifier.ClassifyOffline(item);
        foreach (var wanted in new[] { item.Group, Classifier.SectionName(item.Section) })
            foreach (var h in havens)
                if (string.Equals(h.Title, wanted, StringComparison.CurrentCultureIgnoreCase)) return h;
        return null;
    }

    void Render()
    {
        _list.Children.Clear();
        if (_last is var (from, to) && (File.Exists(to) || Directory.Exists(to)))
            _list.Children.Add(SmallButton(L.F("„{0}“ zurückholen", Path.GetFileName(to)), () => Undo(from, to)));

        var havens = _havens().Where(h => Directory.Exists(h.Folder)).ToList();
        var recent = Recent();
        if (recent.Count == 0)
        {
            var empty = WidgetUi.Text(12, 0.65);
            empty.Text = L.F("Nichts Neues in Downloads und auf dem Desktop (letzte {0} Tage).", Days);
            empty.TextWrapping = TextWrapping.Wrap;
            empty.Margin = new Thickness(4, 12, 4, 0);
            _list.Children.Add(empty);
            return;
        }
        foreach (var f in recent) _list.Children.Add(Row(f, havens));
    }

    FrameworkElement Row(FileSystemInfo f, List<(string Folder, string Title)> havens)
    {
        var name = WidgetUi.Text(12.5, 1);
        name.Text = f.Name;
        name.Cursor = System.Windows.Input.Cursors.Hand;
        name.ToolTip = f.FullName;
        name.MouseLeftButtonUp += (_, _) => LaunchLog.Open(f.FullName);

        var actions = new WrapPanel { Margin = new Thickness(0, 2, 0, 0) };
        if (Suggest(f, havens) is var (folder, title))
            actions.Children.Add(SmallButton("→ " + title, () => Move(f.FullName, folder)));
        Button? other = null;
        other = SmallButton(L.T("Wohin?"), () =>
        {
            var menu = new ContextMenu { PlacementTarget = other };
            foreach (var h in havens)
            {
                var entry = new MenuItem { Header = h.Title.Replace("_", "__") };
                entry.Click += (_, _) => Move(f.FullName, h.Folder);
                menu.Items.Add(entry);
            }
            menu.IsOpen = true;
        });
        actions.Children.Add(other);
        actions.Children.Add(SmallButton("✕", () => Ignore(f.FullName)));

        var texts = new StackPanel();
        texts.Children.Add(name);
        texts.Children.Add(actions);
        var icon = new Image { Source = ShellIcons.Get(f.FullName, 32), Width = 28, Height = 28, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Top };
        var dock = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        dock.Children.Add(icon);
        dock.Children.Add(texts);
        var card = new Border { Child = dock, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 1, 0, 1) };
        card.SetResourceReference(Border.CornerRadiusProperty, "ItemCorner");
        card.SetResourceReference(Border.BackgroundProperty, "ScrollTrackBrush");
        return card;
    }

    static Button SmallButton(string text, Action click)
    {
        var label = WidgetUi.Text(11, 1);
        label.Text = text;
        label.SetResourceReference(TextBlock.ForegroundProperty, "PlayForeground");
        var b = new Button { Content = label, Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 4, 2), HorizontalAlignment = HorizontalAlignment.Left };
        b.SetResourceReference(StyleProperty, "HavenTextButton");
        b.Click += (_, _) => click();
        return b;
    }

    void Move(string path, string folder)
    {
        try
        {
            var to = Path.Combine(folder, Path.GetFileName(path));
            for (int i = 2; File.Exists(to) || Directory.Exists(to); i++)
                to = Path.Combine(folder, $"{Path.GetFileNameWithoutExtension(path)} ({i}){Path.GetExtension(path)}");
            MoveEntry(path, to);
            _last = (path, to);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            MessageBox.Show(ex.Message, "DeskHaven");
        }
        Render();
    }

    void Undo(string from, string to)
    {
        try
        {
            if (!File.Exists(from) && !Directory.Exists(from)) MoveEntry(to, from);
            _last = null;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            MessageBox.Show(ex.Message, "DeskHaven");
        }
        Render();
    }

    static void MoveEntry(string from, string to)
    {
        if (Directory.Exists(from)) Directory.Move(from, to); // same drive only; otherwise it reports the error
        else File.Move(from, to);
    }

    public void Dispose()
    {
        _later.Stop();
        foreach (var w in _watchers) w.Dispose();
        _watchers.Clear();
    }
}
