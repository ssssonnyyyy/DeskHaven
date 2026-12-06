using System;
using System.Linq;

namespace DeskHaven.Fences;

/// <summary>One building block of the player and its choices.</summary>
internal sealed record PlayerPart(string Name, (string Id, string Name)[] Options, Func<FenceConfig, string> Get, Action<FenceConfig, string> Set);

/// <summary>The player is put together from parts; a preset is just a ready combination of them.</summary>
internal static class PlayerDesign
{
    static readonly (string, string) Auto = ("", "Wie das Design");

    public static readonly PlayerPart[] Parts =
    {
        new("Cover", new[] { Auto, ("Square", "Eckig"), ("Soft", "Abgerundet"), ("Circle", "Rund"), ("Record", "Schallplatte"), ("Background", "Als Hintergrund"), ("None", "Ohne Cover") },
            c => c.PlayerCover, (c, v) => c.PlayerCover = v),
        new("Anordnung", new[] { ("", "Automatisch"), ("Side", "Cover links"), ("Right", "Cover rechts"), ("Top", "Cover oben") },
            c => c.PlayerArrange, (c, v) => c.PlayerArrange = v),
        new("Textausrichtung", new[] { ("", "Automatisch"), ("Left", "Linksbündig"), ("Center", "Zentriert"), ("Right", "Rechtsbündig") },
            c => c.PlayerText, (c, v) => c.PlayerText = v),
        new("Tasten", new[] { Auto, ("Circle", "Rund"), ("Soft", "Abgerundet"), ("Square", "Eckig"), ("Plain", "Nur Symbole") },
            c => c.PlayerButtons, (c, v) => c.PlayerButtons = v),
        new("Fortschrittsbalken", new[] { Auto, ("Thick", "Breit"), ("Segments", "Segmente"), ("Line", "Feine Linie"), ("None", "Ohne Balken") },
            c => c.BarStyle, (c, v) => c.BarStyle = v),
        new("Interpret", new[] { ("", "Anzeigen"), ("Off", "Ausblenden") }, c => c.PlayerArtist, (c, v) => c.PlayerArtist = v),
        new("Quelle (App)", new[] { ("", "Anzeigen"), ("Off", "Ausblenden") }, c => c.PlayerSource, (c, v) => c.PlayerSource = v),
        new("Lautstärke", new[] { ("", "Anzeigen"), ("Off", "Ausblenden") }, c => c.PlayerVolume, (c, v) => c.PlayerVolume = v),
    };

    /// <summary>Values in the order of Parts.</summary>
    public static readonly (string Name, string[] Values)[] Presets =
    {
        ("Klassisch", new[] { "", "", "", "", "", "", "", "" }),
        ("Schlank", new[] { "None", "", "Center", "", "Line", "", "Off", "" }),
        ("Poster", new[] { "Background", "", "Center", "", "", "", "", "" }),
        ("Schallplatte", new[] { "Record", "", "", "", "", "", "", "" }),
        ("Segmente", new[] { "", "", "", "", "Segments", "", "", "" }),
    };

    public static void Apply(FenceConfig c, int preset)
    {
        for (int i = 0; i < Parts.Length; i++) Parts[i].Set(c, Presets[preset].Values[i]);
    }

    public static bool Is(FenceConfig c, int preset) => Parts.Select(p => p.Get(c)).SequenceEqual(Presets[preset].Values);

    /// <summary>Layouts saved before the player was split into parts.</summary>
    public static void Migrate(FenceConfig c)
    {
        int preset = c.PlayerLayout switch { "Slim" => 1, "Poster" => 2, "Record" => 3, _ => -1 };
        if (preset >= 0) Apply(c, preset);
        c.PlayerLayout = "";
    }
}
