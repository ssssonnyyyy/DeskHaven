using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;
using DeskHaven.Fences;

namespace DeskHaven;

internal sealed class TrayIcon : IDisposable
{
    readonly NotifyIcon _icon;

    public TrayIcon(FenceManager manager, Action exit)
    {
        var menu = new ContextMenuStrip();
        var newFence = new ToolStripMenuItem("", null, (_, _) => manager.CreateFence(null));
        var newForFolder = new ToolStripMenuItem("", null, (_, _) => manager.CreateFenceForPickedFolder());
        var newMedia = new ToolStripMenuItem("", null, (_, _) => manager.CreateWidget("Media"));
        var newCalendar = new ToolStripMenuItem("", null, (_, _) => manager.CreateWidget("Calendar"));
        var widgets = new ToolStripMenuItem("");
        var extra = new[] { ("Inbox", "Eingang"), ("Clock", "Uhr"), ("Countdown", "Countdown"), ("Note", "Notiz"), ("System", "System"), ("Mixer", "Lautstärkemixer"), ("Devices", "Audioausgabe"), ("Brightness", "Bildschirmhelligkeit"), ("Combo", "Kombi-Haven (mehrere Bereiche)") }
            .Select(w => (Item: new ToolStripMenuItem("", null, (_, _) => manager.CreateWidget(w.Item1)), Text: w.Item2)).ToArray();
        widgets.DropDownItems.AddRange(extra.Select(x => (ToolStripItem)x.Item).ToArray());
        var search = new ToolStripMenuItem("", null, (_, _) => manager.OpenQuickSearch());
        var welcome = new ToolStripMenuItem("", null, (_, _) => manager.OpenWelcome());
        var lockAll = new ToolStripMenuItem("", null, (_, _) => manager.SetAllLocked(!manager.AllLocked));
        var grid = new ToolStripMenuItem("", null, (_, _) => manager.OpenGridEditor());
        var removed = new ToolStripMenuItem("");
        removed.DropDownItems.Add("-"); // makes the submenu arrow show up
        var sort = new ToolStripMenuItem("", null, (_, _) => manager.OpenSortWizard());
        var undoSort = new ToolStripMenuItem("", null, async (_, _) =>
        {
            if (System.Windows.MessageBox.Show(L.T("Alle verschobenen Einträge an ihren alten Platz zurücklegen und die neu erstellten, leeren Havens entfernen?"),
                    "DeskHaven", System.Windows.MessageBoxButton.YesNo, System.Windows.MessageBoxImage.Question,
                    System.Windows.MessageBoxResult.No) != System.Windows.MessageBoxResult.Yes) return;
            var (back, failed) = await Sorting.SortRun.UndoAsync(manager);
            System.Windows.MessageBox.Show(L.F("{0} Einträge liegen wieder an ihrem alten Platz.", back) +
                (failed > 0 ? "\n" + L.F("{0} konnten nicht zurückgelegt werden.", failed) : ""), "DeskHaven");
        });
        var settings = new ToolStripMenuItem("", null, (_, _) => manager.OpenSettings());
        var openRoot = new ToolStripMenuItem("", null, (_, _) => OpenFolder(FenceManager.Root));
        var quit = new ToolStripMenuItem("", null, (_, _) => exit());

        menu.Items.AddRange(new ToolStripItem[]
        {
            search, newFence, newForFolder, newMedia, newCalendar, widgets, grid, lockAll, removed, new ToolStripSeparator(),
            sort, undoSort, new ToolStripSeparator(),
            welcome, settings, openRoot, new ToolStripSeparator(), quit,
        });

        // Texts are set on every opening, so a language change applies right away.
        menu.Opening += (_, _) =>
        {
            welcome.Text = L.T("Willkommen / Einrichtung…");
            search.Text = L.T("Schnellsuche");
            search.ShortcutKeyDisplayString = manager.Settings.QuickSearch ? L.T("Strg+Alt+Leertaste") : "";
            widgets.Text = L.T("Weitere Widgets");
            foreach (var (item, text) in extra) item.Text = L.T(text);
            newFence.Text = L.T("Neues DeskHaven");
            newForFolder.Text = L.T("Neues DeskHaven für vorhandenen Ordner…");
            newMedia.Text = L.T("Neuer Media-Player");
            newCalendar.Text = L.T("Neuer Kalender");
            lockAll.Text = L.T("Alle DeskHavens sperren");
            grid.Text = L.T("Anordnen mit Raster…");
            removed.Text = L.T("Entfernte DeskHavens wiederherstellen");
            sort.Text = L.T("Desktop automatisch sortieren…");
            undoSort.Text = L.T("Letzte Sortierung rückgängig machen");
            undoSort.Visible = Sorting.SortLog.Exists;
            settings.Text = L.T("Einstellungen…");
            openRoot.Text = L.T("DeskHaven-Ordner öffnen");
            quit.Text = L.T("Beenden");

            lockAll.Checked = manager.AllLocked;
            removed.DropDownItems.Clear();
            if (manager.Removed.Count == 0)
            {
                removed.DropDownItems.Add(new ToolStripMenuItem(L.T("(keine)")) { Enabled = false });
                return;
            }
            foreach (var c in manager.Removed.ToList())
            {
                var title = string.Join(" | ", c.Tabs.Select(t => t.Title));
                var item = new ToolStripMenuItem($"{title}   ({c.RemovedAt:dd.MM. HH:mm})");
                item.Click += (_, _) => manager.RestoreFromTray(c);
                removed.DropDownItems.Add(item);
            }
        };

        _icon = new NotifyIcon
        {
            Icon = LoadIcon(),
            Text = "DeskHaven",
            ContextMenuStrip = menu,
            Visible = true,
        };
        _icon.DoubleClick += (_, _) => manager.OpenSettings();
    }

    static Icon LoadIcon()
    {
        using var stream = typeof(TrayIcon).Assembly.GetManifestResourceStream("DeskHaven.ico")!;
        return new Icon(stream, SystemInformation.SmallIconSize);
    }

    static void OpenFolder(string path)
    {
        Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe", $"\"{path}\"") { UseShellExecute = true });
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
    }
}
