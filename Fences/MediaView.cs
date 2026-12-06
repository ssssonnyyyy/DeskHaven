using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using Windows.Media.Control;
using DeskHaven.Extras;
using Path = System.Windows.Shapes.Path;
using Session = Windows.Media.Control.GlobalSystemMediaTransportControlsSession;
using SessionManager = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionManager;
using Status = Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus;

namespace DeskHaven.Fences;

/// <summary>
/// Media widget: shows and controls whatever Windows reports as playing (Spotify, browsers, VLC …).
/// Event driven; the only timer moves the progress bar while something plays and the widget is visible.
/// </summary>
internal sealed class MediaView : Grid, IDisposable
{
    const string IconPrev = "M0,0 H2 V12 H0 Z M12,0 V12 L3,6 Z";
    const string IconNext = "M0,0 L9,6 L0,12 Z M10,0 H12 V12 H10 Z";
    const string IconPlay = "M1,0 L12,6 L1,12 Z";
    const string IconPause = "M1,0 H4.5 V12 H1 Z M7.5,0 H11 V12 H7.5 Z";
    const string IconSpeaker = "M0,3.5 H3 L7,0 V11 L3,7.5 H0 Z";
    const string IconNote = "M4,0 H12 V9 A2.5,2 0 1 1 10.5,7.2 V3 H5.5 V10 A2.5,2 0 1 1 4,8.2 Z";

