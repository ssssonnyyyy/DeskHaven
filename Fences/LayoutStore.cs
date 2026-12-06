using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace DeskHaven.Fences;

/// <summary>Defaults for all fences, edited in the settings window.</summary>
public sealed class GlobalSettings
{
    public string Style { get; set; } = FenceLook.Abgerundet;
    public string Color { get; set; } = "#161616";
    public int Opacity { get; set; } = 72;
    public int IconSize { get; set; } = 40;
    public bool ShowLabels { get; set; } = true;
    public bool TitleBottom { get; set; }
    public bool DeleteProtection { get; set; } = true;
    public bool SnapToFences { get; set; } = true;
    public bool DockAtScreenEdge { get; set; } = true;
    public bool DrawToCreate { get; set; } = true;
    public bool Autostart { get; set; }
    /// <summary>Ctrl+Alt+Space opens the search over all havens.</summary>
    public bool QuickSearch { get; set; } = true;
    /// <summary>The default color follows the desktop background.</summary>
    public bool WallpaperColor { get; set; }

    /// <summary>Arrangement grid: cell size and gap in DIPs; SnapToGrid keeps snapping on outside the edit mode.</summary>
    public int GridSize { get; set; } = GridSnap.DefaultSize;
    public int GridGap { get; set; } = GridSnap.DefaultGap;
    public bool SnapToGrid { get; set; }

    /// <summary>"" = follow Windows, "de", "en".</summary>
    public string Language { get; set; } = "";
}

/// <summary>One folder shown in a fence. A fence with several tabs is a stack.</summary>
public sealed class FenceTab
{
    public string Title { get; set; } = "DeskHaven";
    public string Folder { get; set; } = "";
    public string SortBy { get; set; } = "Name";
}

