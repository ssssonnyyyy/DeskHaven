using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace DeskHaven.Sorting;

/// <summary>
/// Sorts desktop items into games (with genre), programs (by purpose) and files (by type).
/// Works offline with built-in tables; optionally asks Steam and SteamSpy for game genres.
/// </summary>
internal static class Classifier
{
    // ------------------------------------------------------------------ group names (German = key)

    public const string GShooter = "Shooter", GMoba = "MOBA", GRacing = "Rennspiele", GSport = "Sport",
        GRogue = "Roguelike & Karten", GParty = "Party & Koop", GHorror = "Survival & Horror", GRpg = "Rollenspiele",
        GStrategy = "Strategie", GSim = "Simulation & Aufbau", GCasual = "Casual & Idle", GAction = "Action & Abenteuer",
        GMoreGames = "Weitere Spiele", GLauncher = "Launcher";

    public const string PBrowser = "Browser & Internet", PChat = "Kommunikation", PCreative = "Kreativ & Design",
        PMaker = "3D & Maker", PDev = "Entwicklung", POffice = "Office & Notizen", PMedia = "Medien & Musik",
        PSystem = "System & Hardware", PTools = "Tools", PLinks = "Web-Links", PMore = "Weitere Programme";

    public const string FImages = "Bilder", FDocs = "Dokumente", FVideos = "Videos", FAudio = "Musik & Audio",
        FArchives = "Archive", FCad = "3D & CAD", FCode = "Code & Projekte", FInstallers = "Installer",
        FFolders = "Ordner", FMore = "Weitere Dateien";

    public static string SectionName(SortSection s) => s switch
    {
        SortSection.Games => L.T("Spiele"),
        SortSection.Programs => L.T("Programme"),
        _ => L.T("Dateien"),
    };

    public static string OtherGroup(SortSection s) => L.T(s switch
    {
        SortSection.Games => GMoreGames,
        SortSection.Programs => PMore,
        _ => FMore,
    });

    public static IEnumerable<string> GroupNames(SortSection s) => (s switch
    {
        SortSection.Games => new[] { GShooter, GMoba, GRacing, GSport, GRogue, GParty, GHorror, GRpg, GStrategy, GSim, GCasual, GAction, GLauncher, GMoreGames },
        SortSection.Programs => new[] { PBrowser, PChat, PCreative, PMaker, PDev, POffice, PMedia, PSystem, PTools, PLinks, PMore },
        _ => new[] { FImages, FDocs, FVideos, FAudio, FArchives, FCad, FCode, FInstallers, FFolders, FMore },
    }).Select(L.T);

    // ------------------------------------------------------------------ tables

    /// <summary>Well-known games that are not (or not only) on Steam.</summary>
    static readonly (string Pattern, string Group)[] KnownGames =
    {
        ("valorant|counter[- ]?strike|call of duty|overwatch|apex legends|fortnite|battlefield|rainbow six|arma|delta force|fragpunk|arc raiders|battlebit|escape from tarkov|the finals|halo|destiny|pubg|splitgate", GShooter),
        ("league of legends|dota|deadlock|smite", GMoba),
        ("forza|need for speed|beamng|assetto|gran turismo|f1 ?2\\d|trackmania|dirt rally|wreckfest", GRacing),
        ("rocket league|ea sports fc|fifa|nba 2k|pes|efootball", GSport),
        ("hearthstone|magic the gathering|gwent|balatro|slay the spire|legends of runeterra|marvel snap", GRogue),
        ("among us|liar'?s bar|fall guys|jackbox|phasmophobia", GParty),
        ("lethal company|dead by daylight|7 days to die|rust|dayz|the forest|sons of the forest|valheim", GHorror),
        ("world of warcraft|diablo|path of exile|genshin|cyberpunk|elden ring|baldur|witcher|skyrim|fallout|final fantasy|lost ark", GRpg),
        ("age of empires|starcraft|civilization|total war|company of heroes|teamfight tactics", GStrategy),
        ("minecraft|the sims|cities[: ]|satisfactory|factorio|stardew|terraria|roblox", GSim),
        ("grand theft auto|gta|red dead|assassin'?s creed|hades|hollow knight|tomb raider", GAction),
    };

    static readonly string LauncherPattern =
        "^(steam|epic games( launcher)?|battle\\.net|ea( app)?|origin|ubisoft connect|uplay|gog galaxy|riot client|rockstar games launcher|gameforge( client)?|curseforge|xbox|playnite|itch|heroic|amazon games)$";