    readonly Border _cover = new();
    readonly Path _note = Icon(IconNote, 28);
    readonly TextBlock _title = Line(14, FontWeights.SemiBold, 1);
    readonly TextBlock _artist = Line(12, FontWeights.Normal, 0.75);
    readonly TextBlock _source = Line(10.5, FontWeights.Normal, 0.55);
    readonly Border _track = new() { Background = Brushes.Transparent, Cursor = Cursors.Hand, Height = 14, Margin = new Thickness(0, 2, 0, 2) };
    readonly Border _rail = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly Border _fill = new() { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Border _volTrack = new() { Background = Brushes.Transparent, Cursor = Cursors.Hand, Height = 14, VerticalAlignment = VerticalAlignment.Center };
    readonly Border _volRail = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly Border _volFill = new() { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Left };
    readonly Path _volIcon = Icon(IconSpeaker, 11);
    readonly Grid _volume = new() { Margin = new Thickness(0, 1, 0, 1), Visibility = Visibility.Collapsed };
    string? _volId;      // the sound session of the playing program, null if there is none
    float _volLevel;
    bool _volMuted, _volDrag;
    readonly Button _prev, _play, _next;
    readonly Path _prevIcon = Icon(IconPrev, 11), _playIcon = Icon(IconPlay, 13), _nextIcon = Icon(IconNext, 11);
    readonly StackPanel _info = new() { VerticalAlignment = VerticalAlignment.Center };
    readonly DispatcherTimer _tick;

    SessionManager? _manager;
    Session? _session;
    string? _pinnedApp; // chosen by clicking the source name
    bool _playing, _disposed;
    int _loadVersion;

    readonly FenceConfig _config;
    readonly Border _shade = new() { Visibility = Visibility.Collapsed };
    readonly Ellipse _hole = new() { Width = 14, Height = 14, Visibility = Visibility.Collapsed };
    ImageSource? _art;

    /// <summary>The design was changed: bring cover, text and bar into the new shape.</summary>
    public void Restyle()
    {
        bool segments = _config.BarStyle == "Segments";
        var cut = new DrawingBrush(new GeometryDrawing(Brushes.Black, null, new RectangleGeometry(new Rect(0, 0, 6, 10))))
        {
            TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, 8, 10),
            ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, 8, 10),
        };
        _rail.OpacityMask = _fill.OpacityMask = _volRail.OpacityMask = _volFill.OpacityMask = segments ? cut : null;
        StyleButtons();
        SetCover(_art);
        LayoutParts();
        UpdateProgress();
    }

    /// <summary>The button shape overrides what the haven's design says, for this player only.</summary>
    void StyleButtons()
    {
        foreach (var key in new[] { "ControlCorner", "ButtonBackground", "PlayBackground", "PlayForeground", "ControlBorderThickness" })
            Resources.Remove(key);
        switch (_config.PlayerButtons)
        {
            case "Circle": Resources["ControlCorner"] = new CornerRadius(99); break;
            case "Soft": Resources["ControlCorner"] = new CornerRadius(9); break;
            case "Square": Resources["ControlCorner"] = new CornerRadius(0); break;
            case "Plain":
                Resources["ButtonBackground"] = Resources["PlayBackground"] = Brushes.Transparent;
                Resources["ControlBorderThickness"] = new Thickness(0);
                break;
        }
        bool plain = _config.PlayerButtons == "Plain", onCover = _config.PlayerCover == "Background";
        if (plain && onCover) _playIcon.Fill = Brushes.White;
        else _playIcon.SetResourceReference(Shape.FillProperty, plain ? "TextBrush" : "PlayForeground");
    }

    public MediaView(FenceConfig config)
    {
        _config = config;
        Margin = new Thickness(10, 6, 10, 8);
        Background = Brushes.Transparent;
        var middle = new Grid();
        middle.Children.Add(_note);
        middle.Children.Add(_hole);
        _cover.Child = middle;
        _note.HorizontalAlignment = HorizontalAlignment.Center;
        _note.VerticalAlignment = VerticalAlignment.Center;
        _note.Opacity = 0.5;

        _prev = MakeButton(_prevIcon, 30, "HavenButton", async s => await s.TrySkipPreviousAsync());
        _play = MakeButton(_playIcon, 38, "HavenPlayButton", async s => await s.TryTogglePlayPauseAsync());
        _next = MakeButton(_nextIcon, 30, "HavenButton", async s => await s.TrySkipNextAsync());
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
        buttons.Children.Add(_prev);
        buttons.Children.Add(_play);
        buttons.Children.Add(_next);

        var rail = new Grid();
        rail.Children.Add(_rail);
        rail.Children.Add(_fill);
        _track.Child = rail;
        _track.MouseLeftButtonDown += Seek;
        _track.SizeChanged += (_, _) => UpdateProgress();

        var vrail = new Grid();
        vrail.Children.Add(_volRail);
        vrail.Children.Add(_volFill);
        _volTrack.Child = vrail;
        _volTrack.MouseLeftButtonDown += (_, e) => { _volDrag = true; _volTrack.CaptureMouse(); SetVolume(e); e.Handled = true; };
        _volTrack.MouseMove += (_, e) => { if (_volDrag) SetVolume(e); };
        _volTrack.MouseLeftButtonUp += (_, _) => { _volDrag = false; _volTrack.ReleaseMouseCapture(); };
        _volTrack.SizeChanged += (_, _) => ShowVolume();
        _volIcon.Margin = new Thickness(0, 0, 8, 0);
        _volIcon.Cursor = Cursors.Hand;
        _volIcon.ToolTip = L.T("Klicken: stumm schalten");
        _volIcon.MouseLeftButtonDown += (_, e) => { ToggleMute(); e.Handled = true; };
        _volume.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _volume.ColumnDefinitions.Add(new ColumnDefinition());
        SetColumn(_volTrack, 1);
        _volume.Children.Add(_volIcon);
        _volume.Children.Add(_volTrack);

        _source.Cursor = Cursors.Hand;
        _source.MouseLeftButtonDown += (_, e) => { NextSource(); e.Handled = true; };

        _info.Children.Add(_title);
        _info.Children.Add(_artist);
        _info.Children.Add(_track);
        _info.Children.Add(buttons);
        _info.Children.Add(_volume);
        _info.Children.Add(_source);

        foreach (var t in new[] { _title, _artist, _source }) t.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        foreach (var p in new[] { _prevIcon, _nextIcon, _note, _volIcon }) p.SetResourceReference(Shape.FillProperty, "TextBrush");
        _playIcon.SetResourceReference(Shape.FillProperty, "PlayForeground");
        _cover.SetResourceReference(Border.CornerRadiusProperty, "CoverCorner");
        _cover.SetResourceReference(Border.BorderBrushProperty, "ControlBorder");
        _cover.SetResourceReference(Border.BorderThicknessProperty, "ControlBorderThickness");
        _rail.SetResourceReference(HeightProperty, "ProgressHeight");
        _rail.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
        _rail.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
        _fill.SetResourceReference(HeightProperty, "ProgressHeight");
        _fill.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
        _fill.SetResourceReference(Border.BackgroundProperty, "ProgressFill");
        _volRail.SetResourceReference(HeightProperty, "ProgressHeight");
        _volRail.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
        _volRail.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
        _volFill.SetResourceReference(HeightProperty, "ProgressHeight");
        _volFill.SetResourceReference(Border.CornerRadiusProperty, "BarCorner");
        _volFill.SetResourceReference(Border.BackgroundProperty, "ProgressFill");

        Children.Add(_cover);
        Children.Add(_shade);
        Children.Add(_info);
        _hole.SetResourceReference(Shape.FillProperty, "HoverBrush");
        _hole.Stroke = Brushes.Black;
        _hole.StrokeThickness = 2;

        _tick = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
        _tick.Tick += (_, _) => { UpdateProgress(); UpdateVolume(); };
        SizeChanged += (_, _) => LayoutParts();
        IsVisibleChanged += (_, _) => UpdateTimer();

        PlayerDesign.Migrate(config);
        Restyle();
        ShowNothing();
        Connect();
    }

    // ---------------------------------------------------------------- layout

    /// <summary>
    /// Left to itself, a wide widget has the cover at the side and a tall one on top; the parts chosen
    /// for this player override that.
    /// </summary>
    void LayoutParts()
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        string shape = _config.PlayerCover, arrange = _config.PlayerArrange;
        bool background = shape == "Background";
        bool wide = arrange switch { "Side" or "Right" => true, "Top" => false, _ => h < 190 || w > h * 1.35 };
        bool volume = _config.PlayerVolume != "Off" && _volId != null && h >= (background ? 200 : wide ? 128 : 170);
        _volume.Visibility = volume ? Visibility.Visible : Visibility.Collapsed;
        double size = wide ? Math.Min(h, w * 0.4) : Math.Min(w, h - 132 - (volume ? 20 : 0));
        bool showCover = shape != "None" && size >= 44 && (!wide || w >= 220);

        // back to the neutral state, then apply the parts
        RowDefinitions.Clear();
        ColumnDefinitions.Clear();
        SetColumn(_cover, 0); SetRow(_cover, 0);
        SetColumn(_info, 0); SetRow(_info, 0);
        _shade.Visibility = _hole.Visibility = Visibility.Collapsed;
        _cover.Width = _cover.Height = double.NaN;
        _cover.HorizontalAlignment = HorizontalAlignment.Stretch;
        _cover.VerticalAlignment = VerticalAlignment.Stretch;
        _cover.SetResourceReference(Border.CornerRadiusProperty, "CoverCorner");
        _info.VerticalAlignment = VerticalAlignment.Center;

        foreach (var text in new[] { _title, _artist, _source })
            if (background) text.Foreground = Brushes.White; else text.SetResourceReference(TextBlock.ForegroundProperty, "TextBrush");
        foreach (var path in new[] { _prevIcon, _nextIcon, _volIcon })
            if (background) path.Fill = Brushes.White; else path.SetResourceReference(Shape.FillProperty, "TextBrush");

        var align = _config.PlayerText switch
        {
            "Left" => TextAlignment.Left,
            "Center" => TextAlignment.Center,
            "Right" => TextAlignment.Right,
            _ => !background && showCover && wide ? (arrange == "Right" ? TextAlignment.Right : TextAlignment.Left) : TextAlignment.Center,
        };
        _title.TextAlignment = _artist.TextAlignment = _source.TextAlignment = align;
        _artist.Visibility = _config.PlayerArtist != "Off" && h >= 105 ? Visibility.Visible : Visibility.Collapsed;
        _source.Visibility = _config.PlayerSource != "Off" && h >= (background ? 190 : wide ? 112 : 0) ? Visibility.Visible : Visibility.Collapsed;

        if (background)
        {
            // the cover fills the whole widget, text and buttons lie on a dark fade at the bottom
            _cover.Visibility = _shade.Visibility = Visibility.Visible;
            _shade.SetResourceReference(Border.CornerRadiusProperty, "CoverCorner");
            _shade.Background = new LinearGradientBrush(Color.FromArgb(0x30, 0, 0, 0), Color.FromArgb(0xE0, 0, 0, 0), 90);
            _info.VerticalAlignment = VerticalAlignment.Bottom;
            _info.Margin = new Thickness(10, 0, 10, 8);
            return;
        }

        _cover.Visibility = showCover ? Visibility.Visible : Visibility.Collapsed;
        if (!showCover)
        {
            _info.Margin = new Thickness(0);
            return;
        }

        bool right = wide && arrange == "Right";
        if (wide)
        {
            ColumnDefinitions.Add(new ColumnDefinition { Width = right ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
            ColumnDefinitions.Add(new ColumnDefinition { Width = right ? GridLength.Auto : new GridLength(1, GridUnitType.Star) });
            SetColumn(_cover, right ? 1 : 0);
            SetColumn(_info, right ? 0 : 1);
            _info.Margin = right ? new Thickness(0, 0, 12, 0) : new Thickness(12, 0, 0, 0);
        }
        else
        {
            RowDefinitions.Add(new RowDefinition());
            RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            SetRow(_info, 1);
            _info.Margin = new Thickness(0, 8, 0, 0);
        }
        _cover.Width = _cover.Height = size;
        _cover.VerticalAlignment = VerticalAlignment.Center;
        _cover.HorizontalAlignment = HorizontalAlignment.Center;
        if (shape == "Square") _cover.CornerRadius = new CornerRadius(0);
        else if (shape == "Soft") _cover.CornerRadius = new CornerRadius(14);
        else if (shape is "Circle" or "Record")
        {
            _cover.CornerRadius = new CornerRadius(size / 2);
            if (shape == "Record") _hole.Visibility = Visibility.Visible;
        }
    }

    // ---------------------------------------------------------------- sessions

    async void Connect()
    {
        try
        {
            var manager = await SessionManager.RequestAsync();
            if (_disposed) return;
            _manager = manager;
            _manager.CurrentSessionChanged += OnCurrentChanged;
            _manager.SessionsChanged += OnSessionsChanged;
            Attach();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
        }
    }

    void OnCurrentChanged(SessionManager sender, CurrentSessionChangedEventArgs args) => Dispatcher.BeginInvoke(Attach);
    void OnSessionsChanged(SessionManager sender, SessionsChangedEventArgs args) => Dispatcher.BeginInvoke(Attach);

    Session? Pick()
    {
        if (_manager == null) return null;
        if (_pinnedApp != null)
        {
            var pinned = _manager.GetSessions().FirstOrDefault(s => s.SourceAppUserModelId == _pinnedApp);
            if (pinned != null) return pinned;
            _pinnedApp = null;
        }
        return _manager.GetCurrentSession();
    }

    void Attach()
    {
        if (_disposed) return;
        Detach();
        try { _session = Pick(); }
        catch (Exception ex) { Log.Error(ex); }
        if (_session == null) { ShowNothing(); return; }
        _session.MediaPropertiesChanged += OnMedia;
        _session.PlaybackInfoChanged += OnPlayback;
        _session.TimelinePropertiesChanged += OnTimeline;
        LoadMedia();
        UpdatePlayback();
        UpdateVolume();
    }

    void Detach()
    {
        if (_session == null) return;
        _session.MediaPropertiesChanged -= OnMedia;
        _session.PlaybackInfoChanged -= OnPlayback;
        _session.TimelinePropertiesChanged -= OnTimeline;
        _session = null;
    }

    void OnMedia(Session s, MediaPropertiesChangedEventArgs a) => Dispatcher.BeginInvoke(LoadMedia);
    void OnPlayback(Session s, PlaybackInfoChangedEventArgs a) => Dispatcher.BeginInvoke(UpdatePlayback);
    void OnTimeline(Session s, TimelinePropertiesChangedEventArgs a) => Dispatcher.BeginInvoke(UpdateProgress);

    void NextSource()
    {
        if (_manager == null || _session == null) return;
        var all = _manager.GetSessions().Select(s => s.SourceAppUserModelId).Distinct().ToList();
        if (all.Count < 2) return;
        _pinnedApp = all[(all.IndexOf(_session.SourceAppUserModelId) + 1) % all.Count];
        Attach();
    }

    // ---------------------------------------------------------------- content

    void ShowNothing()
    {
        _loadVersion++;
        _title.Text = L.T("Nichts läuft gerade");
        _artist.Text = L.T("Starte Musik oder ein Video");
        _source.Text = "";
        SetCover(null);
        _playing = false;
        SetPlayIcon(false);
        _prev.IsEnabled = _play.IsEnabled = _next.IsEnabled = false;
        UpdateProgress();
        UpdateTimer();
        UpdateVolume();
    }

    async void LoadMedia()
    {
        var session = _session;
        if (session == null) return;
        int version = ++_loadVersion;
        try
        {
            var m = await session.TryGetMediaPropertiesAsync();
            if (version != _loadVersion || m == null) return;
            _title.Text = string.IsNullOrWhiteSpace(m.Title) ? L.T("Unbekannter Titel") : m.Title;
            _artist.Text = string.IsNullOrWhiteSpace(m.Artist) ? m.AlbumArtist : m.Artist;
            _title.ToolTip = _title.Text;
            int others = _manager?.GetSessions().Count ?? 1;
            _source.Text = AppName(session.SourceAppUserModelId) + (others > 1 ? "  ⇄" : "");

            BitmapImage? image = null;
            if (m.Thumbnail != null)
            {
                using var ras = await m.Thumbnail.OpenReadAsync();
                using var copy = new MemoryStream();
                await ras.AsStreamForRead().CopyToAsync(copy);
                copy.Position = 0;
                image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.DecodePixelWidth = 320; // small decode keeps memory low
                image.StreamSource = copy;
                image.EndInit();
                image.Freeze();
            }
            if (version == _loadVersion) SetCover(image);
        }
        catch (Exception ex)
        {
            Log.Error(ex); // the player may vanish while we read
        }
    }

    void SetCover(ImageSource? image)
    {
        _art = image;
        if (image == null)
        {
            _cover.SetResourceReference(Border.BackgroundProperty, "HoverBrush");
            _note.Visibility = Visibility.Visible;
            return;
        }
        _cover.Background = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
        _note.Visibility = Visibility.Collapsed;
    }

    void UpdatePlayback()
    {
        if (_session == null) return;
        try
        {
            var info = _session.GetPlaybackInfo();
            _playing = info.PlaybackStatus == Status.Playing;
            SetPlayIcon(_playing);
            _play.IsEnabled = true;
            _prev.IsEnabled = info.Controls.IsPreviousEnabled;
            _next.IsEnabled = info.Controls.IsNextEnabled;
        }
        catch (Exception ex) { Log.Error(ex); }
        UpdateProgress();
        UpdateTimer();
    }

    void UpdateTimer()
    {
        if (_playing && IsVisible && !_disposed) { _tick.Start(); UpdateProgress(); }
        else _tick.Stop();
    }

    void UpdateProgress()
    {
        double part = 0;
        bool has = false;
        try
        {
            var t = _session?.GetTimelineProperties();
            if (t != null && t.EndTime > t.StartTime)
            {
                var pos = t.Position;
                if (_playing && t.LastUpdatedTime.Year > 2000) pos += DateTimeOffset.Now - t.LastUpdatedTime;
                part = Math.Clamp((pos - t.StartTime) / (t.EndTime - t.StartTime), 0, 1);
                has = true;
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        _track.Visibility = _config.BarStyle == "None" ? Visibility.Collapsed : has ? Visibility.Visible : Visibility.Hidden;
        _fill.Width = _track.ActualWidth * part;
    }

    // ---------------------------------------------------------------- volume of the playing program

    /// <summary>Looks up the sound session of the program that plays; the slider follows what the mixer says.</summary>
    void UpdateVolume()
    {
        if (_disposed || _volDrag) return;
        string? before = _volId;
        if (_config.PlayerVolume == "Off" || _session == null) _volId = null;
        else if (Audio.ForApp(_session.SourceAppUserModelId) is { } v) (_volId, _volLevel, _volMuted) = v;
        else _volId = null;
        if ((before == null) != (_volId == null)) LayoutParts();
        ShowVolume();
    }

    void ShowVolume()
    {
        _volFill.Width = Math.Max(0, _volTrack.ActualWidth * _volLevel);
        _volIcon.Opacity = _volMuted ? 0.35 : 1;
        _volFill.Opacity = _volMuted ? 0.35 : 1;
    }

    void SetVolume(MouseEventArgs e)
    {
        if (_volId == null || _volTrack.ActualWidth <= 0) return;
        float level = (float)Math.Clamp(e.GetPosition(_volTrack).X / _volTrack.ActualWidth, 0, 1);
        if (Math.Abs(level - _volLevel) < 0.01f && !_volMuted) return;
        _volLevel = level;
        _volMuted = false;
        try { Audio.Set(_volId, level, false); }
        catch (Exception ex) { Log.Error(ex); }
        ShowVolume();
    }

    void ToggleMute()
    {
        if (_volId == null) return;
        _volMuted = !_volMuted;
        try { Audio.Set(_volId, null, _volMuted); }
        catch (Exception ex) { Log.Error(ex); }
        ShowVolume();
    }

    async void Seek(object sender, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (_session == null || _track.ActualWidth <= 0) return;
        try
        {
            var t = _session.GetTimelineProperties();
            double part = Math.Clamp(e.GetPosition(_track).X / _track.ActualWidth, 0, 1);
            long ticks = t.StartTime.Ticks + (long)((t.EndTime - t.StartTime).Ticks * part);
            await _session.TryChangePlaybackPositionAsync(ticks);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    static string AppName(string id)
    {
        foreach (var known in new[] { "Spotify", "Chrome", "Firefox", "Opera", "Edge", "Brave", "VLC", "Discord", "iTunes" })
            if (id.Contains(known, StringComparison.OrdinalIgnoreCase)) return known;
        if (id.Contains("ZuneMusic", StringComparison.OrdinalIgnoreCase)) return "Media Player";
        var name = id.Split('!')[0].Split('\\').Last();
        return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }

    // ---------------------------------------------------------------- helpers

    void SetPlayIcon(bool playing)
    {
        var shape = Fit(playing ? IconPause : IconPlay, 13);
        _playIcon.Data = shape;
        _playIcon.Width = shape.Bounds.Width;
        // optical centre of a triangle is left of the middle of its box
        _playIcon.Margin = new Thickness(playing ? 0 : 3.5, 0, 0, 0);
    }

    Button MakeButton(Path icon, double size, string style, Func<Session, Task> action)
    {
        var b = new Button { Content = icon, Width = size, Height = size, Margin = new Thickness(4, 0, 4, 0), UseLayoutRounding = false };
        b.SetResourceReference(StyleProperty, style);
        b.Click += async (_, _) =>
        {
            if (_session == null) return;
            try { await action(_session); }
            catch (Exception ex) { Log.Error(ex); }
        };
        return b;
    }

    /// <summary>
    /// The shape is moved to the origin and scaled here, so the element is exactly as large as what is drawn
    /// and centering it centers the drawing. (Stretch on a Path leaves it off to one side.)
    /// </summary>
    static Geometry Fit(string data, double height)
    {
        var shape = Geometry.Parse(data).Clone();
        var box = shape.Bounds;
        double scale = height / box.Height;
        var move = new TransformGroup();
        move.Children.Add(new TranslateTransform(-box.X, -box.Y));
        move.Children.Add(new ScaleTransform(scale, scale));
        shape.Transform = move;
        return shape;
    }

    static Path Icon(string data, double size)
    {
        var shape = Fit(data, size);
        return new Path
        {
            Data = shape, Width = shape.Bounds.Width, Height = size, UseLayoutRounding = false,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
    }

    static TextBlock Line(double size, FontWeight weight, double opacity) => new()
    {
        FontSize = size, FontWeight = weight, Opacity = opacity, TextTrimming = TextTrimming.CharacterEllipsis,
    };

    public void Dispose()
    {
        _disposed = true;
        _tick.Stop();
        Detach();
        _volTrack.ReleaseMouseCapture();
        if (_manager != null)
        {
            _manager.CurrentSessionChanged -= OnCurrentChanged;
            _manager.SessionsChanged -= OnSessionsChanged;
            _manager = null;
        }
    }
}