public sealed class FenceConfig
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public List<FenceTab> Tabs { get; set; } = new();
    public int ActiveTab { get; set; }

    /// <summary>"" = a haven showing a folder, "Media" = media player widget.</summary>
    public string Widget { get; set; } = "";
    [JsonIgnore]
    public bool IsWidget => !string.IsNullOrEmpty(Widget);

    /// <summary>Text of a note widget.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Note { get; set; }
    /// <summary>Clock widget: seconds, extra time zones (Windows ids) and the converter row.</summary>
    public bool ClockSeconds { get; set; }
    public List<string> ClockZones { get; set; } = new();
    public bool ClockConverter { get; set; }
    /// <summary>Blocks of the system widget, in order; drives are "drive:C:".</summary>
    public List<string> SystemBlocks { get; set; } = new();
    public string BarStyle { get; set; } = "";
    public bool MixerUpright { get; set; }
    /// <summary>The volume mixer also shows a brightness fader per screen.</summary>
    public bool MixerBrightness { get; set; }
    /// <summary>Own colors of single faders and values: program name or block id to "#RRGGBB".</summary>
    public Dictionary<string, string> ChannelColors { get; set; } = new();
    /// <summary>"Combo" widget: several parts in one window, side by side or one below the other.</summary>
    public List<FenceConfig> Sections { get; set; } = new();
    public bool SectionsStacked { get; set; }
    /// <summary>Share of the room as a section of a combo.</summary>
    public double Weight { get; set; } = 1;
    /// <summary>Folders inside the haven are sub-havens: they open in place.</summary>
    public bool OpenInside { get; set; }
    /// <summary>The sub-havens open on top of the active tab's folder, so a restart shows the same place.</summary>
    public List<string> Inside { get; set; } = new();
    /// <summary>Game view: look up missing covers by name in Steam's catalog.</summary>
    public bool OnlineCovers { get; set; }
    /// <summary>Own design of the scroll bar ("" = like the design) and its color (null = like the design).</summary>
    public string ScrollStyle { get; set; } = "";
    public string? ScrollColor { get; set; }
    /// <summary>"" = classic player, "Poster", "Record", "Slim".</summary>
    public string PlayerLayout { get; set; } = "";
    /// <summary>The player's building blocks, see PlayerDesign.</summary>
    public string PlayerCover { get; set; } = "";
    public string PlayerArrange { get; set; } = "";
    public string PlayerText { get; set; } = "";
    public string PlayerButtons { get; set; } = "";
    public string PlayerArtist { get; set; } = "";
    public string PlayerSource { get; set; } = "";
    /// <summary>"" = show the volume of the playing program, "Off" = hide it.</summary>
    public string PlayerVolume { get; set; } = "";
    /// <summary>Clock face: "" classic, "Stacked", "Analog"; weight, font family and accent color.</summary>
    public string ClockLayout { get; set; } = "";
    public string ClockWeight { get; set; } = "";
    public string ClockFont { get; set; } = "";
    public string ClockAccent { get; set; } = "";
    public bool ClockNoDate { get; set; }
    public bool Clock12h { get; set; }
    /// <summary>Release countdown: "yyyy-MM-dd HH:mm" in the named zone.</summary>
    public string CountdownName { get; set; } = "";
    public string CountdownAt { get; set; } = "";
    public string CountdownZone { get; set; } = "CET";
    /// <summary>"" = left, "Center", "Right".</summary>
    public string Align { get; set; } = "";
    /// <summary>"" = title always, "Hover" = only under the mouse, "Hidden" = never.</summary>
    public string TitleMode { get; set; } = "";
    /// <summary>Show game covers instead of icons.</summary>
    public bool CoverView { get; set; }

    /// <summary>Window rectangle in physical pixels, always the expanded size (0 width = not placed yet).</summary>
    public int X { get; set; }
    public int Y { get; set; }
    public int Width { get; set; }
    public int Height { get; set; }

    public bool Locked { get; set; }
    public bool Collapsed { get; set; }
    /// <summary>"Left", "Top", "Right", "Bottom" or empty. Docked fences are rolled up.</summary>
    public string Dock { get; set; } = "";
    /// <summary>This fence never docks and rolls up at a screen edge.</summary>
    public bool NoEdgeDock { get; set; }
    /// <summary>Released from its neighbours until it is moved the next time.</summary>
    public bool Detached { get; set; }

    // Per-fence look; null = use the global setting.
    public string? Style { get; set; }
    public string? Color { get; set; }
    public int? Opacity { get; set; }
    public int? IconSize { get; set; }
    public bool? ShowLabels { get; set; }
    public bool? TitleBottom { get; set; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public DateTime? RemovedAt { get; set; }

    // Version 1 stored a single folder directly on the fence.
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Title { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Folder { get; set; }

    public void Migrate()
    {
        if (Tabs.Count == 0 && !string.IsNullOrEmpty(Folder))
            Tabs.Add(new FenceTab { Title = Title ?? Path.GetFileName(Folder), Folder = Folder });
        Title = null;
        Folder = null;
        ActiveTab = Math.Clamp(ActiveTab, 0, Math.Max(0, Tabs.Count - 1));
    }

    public void CopyLookFrom(FenceConfig other)
    {
        Align = other.Align;
        BarStyle = other.BarStyle;
        ScrollStyle = other.ScrollStyle;
        ScrollColor = other.ScrollColor;
        TitleMode = other.TitleMode;
        Style = other.Style;
        Color = other.Color;
        Opacity = other.Opacity;
        IconSize = other.IconSize;
        ShowLabels = other.ShowLabels;
        TitleBottom = other.TitleBottom;
    }
}

public sealed class LayoutFile
{
    public int Version { get; set; } = 2;
    public GlobalSettings Settings { get; set; } = new();
    public List<FenceConfig> Fences { get; set; } = new();
    /// <summary>Recently removed fences, newest first; restorable from the tray menu.</summary>
    public List<FenceConfig> Removed { get; set; } = new();
}

/// <summary>Stores the layout as JSON in %APPDATA%\DeskHaven, written atomically with a .bak copy.</summary>
internal sealed class LayoutStore
{
    public static readonly string Dir =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskHaven");

    static readonly JsonSerializerOptions Options = new() { WriteIndented = true };

    static string FilePath => Path.Combine(Dir, "layout.json");

    public LayoutFile Load()
    {
        LayoutFile layout;
        try
        {
            layout = File.Exists(FilePath)
                ? JsonSerializer.Deserialize<LayoutFile>(File.ReadAllText(FilePath), Options) ?? new LayoutFile()
                : new LayoutFile();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            try { File.Copy(FilePath, $"{FilePath}.defekt-{DateTime.Now:yyyyMMdd-HHmmss}"); } catch { }
            layout = FromBackup() ?? new LayoutFile();
        }

        if (layout.Version < 2)
        {
            // Version 1 wrote the default opacity into every fence: turn it back into "use the global setting".
            foreach (var f in layout.Fences)
                if (f.Opacity == 72) f.Opacity = null;
            layout.Version = 2;
        }
        foreach (var f in layout.Fences) f.Migrate();
        foreach (var f in layout.Removed) f.Migrate();
        return layout;
    }

    /// <summary>The copy from the save before: an unreadable file must not cost the whole arrangement.</summary>
    static LayoutFile? FromBackup()
    {
        try
        {
            var bak = FilePath + ".bak";
            return File.Exists(bak) ? JsonSerializer.Deserialize<LayoutFile>(File.ReadAllText(bak), Options) : null;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return null;
        }
    }

    public void Save(LayoutFile layout)
    {
        Directory.CreateDirectory(Dir);
        var tmp = FilePath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(layout, Options));
        if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak");
        else File.Move(tmp, FilePath);
    }
}

internal static class Log
{
    public static void Error(Exception ex)
    {
        try
        {
            Directory.CreateDirectory(LayoutStore.Dir);
            File.AppendAllText(Path.Combine(LayoutStore.Dir, "error.log"),
                $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {ex}{Environment.NewLine}{Environment.NewLine}");
        }
        catch { }
    }
}