    static readonly (string Pattern, string Group)[] Programs =
    {
        ("chrome|firefox|edge|opera|brave|vivaldi|tor browser|cloudflare|warp|vpn|thorium|arc", PBrowser),
        ("discord|teams|slack|whatsapp|telegram|signal|zoom|skype|legcord|vesktop|jabber|thunderbird|outlook|mail", PChat),
        ("photoshop|lightroom|illustrator|premiere|after effects|bridge|creative cloud|adobe|gimp|krita|inkscape|affinity|figma|canva|davinci|resolve|clipchamp|obs|touchdesigner|madmapper|audacity|fl studio|ableton|capcut|paint", PCreative),
        ("bambu|freecad|blender|cura|orca|prusa|fusion|sketchup|meshmixer|lychee|chitubox|kicad|slicer|tinkercad|onshape", PMaker),
        ("visual studio|vs ?code|code|android studio|git|node|python|idle|intellij|pycharm|webstorm|rider|cursor|antigravity|postman|docker|wsl|terminal|powershell|claude|unity|unreal|godot|java", PDev),
        ("word|excel|powerpoint|onenote|libreoffice|office|notion|obsidian|acrobat|pdf|to ?do|kurznotizen|sticky|editor|notepad|calendar|kalender", POffice),
        ("spotify|vlc|netflix|itunes|music|musik|mpc|plex|kodi|prime video|disney|youtube|foobar|audiorekorder|medienwiedergabe|filme|tidal|deezer", PMedia),
        ("afterburner|hwmonitor|hwinfo|cpu-z|gpu-z|icue|g ?hub|lghub|razer|synapse|nvidia|amd|radeon|geforce|fancontrol|gigabyte|msi|armoury|dell display|onscreen control|calibration|govee|makalu|corsair|logitech|steelseries|deepcool|crosshair|bios|driver|treiber|quest link|oculus", PSystem),
        ("save ?editor|trainer|mod ?manager|7-?zip|winrar|everything|greenshot|sharex|keepass|bitwarden|notepad\\+\\+|powertoys|file sorter|cheat engine|wemod|revo|teamviewer|anydesk|google drive|onedrive|dropbox|ccleaner|bongo cat|jaxcore|wallpaper|rainmeter|ausweisapp", PTools),
    };

    static readonly Dictionary<string, string> FileTypes = BuildFileTypes();

    static Dictionary<string, string> BuildFileTypes()
    {
        var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void Map(string group, string exts) { foreach (var e in exts.Split(' ')) d["." + e] = group; }
        Map(FImages, "png jpg jpeg gif bmp webp heic heif tif tiff svg ico raw cr2 nef psd ai xcf kra avif");
        Map(FDocs, "pdf doc docx odt rtf txt md xls xlsx xlsm csv ods ppt pptx odp ics epub one log");
        Map(FVideos, "mp4 mkv mov avi webm wmv m4v flv");
        Map(FAudio, "mp3 wav flac ogg m4a aac wma opus mid");
        Map(FArchives, "zip rar 7z tar gz bz2 xz iso");
        Map(FCad, "stl 3mf step stp obj fbx blend f3d gcode scad iges igs dxf dwg");
        Map(FCode, "py js ts cs cpp c h java json xml yaml yml html css bat cmd ps1 sh toe sln csproj ipynb");
        Map(FInstallers, "exe msi msix appx appinstaller");
        return d;
    }

    static readonly string[] GamePathMarkers =
    {
        @"\steamapps\common\", @"\epic games\", @"\gog games\", @"\gog galaxy\games\", @"\riot games\", @"\ubisoft game launcher\games\",
        @"\ea games\", @"\electronic arts\", @"\rockstar games\", @"\xboxgames\", @"\battle.net\", @"\games\", @"\gameforge\",
    };

    static readonly string[] GameUrlSchemes =
    {
        "steam://", "com.epicgames.launcher://", "uplay://", "ubisoft://", "origin://", "origin2://", "link2ea://",
        "battlenet://", "goggalaxy://", "riotclient://", "rockstar://", "minecraft://",
    };

    // ------------------------------------------------------------------ offline pass

