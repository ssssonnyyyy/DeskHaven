using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>What Steam already knows locally about a game shortcut: cover art and last play time. No network.</summary>
internal static class GameInfo
{
    static string? _steam;
    static readonly Dictionary<string, ImageSource?> Covers = new();

    static string Steam => _steam ??= (Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")?
        .GetValue("SteamPath") as string ?? "").Replace('/', '\\');

    static int? AppId(string path)
    {
        if (!path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            foreach (var line in File.ReadLines(path))
            {
                var m = Regex.Match(line, @"^URL=steam://(?:rungameid|run)/(\d+)", RegexOptions.IgnoreCase);
                if (m.Success && int.TryParse(m.Groups[1].Value, out var id)) return id;
            }
        }
        catch { }
        return null;
    }

    /// <summary>Later of: started from DeskHaven, or Steam's own record.</summary>
    public static DateTime LastPlayed(string path)
    {
        var own = LaunchLog.LastOpened(path);
        if (AppId(path) is not int id || Steam.Length == 0) return own;
        try
        {
            var libraries = new List<string> { Steam };
            var list = Path.Combine(Steam, @"steamapps\libraryfolders.vdf");
            if (File.Exists(list))
                libraries.AddRange(Regex.Matches(File.ReadAllText(list), "\"path\"\\s+\"([^\"]+)\"")
                    .Select(m => m.Groups[1].Value.Replace(@"\\", @"\")));
            foreach (var lib in libraries)
            {
                var acf = Path.Combine(lib, "steamapps", $"appmanifest_{id}.acf");
                if (!File.Exists(acf)) continue;
                var m = Regex.Match(File.ReadAllText(acf), "\"LastPlayed\"\\s+\"(\\d+)\"");
                if (!m.Success) continue;
                var steam = DateTimeOffset.FromUnixTimeSeconds(long.Parse(m.Groups[1].Value)).UtcDateTime;
                return steam > own ? steam : own;
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        return own;
    }

    static string CoverDir => Path.Combine(LayoutStore.Dir, "covers");

    static string CoverName(string path) => Convert.ToHexString(
        System.Security.Cryptography.SHA1.HashData(System.Text.Encoding.UTF8.GetBytes(path.ToLowerInvariant())));

    public static string? OwnCover(string path) => Directory.Exists(CoverDir)
        ? Directory.EnumerateFiles(CoverDir, CoverName(path) + ".*").FirstOrDefault() : null;

    /// <summary>Copies the picture into DeskHaven's data, or removes it when <paramref name="picture"/> is null.</summary>
    public static void SetOwnCover(string path, string? picture)
    {
        try
        {
            if (OwnCover(path) is string old) File.Delete(old); // our own copy only
            if (picture == null) return;
            Load(picture, 32); // fails here for files that are no picture
            Directory.CreateDirectory(CoverDir);
            File.Copy(picture, Path.Combine(CoverDir, CoverName(path) + Path.GetExtension(picture).ToLowerInvariant()), true);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            System.Windows.MessageBox.Show(ex.Message, "DeskHaven");
        }
    }

    public static ImageSource? Cover(string path, int widthPx)
    {
        try
        {
            if (OwnCover(path) is string own) return Load(own, widthPx);
        }
        catch (Exception ex) { Log.Error(ex); }
        if (AppId(path) is not int id || Steam.Length == 0) return null;
        var key = id + "/" + widthPx;
        if (Covers.TryGetValue(key, out var cached)) return cached;

        ImageSource? image = null;
        try
        {
            var cache = Path.Combine(Steam, @"appcache\librarycache");
            var file = Path.Combine(cache, $"{id}_library_600x900.jpg"); // older Steam layout
            if (!File.Exists(file))
            {
                var dir = Path.Combine(cache, id.ToString());
                file = !Directory.Exists(dir) ? "" : Directory.EnumerateFiles(dir, "*.jpg", SearchOption.AllDirectories)
                    .FirstOrDefault(f => Path.GetFileName(f).StartsWith("library_600x900") || Path.GetFileName(f).StartsWith("library_capsule")) ?? "";
            }
            if (file.Length > 0 && File.Exists(file)) image = Load(file, widthPx);
        }
        catch (Exception ex) { Log.Error(ex); }
        return Covers[key] = image;
    }

    internal static BitmapImage Load(string file, int widthPx)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
        bmp.DecodePixelWidth = widthPx;
        bmp.UriSource = new Uri(file);
        bmp.EndInit();
        bmp.Freeze();
        return bmp;
    }
}
