using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using DeskHaven.Fences;
using DeskHaven.Native;

namespace DeskHaven.Sorting;

/// <summary>Step-by-step: scan the desktop, then games, programs and files, one decision each.</summary>
public partial class SortWizard : Window
{
    enum Page { Intro, Busy, Section, Result }

    sealed class SectionState
    {
        public SortSection Section;
        public List<SortItem> Items = new();
        public SortMode Mode;
        public bool Merge = true;
        public string Outcome = "";
    }

    readonly FenceManager _manager;
    readonly CancellationTokenSource _cts = new();
    readonly List<SectionState> _sections = new();
    SortRun? _run;
    Page _page = Page.Intro;
    int _index;
    bool _updatingMode;
    string _onlineNote = "";

    /// <summary>Group names offered in the combo boxes of the current section.</summary>
    public ObservableCollection<string> GroupOptions { get; } = new();

    public SortWizard(FenceManager manager)
    {
        InitializeComponent();
        _manager = manager;
        DataContext = this;
        Closed += (_, _) =>
        {
            _cts.Cancel();
            try { _run?.Finish(); } catch (Exception ex) { Log.Error(ex); }
        };
        BuildHavenChecks(false);
        Show(Page.Intro);
    }

    void BuildHavenChecks(bool checkAll)
    {
        HavenChecks.Children.Clear();
        foreach (var (id, title, folders) in _manager.ManagedHavens())
        {
            int count = folders.Sum(f => { try { return System.IO.Directory.EnumerateFileSystemEntries(f).Count(); } catch { return 0; } });
            HavenChecks.Children.Add(new CheckBox
            {
                Content = $"{title}  ({count})", Tag = (id, title, folders), IsChecked = checkAll,
                Margin = new Thickness(0, 2, 18, 2),
            });
        }
        ResortPanel.Visibility = HavenChecks.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    List<(string Id, string Title, List<string> Folders)> CheckedHavens() =>
        HavenChecks.Children.OfType<CheckBox>().Where(c => c.IsChecked == true)
            .Select(c => ((string, string, List<string>))c.Tag).ToList();

    void Resort_Click(object sender, RoutedEventArgs e)
    {
        _sections.Clear();
        _run = null;
        _onlineNote = "";
        BuildHavenChecks(true);
        ResortBtn.Visibility = Visibility.Collapsed;
        Show(Page.Intro);
    }

    // ------------------------------------------------------------------ pages

    void Show(Page page)
    {
        _page = page;
        IntroPage.Visibility = page == Page.Intro ? Visibility.Visible : Visibility.Collapsed;
        ProgressPage.Visibility = page == Page.Busy ? Visibility.Visible : Visibility.Collapsed;
        SectionPage.Visibility = page == Page.Section ? Visibility.Visible : Visibility.Collapsed;
        ResultPage.Visibility = page == Page.Result ? Visibility.Visible : Visibility.Collapsed;
        SkipBtn.Visibility = page == Page.Section ? Visibility.Visible : Visibility.Collapsed;
        // while busy there is nothing to click: hide the buttons instead of showing them greyed out
        PrimaryBtn.Visibility = page == Page.Busy ? Visibility.Hidden : Visibility.Visible;
        CloseBtn.Visibility = page is Page.Result or Page.Busy ? Visibility.Collapsed : Visibility.Visible;
        PrimaryBtn.Content = page switch
        {
            Page.Intro => L.T("Desktop analysieren"),
            Page.Result => L.T("Schließen"),
            _ => PrimaryBtn.Content,
        };
        BuildStepBar();
    }

    void BuildStepBar()
    {
        StepBar.Children.Clear();
        var steps = new List<(string Text, bool Active, bool Done)> { (L.T("Start"), _page == Page.Intro, _page != Page.Intro) };
        for (int i = 0; i < _sections.Count; i++)
        {
            var s = _sections[i];
            bool active = _page == Page.Section && i == _index;
            bool done = _page == Page.Result || (_page != Page.Intro && i < _index);
            steps.Add(($"{Classifier.SectionName(s.Section)} ({s.Items.Count})", active, done));
        }
        steps.Add((L.T("Fertig"), _page == Page.Result, false));

        foreach (var (text, active, done) in steps)
        {
            if (StepBar.Children.Count > 0)
                StepBar.Children.Add(new TextBlock { Text = "›", Margin = new Thickness(8, 0, 8, 0), Foreground = Brushes.Gray, VerticalAlignment = VerticalAlignment.Center });
            StepBar.Children.Add(new Border
            {
                CornerRadius = new CornerRadius(11), Padding = new Thickness(10, 3, 10, 3),
                Background = new SolidColorBrush(active ? Color.FromRgb(0x3A, 0x6E, 0xA5) : Color.FromRgb(0x2D, 0x2D, 0x2D)),
                Child = new TextBlock
                {
                    Text = (done ? "✓ " : "") + text,
                    Foreground = active || done ? Brushes.White : new SolidColorBrush(Color.FromRgb(0x9A, 0x9A, 0x9A)),
                },
            });
        }
    }

    void Busy(string text, string hint = "", int done = -1, int total = 0)
    {
        if (_page != Page.Busy) Show(Page.Busy);
        ProgressText.Text = text;
        ProgressHint.Text = hint;
        Progress.IsIndeterminate = total <= 0;
        if (total > 0) { Progress.Maximum = total; Progress.Value = Math.Max(0, done); }
    }

    // ------------------------------------------------------------------ scanning

    async Task ScanAsync()
    {
        bool online = OnlineBox.IsChecked == true, includePublic = PublicBox.IsChecked == true;
        var resort = CheckedHavens();
        var havenFolders = resort.SelectMany(h => h.Folders.Select(f => (f, h.Title))).ToList();
        _sections.Clear();
        Busy(L.T("Desktop wird gelesen…"));
        List<SortItem> items;
        try
        {
            items = await Task.Run(() =>
            {
                var list = DesktopScanner.Scan(includePublic, havenFolders);
                foreach (var it in list) Classifier.ClassifyOffline(it);
                return list;
            });
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            MessageBox.Show(this, L.T("Der Desktop konnte nicht gelesen werden.") + "\n\n" + ex.Message, "DeskHaven");
            Show(Page.Intro);
            return;
        }

        if (online && items.Any(i => i.NeedsGenre || i.MaybeGame))
        {
            var progress = new Progress<(int Done, int Total)>(p =>
                Busy(L.T("Spiele werden online erkannt…"), L.F("{0} von {1}", p.Done, p.Total), p.Done, p.Total));
            try
            {
                await Classifier.ClassifyOnlineAsync(items, progress, _cts.Token);
            }
            catch (OperationCanceledException) { return; }
            catch (Exception ex)
            {
                Log.Error(ex);
                _onlineNote = L.T("Die Online-Erkennung war nicht erreichbar. Genres stammen nur aus der eingebauten Liste.");
            }
        }

        foreach (var it in items.Where(i => i.FromHaven != null))
            it.Source = (it.Source.Length > 0 ? it.Source + " · " : "") + L.F("aus „{0}“", it.FromHaven!);

        foreach (SortSection s in Enum.GetValues(typeof(SortSection)))
        {
            var list = items.Where(i => i.Section == s).OrderBy(i => i.Group).ThenBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (list.Count == 0) continue;
            _sections.Add(new SectionState
            {
                Section = s, Items = list,
                Mode = s switch { SortSection.Programs => SortMode.Tabs, _ => SortMode.PerGroup },
            });
            foreach (var it in list) it.PropertyChanged += Item_Changed;
        }

        if (_sections.Count == 0)
        {
            ResultTitle.Text = L.T("Dein Desktop ist schon aufgeräumt");
            bool canResort = _manager.ManagedHavens().Count > 0;
            ResultText.Text = canResort
                ? L.T("Auf dem Desktop liegt nichts mehr. Du kannst aber den Inhalt deiner Havens neu sortieren lassen.")
                : L.T("Es gibt nichts zu sortieren.");
            UndoBtn.Visibility = Visibility.Collapsed;
            ResortBtn.Visibility = canResort ? Visibility.Visible : Visibility.Collapsed;
            Show(Page.Result);
            return;
        }

        _run = new SortRun(_manager, resort.Select(h => h.Id));
        _index = 0;
        ShowSection();
        _ = LoadIconsAsync(items);
    }

    async Task LoadIconsAsync(List<SortItem> items)
    {
        foreach (var it in items)
        {
            if (_cts.IsCancellationRequested) return;
            try { it.Icon = ShellIcons.Get(it.Path, 32); } catch { }
            await Dispatcher.Yield(DispatcherPriority.Background);
        }
    }

    // ------------------------------------------------------------------ sections

    SectionState Current => _sections[_index];

    void ShowSection()
    {
        var s = Current;
        string other = Classifier.OtherGroup(s.Section), name = Classifier.SectionName(s.Section);
        (string title, string hint, string per) = s.Section switch
        {
            SortSection.Games => (L.F("{0} Spiele gefunden", s.Items.Count),
                L.T("Nach Genre sortiert. Passt etwas nicht, wähl rechts eine andere Gruppe oder tipp einen eigenen Namen ein."),
                L.T("Ein Haven pro Genre")),
            SortSection.Programs => (L.F("{0} Programme gefunden", s.Items.Count),
                L.T("Nach Zweck sortiert. Passt etwas nicht, wähl rechts eine andere Gruppe oder tipp einen eigenen Namen ein."),
                L.T("Ein Haven pro Kategorie")),
            _ => (L.F("{0} Dateien und Ordner gefunden", s.Items.Count),
                L.T("Nach Dateityp sortiert. Passt etwas nicht, wähl rechts eine andere Gruppe oder tipp einen eigenen Namen ein."),
                L.T("Ein Haven pro Dateityp")),
        };
        SectionTitle.Text = title;
        SectionHint.Text = s.Section == SortSection.Games && _onlineNote.Length > 0 ? hint + "\n" + _onlineNote : hint;

        _updatingMode = true;
        ModePerGroup.Content = per;
        ModeTabs.Content = L.F("Ein Haven „{0}“ mit einem Tab pro Gruppe", name);
        ModeSingle.Content = L.F("Alles in ein Haven „{0}“", name);
        ModeSkip.Content = L.T("Nicht sortieren");
        MergeBox.Content = L.F("Gruppen mit nur einem Eintrag unter „{0}“ zusammenfassen", other);
        ModePerGroup.IsChecked = s.Mode == SortMode.PerGroup;
        ModeTabs.IsChecked = s.Mode == SortMode.Tabs;
        ModeSingle.IsChecked = s.Mode == SortMode.Single;
        ModeSkip.IsChecked = s.Mode == SortMode.Skip;
        MergeBox.IsChecked = s.Merge;
        _updatingMode = false;

        GroupOptions.Clear();
        foreach (var g in Classifier.GroupNames(s.Section).Concat(s.Items.Select(i => i.Group)).Distinct()) GroupOptions.Add(g);
        ItemsList.ItemsSource = s.Items;
        Show(Page.Section);
        UpdatePreview();
    }

    void Mode_Changed(object sender, RoutedEventArgs e)
    {
        if (_updatingMode || _page != Page.Section) return;
        Current.Mode = ModePerGroup.IsChecked == true ? SortMode.PerGroup
            : ModeTabs.IsChecked == true ? SortMode.Tabs
            : ModeSingle.IsChecked == true ? SortMode.Single : SortMode.Skip;
        Current.Merge = MergeBox.IsChecked == true;
        UpdatePreview();
    }

    void Item_Changed(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SortItem.Group) or nameof(SortItem.Include) && _page == Page.Section)
        {
            if (sender is SortItem it && !string.IsNullOrWhiteSpace(it.Group) && !GroupOptions.Contains(it.Group))
                GroupOptions.Add(it.Group);
            UpdatePreview();
        }
    }

    void UpdatePreview()
    {
        var s = Current;
        Preview.Children.Clear();
        var plan = SortRun.Plan(s.Section, s.Items, s.Mode, s.Merge);
        if (plan.Count == 0)
        {
            Preview.Children.Add(Chip(s.Mode == SortMode.Skip ? L.T("Dieser Schritt wird übersprungen.") : L.T("Nichts ausgewählt.")));
        }
        foreach (var (title, tabs) in plan)
        {
            string text = tabs.Count == 1
                ? $"▣ {title}  ·  {tabs[0].Items.Count}"
                : $"▣ {title}:  " + string.Join("  |  ", tabs.Select(t => $"{t.Group} {t.Items.Count}"));
            Preview.Children.Add(Chip(text));
        }
        bool skip = s.Mode == SortMode.Skip || plan.Count == 0;
        bool last = _index == _sections.Count - 1;
        PrimaryBtn.Content = skip
            ? (last ? L.T("Abschließen") : L.T("Weiter"))
            : (last ? L.F("{0} erstellen und abschließen", Havens(plan.Count)) : L.F("{0} erstellen und weiter", Havens(plan.Count)));
        SkipBtn.Visibility = skip ? Visibility.Collapsed : Visibility.Visible;
    }

    static string Havens(int n) => n == 1 ? L.T("1 Haven") : L.F("{0} Havens", n);

    Border Chip(string text) => new()
    {
        Style = (Style)FindResource("Chip"),
        Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
    };

    async Task ApplyCurrentAsync(bool skip)
    {
        var s = Current;
        var name = Classifier.SectionName(s.Section);
        var plan = SortRun.Plan(s.Section, s.Items, s.Mode, s.Merge);
        if (skip || plan.Count == 0)
        {
            s.Outcome = L.F("{0}: übersprungen", name);
        }
        else
        {
            ItemsList.ItemsSource = null;
            Busy(L.F("{0} werden einsortiert…", name), s.Items.Any(i => i.Include && i.IsPublic)
                ? L.T("Für Verknüpfungen auf dem gemeinsamen Desktop fragt Windows nach Administratorrechten.") : "");
            try
            {
                var r = await _run!.ApplyAsync(s.Section, s.Items, s.Mode, s.Merge);
                var parts = new List<string> { L.F("{0}: {1} neu, {2} Einträge verschoben", name, Havens(r.Havens), r.Moved) };
                if (r.Failed > 0) parts.Add(L.F("{0} nicht verschiebbar (in Benutzung oder keine Rechte)", r.Failed));
                if (r.NeedAdminDeclined > 0) parts.Add(L.F("{0} vom gemeinsamen Desktop übersprungen (Administratorrechte abgelehnt)", r.NeedAdminDeclined));
                s.Outcome = string.Join(", ", parts);
            }
            catch (Exception ex)
            {
                Log.Error(ex);
                s.Outcome = L.F("{0}: Fehler – {1}", name, ex.Message);
            }
        }

        if (_index < _sections.Count - 1)
        {
            _index++;
            ShowSection();
        }
        else ShowResult();
    }

    void ShowResult()
    {
        try { _run?.Finish(); } catch (Exception ex) { Log.Error(ex); }
        ResortBtn.Visibility = Visibility.Collapsed;
        ResultTitle.Text = L.T("Fertig sortiert");
        ResultText.Text = string.Join("\n", _sections.Where(s => s.Outcome.Length > 0).Select(s => "• " + s.Outcome)) +
                          "\n\n" + L.T("Rückgängig machen geht auch später noch über das DeskHaven-Symbol in der Taskleiste.");
        UndoBtn.Visibility = _run != null && (_run.Log.Moves.Count > 0 || _run.Log.DissolvedHavens.Count > 0)
            ? Visibility.Visible : Visibility.Collapsed;
        Show(Page.Result);
    }

    // ------------------------------------------------------------------ buttons

    async void Primary_Click(object sender, RoutedEventArgs e)
    {
        switch (_page)
        {
            case Page.Intro: await ScanAsync(); break;
            case Page.Section: await ApplyCurrentAsync(false); break;
            case Page.Result: Close(); break;
        }
    }

    async void Skip_Click(object sender, RoutedEventArgs e)
    {
        if (_page == Page.Section) await ApplyCurrentAsync(true);
    }

    void Close_Click(object sender, RoutedEventArgs e) => Close();

    async void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (MessageBox.Show(this, L.T("Alle verschobenen Einträge an ihren alten Platz zurücklegen und die neu erstellten, leeren Havens entfernen?"),
                "DeskHaven", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        Busy(L.T("Wird rückgängig gemacht…"));
        var (back, failed) = await SortRun.UndoAsync(_manager);
        ResultTitle.Text = L.T("Rückgängig gemacht");
        ResultText.Text = L.F("{0} Einträge liegen wieder an ihrem alten Platz.", back) +
                          (failed > 0 ? "\n" + L.F("{0} konnten nicht zurückgelegt werden.", failed) : "");
        UndoBtn.Visibility = Visibility.Collapsed;
        Show(Page.Result);
    }
}