    public static void ClassifyOffline(SortItem it)
    {
        string name = it.Name.ToLowerInvariant();
        string target = (it.Target ?? "").ToLowerInvariant();
        string exe = Path.GetFileNameWithoutExtension(target);
        string url = (it.Url ?? "").ToLowerInvariant();
        string args = (it.Arguments ?? "").ToLowerInvariant();

        // 1. well-known game titles (but not tools for them, like "GTA V Save Editor")
        bool isTool = Regex.IsMatch(name, @"\b(editor|trainer|mod manager|modmanager|save ?editor|cheat)\b");
        if (!isTool)
        foreach (var (pattern, group) in KnownGames)
            if (Regex.IsMatch(name, $@"\b({pattern})\b"))
            {
                Game(it, group, L.T("bekanntes Spiel"));
                if (url.StartsWith("steam://")) it.SteamAppId = SteamId(url);
                return;
            }

        // 2. launchers
        if (Regex.IsMatch(name, LauncherPattern))
        {
            Game(it, GLauncher, "");
            return;
        }

        // 3. game shortcuts from stores and launchers
        if (GameUrlSchemes.Any(url.StartsWith))
        {
            it.SteamAppId = url.StartsWith("steam://") ? SteamId(url) : null;
            Game(it, GMoreGames, StoreName(url));
            it.NeedsGenre = true;
            return;
        }
        if (target.Length > 0 && (GamePathMarkers.Any(target.Contains) || args.Contains("--launch-product") || args.Contains("--exec=\"launch")))
        {
            Game(it, GMoreGames, L.T("Spielordner"));
            it.NeedsGenre = true;
            return;
        }

        // 4. web links
        if (url.StartsWith("http://") || url.StartsWith("https://"))
        {
            Set(it, SortSection.Programs, PLinks);
            return;
        }

        // 5. shortcuts to documents or folders count as files of that type
        bool isShortcut = it.Extension is ".lnk" or ".url" or ".appref-ms";
        if (it.Extension == ".lnk" && target.Length > 0)
        {
            if (Directory.Exists(it.Target)) { Set(it, SortSection.Files, FFolders); return; }
            var text = Path.GetExtension(target);
            if (text is not (".exe" or ".bat" or ".cmd" or ".msc" or ".cpl" or "") && FileTypes.TryGetValue(text, out var tg))
            {
                Set(it, SortSection.Files, tg);
                return;
            }
        }

        // 6. programs by purpose
        if (isShortcut || (it.Extension == ".exe" && !Regex.IsMatch(name, "setup|install|update")))
        {
            string hay = $"{name} {exe} {target}";
            foreach (var (pattern, group) in Programs)
                if (Regex.IsMatch(hay, $@"(^|[\s\\/._-])({pattern})($|[\s\\/._-])"))
                {
                    Set(it, SortSection.Programs, group);
                    return;
                }
            Set(it, SortSection.Programs, PMore);
            it.MaybeGame = true; // may be a game installed somewhere unusual: checked online
            return;
        }

        // 7. plain files and folders
        if (it.IsDirectory) Set(it, SortSection.Files, FFolders);
        else Set(it, SortSection.Files, FileTypes.TryGetValue(it.Extension, out var g) ? g : FMore);
    }

    static void Game(SortItem it, string group, string source)
    {
        Set(it, SortSection.Games, group);
        it.Source = source;
    }

    static void Set(SortItem it, SortSection section, string group)
    {
        it.Section = section;
        it.Group = L.T(group);
    }

    static int? SteamId(string url)
    {
        var m = Regex.Match(url, @"steam://(?:rungameid|run)/(\d+)");
        return m.Success && int.TryParse(m.Groups[1].Value, out var id) ? id : null;
    }

    static string StoreName(string url) =>
        url.StartsWith("steam://") ? "Steam" :
        url.StartsWith("com.epicgames") ? "Epic" :
        url.StartsWith("uplay") || url.StartsWith("ubisoft") ? "Ubisoft" :
        url.StartsWith("battlenet") ? "Battle.net" :
        url.StartsWith("goggalaxy") ? "GOG" :
        url.StartsWith("riot") ? "Riot" : "EA";

    // ------------------------------------------------------------------ online pass (Steam + SteamSpy)

    static readonly HttpClient Http = CreateHttp();

    static HttpClient CreateHttp()
    {
        var h = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
        h.DefaultRequestHeaders.UserAgent.ParseAdd("DeskHaven/1.0");
        return h;
    }

    /// <summary>Highest priority first: the first bucket found among a game's top tags wins.</summary>
    static readonly (string Group, string[] Tags)[] TagBuckets =
    {
        (GShooter, new[] { "fps", "shooter", "hero shooter", "third-person shooter", "looter shooter", "arena shooter", "tactical", "battle royale", "extraction shooter" }),
        (GMoba, new[] { "moba" }),
        (GRacing, new[] { "racing", "driving", "automobile sim", "offroad", "motocross", "motorbike" }),
        (GSport, new[] { "sports", "football (soccer)", "soccer", "basketball", "golf", "skateboarding", "football (american)" }),
        (GRogue, new[] { "card game", "deckbuilding", "roguelike deckbuilder", "card battler", "roguelike", "rogue-like", "roguelite", "rogue-lite", "action roguelike", "bullet heaven", "dice", "survivors-like" }),
        (GParty, new[] { "party game", "party", "social deduction" }),
        (GHorror, new[] { "survival", "horror", "survival horror", "psychological horror", "zombies" }),
        (GRpg, new[] { "rpg", "action rpg", "jrpg", "crpg", "mmorpg", "arpg", "party-based rpg" }),
        (GStrategy, new[] { "strategy", "rts", "tower defense", "turn-based strategy", "grand strategy", "auto battler", "4x", "real time tactics" }),
        (GSim, new[] { "simulation", "city builder", "building", "management", "farming sim", "colony sim", "sandbox", "crafting", "automation", "base building", "life sim" }),
        (GCasual, new[] { "casual", "idler", "clicker", "puzzle", "cozy", "fishing", "relaxing" }),
        (GAction, new[] { "action", "adventure", "action-adventure", "platformer", "hack and slash", "souls-like", "fighting", "open world" }),
    };

    /// <summary>Steam genre ids: games and software ("Utilities", "Design & Illustration" ...).</summary>
    static readonly Dictionary<int, string> SteamGenres = new()
    {
        [9] = GRacing, [18] = GSport, [2] = GStrategy, [3] = GRpg, [28] = GSim, [4] = GCasual, [1] = GAction, [25] = GAction,
    };

    public static async Task ClassifyOnlineAsync(IReadOnlyList<SortItem> items, IProgress<(int Done, int Total)> progress, CancellationToken ct)
    {
        var todo = items.Where(i => i.NeedsGenre || i.MaybeGame).ToList();
        int done = 0;
        progress.Report((0, todo.Count));
        using var gate = new SemaphoreSlim(4);
        var tasks = todo.Select(async it =>
        {
            await gate.WaitAsync(ct);
            try { await LookUpAsync(it, ct); }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex) { Fences.Log.Error(ex); }
            finally
            {
                gate.Release();
                progress.Report((Interlocked.Increment(ref done), todo.Count));
            }
        });
        await Task.WhenAll(tasks);
    }

    static async Task LookUpAsync(SortItem it, CancellationToken ct)
    {
        int? appId = it.SteamAppId ?? await SearchSteamAsync(it.Name, ct);
        if (appId == null) return;

        var (type, genreIds) = await AppDetailsAsync(appId.Value, ct);
        bool isSoftware = genreIds.Any(id => id >= 50 && id <= 60);
        if (it.MaybeGame)
        {
            if (type != "game" || isSoftware) return; // a program after all
            it.MaybeGame = false;
            it.Section = SortSection.Games;
            it.Source = L.T("online erkannt");
        }

        string? group = await GenreFromTagsAsync(appId.Value, ct);
        group ??= genreIds.Select(id => SteamGenres.TryGetValue(id, out var g) ? g : null).FirstOrDefault(g => g != null);
        it.Group = L.T(group ?? GMoreGames);
        it.NeedsGenre = false;
        if (string.IsNullOrEmpty(it.Source)) it.Source = "Steam";
    }

    static string Normalize(string s) =>
        Regex.Replace(Regex.Replace(s.ToLowerInvariant(), @"\b(demo|playtest|launcher|open beta|beta)\b", ""), "[^a-z0-9]", "");

    static async Task<int?> SearchSteamAsync(string name, CancellationToken ct)
    {
        var url = "https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(name);
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, ct));
        if (!doc.RootElement.TryGetProperty("items", out var items)) return null;
        string want = Normalize(name);
        if (want.Length < 3) return null;
        foreach (var item in items.EnumerateArray().Take(5))
        {
            string got = Normalize(item.GetProperty("name").GetString() ?? "");
            bool similar = got == want || (Math.Min(got.Length, want.Length) >= 5 && (got.StartsWith(want) || want.StartsWith(got)));
            if (similar) return item.GetProperty("id").GetInt32();
        }
        return null;
    }

    static async Task<(string? Type, List<int> Genres)> AppDetailsAsync(int appId, CancellationToken ct)
    {
        var url = $"https://store.steampowered.com/api/appdetails?appids={appId}&filters=basic,genres&l=english";
        using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, ct));
        var genres = new List<int>();
        if (!doc.RootElement.TryGetProperty(appId.ToString(), out var root) ||
            !root.TryGetProperty("data", out var data) || data.ValueKind != JsonValueKind.Object) return (null, genres);
        string? type = data.TryGetProperty("type", out var t) ? t.GetString() : null;
        if (data.TryGetProperty("genres", out var gs))
            foreach (var g in gs.EnumerateArray())
                if (int.TryParse(g.GetProperty("id").GetString(), out var id)) genres.Add(id);
        return (type, genres);
    }

    static string? BucketFor(IEnumerable<string> tagsByVotes)
    {
        var top = tagsByVotes.Take(6).Select(t => t.ToLowerInvariant()).ToHashSet();
        foreach (var (group, bucketTags) in TagBuckets)
            if (bucketTags.Any(top.Contains)) return group;
        return null;
    }

    /// <summary>
    /// Genre from the community tags: first the Steam store page (has tags for every game),
    /// then SteamSpy (only knows older games). Results are cached on disk.
    /// </summary>
    static async Task<string?> GenreFromTagsAsync(int appId, CancellationToken ct)
    {
        if (GenreCache.TryGet(appId, out var cached)) return cached;
        string? group = null;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, $"https://store.steampowered.com/app/{appId}/?l=english");
            req.Headers.Add("Cookie", "birthtime=0; lastagecheckage=1-0-1990; wants_mature_content=1"); // skip the age gate
            using var resp = await Http.SendAsync(req, ct);
            var html = await resp.Content.ReadAsStringAsync(ct);
            var m = Regex.Match(html, @"InitAppTagModal\(\s*\d+,\s*(\[.*?\])\s*,", RegexOptions.Singleline);
            if (m.Success)
            {
                using var doc = JsonDocument.Parse(m.Groups[1].Value);
                group = BucketFor(doc.RootElement.EnumerateArray()
                    .Select(t => t.TryGetProperty("name", out var n) ? n.GetString() ?? "" : ""));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException) { Fences.Log.Error(ex); }

        if (group == null)
        {
            try
            {
                var url = $"https://steamspy.com/api.php?request=appdetails&appid={appId}";
                using var doc = JsonDocument.Parse(await Http.GetStringAsync(url, ct));
                if (doc.RootElement.TryGetProperty("tags", out var tags) && tags.ValueKind == JsonValueKind.Object)
                    group = BucketFor(tags.EnumerateObject()
                        .OrderByDescending(p => p.Value.ValueKind == JsonValueKind.Number ? p.Value.GetInt32() : 0)
                        .Select(p => p.Name));
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { Fences.Log.Error(ex); }
        }

        if (group != null) GenreCache.Set(appId, group);
        return group;
    }

    /// <summary>appId -> genre group, so a second run doesn't ask Steam again.</summary>
    static class GenreCache
    {
        static readonly string File_ = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskHaven", "genre-cache.json");
        static Dictionary<int, string>? _map;
        static readonly object Lock = new();

        static Dictionary<int, string> Map()
        {
            if (_map != null) return _map;
            try { _map = File.Exists(File_) ? JsonSerializer.Deserialize<Dictionary<int, string>>(File.ReadAllText(File_)) : null; }
            catch { }
            return _map ??= new();
        }

        public static bool TryGet(int id, out string? group)
        {
            lock (Lock) { var ok = Map().TryGetValue(id, out var g); group = g; return ok; }
        }

        public static void Set(int id, string group)
        {
            lock (Lock)
            {
                Map()[id] = group;
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(File_)!);
                    File.WriteAllText(File_, JsonSerializer.Serialize(_map));
                }
                catch (Exception ex) { Fences.Log.Error(ex); }
            }
        }
    }
}
