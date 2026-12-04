using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskHaven.Fences;
using DeskHaven.Native;

namespace DeskHaven.Extras;

/// <summary>
/// Covers for games that Steam knows nothing about: the Epic Games Launcher's own tall picture
/// (downloaded once from Epic), otherwise one painted from the program icon.
/// </summary>
internal static class AutoCover
{
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
    static readonly Dictionary<string, ImageSource?> Painted = new();

    static string CacheDir => Path.Combine(LayoutStore.Dir, "covers-epic");

    static string EpicData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Epic", "EpicGamesLauncher", "Data");

    /// <summary>The catalog item id of an Epic shortcut, or null.</summary>
    static string? EpicItem(string path)
    {
        if (!path.EndsWith(".url", StringComparison.OrdinalIgnoreCase)) return null;
        try
        {
            var m = Regex.Match(File.ReadAllText(path), @"com\.epicgames\.launcher://apps/([^?\r\n]+)");
            if (!m.Success) return null;
            var parts = Uri.UnescapeDataString(m.Groups[1].Value).Split(':');
            if (parts.Length == 3) return Regex.IsMatch(parts[1], "^[0-9a-zA-Z]+$") ? parts[1] : null;
            // older shortcuts only name the app: the installed manifests know its item
            return Installed().GetValueOrDefault(parts[0]);
        }
        catch (Exception ex) { Log.Error(ex); }
        return null;
    }

    static (DateTime Stamp, Dictionary<string, string> Items) s_installed = (DateTime.MinValue, new());

    /// <summary>App name → catalog item of the installed Epic games, read again only when the manifests change.</summary>
    static Dictionary<string, string> Installed()
    {
        var manifests = Path.Combine(EpicData, "Manifests");
        if (!Directory.Exists(manifests)) return s_installed.Items;
        var stamp = Directory.GetLastWriteTimeUtc(manifests);
        if (stamp == s_installed.Stamp) return s_installed.Items;
        var items = new Dictionary<string, string>();
        foreach (var file in Directory.EnumerateFiles(manifests, "*.item"))
        {
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(file));
                var root = doc.RootElement;
                if (root.TryGetProperty("AppName", out var app) && root.TryGetProperty("CatalogItemId", out var id) &&
                    app.GetString() is { } a && id.GetString() is { } i) items[a] = i;
            }
            catch (Exception ex) { Log.Error(ex); }
        }
        s_installed = (stamp, items);
        return items;
    }

    static (DateTime Stamp, string Json) s_catalog = (DateTime.MinValue, "");

    /// <summary>The launcher's catalog (about 1 MB, base64), decoded once per version of the file.</summary>
    static async Task<string?> CatalogJson()
    {
        var file = Path.Combine(EpicData, "Catalog", "catcache.bin");
        if (!File.Exists(file)) return null;
        var stamp = File.GetLastWriteTimeUtc(file);
        if (stamp != s_catalog.Stamp)
            s_catalog = (stamp, Encoding.UTF8.GetString(Convert.FromBase64String(await File.ReadAllTextAsync(file))));
        return s_catalog.Json;
    }

    /// <summary>Only bytes that really are a picture are kept; an error page would otherwise stay as a cover for good.</summary>
    static bool IsPicture(byte[] bytes)
    {
        try
        {
            var frame = BitmapDecoder.Create(new MemoryStream(bytes), BitmapCreateOptions.None, BitmapCacheOption.OnLoad).Frames[0];
            return frame.PixelWidth > 0;
        }
        catch (Exception) { return false; }
    }

    /// <summary>Address of the tall box art in the launcher's catalog cache.</summary>
    internal static string? TallImageUrl(string catalogJson, string item)
    {
        using var doc = JsonDocument.Parse(catalogJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
        foreach (var e in doc.RootElement.EnumerateArray())
        {
            if (!e.TryGetProperty("id", out var id) || id.GetString() != item || !e.TryGetProperty("keyImages", out var images)) continue;
            foreach (var img in images.EnumerateArray())
                if (img.TryGetProperty("type", out var type) && type.GetString() == "DieselGameBoxTall" &&
                    img.TryGetProperty("url", out var url)) return url.GetString();
        }
        return null;
    }

    static bool FromEpic(Uri uri) => uri.Scheme == Uri.UriSchemeHttps &&
        new[] { ".epicgames.com", ".unrealengine.com" }.Any(d => uri.Host.EndsWith(d, StringComparison.OrdinalIgnoreCase));

    /// <summary>The stored Epic cover; if there is none yet, null.</summary>
    public static ImageSource? Stored(string path, int widthPx)
    {
        try
        {
            if (EpicItem(path) is { } item)
            {
                var file = Path.Combine(CacheDir, item + ".img");
                if (File.Exists(file)) return LoadOrDrop(file, widthPx);
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        return null;
    }

    /// <summary>Downloads the Epic cover once. True if a new one arrived.</summary>
    public static async Task<bool> FetchAsync(string path)
    {
        try
        {
            if (EpicItem(path) is not { } item) return false;
            var file = Path.Combine(CacheDir, item + ".img");
            if (File.Exists(file) || !Asked.Add("epic:" + item) || await CatalogJson() is not { } json) return false;
            if (EpicUri(TallImageUrl(json, item)) is not { } uri) return false;
            var bytes = await Http.GetByteArrayAsync(uri);
            if (!IsPicture(bytes)) return false;
            Directory.CreateDirectory(CacheDir);
            await File.WriteAllBytesAsync(file, bytes);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return false;
        }
    }

    // ---- games of other launchers: optionally looked up by name in Steam's public catalog

    static string Plain(string name) => new(name.Where(char.IsLetterOrDigit).Select(char.ToLowerInvariant).ToArray());

    static string OnlineFile(string name) => Path.Combine(CacheDir, "name-" + Convert.ToHexString(
        System.Security.Cryptography.SHA1.HashData(Encoding.UTF8.GetBytes(Plain(name)))) + ".img");

    public static ImageSource? Found(string name, int widthPx)
    {
        try { return File.Exists(OnlineFile(name)) ? LoadOrDrop(OnlineFile(name), widthPx) : null; }
        catch (Exception ex) { Log.Error(ex); return null; }
    }

    static readonly HashSet<string> Asked = new();

    /// <summary>Only an exact title match counts. The name is the only thing sent. True if a cover arrived.</summary>
    public static async Task<bool> SearchAsync(string name)
    {
        var plain = Plain(name);
        if (plain.Length < 3 || File.Exists(OnlineFile(name)) || !Asked.Add(plain)) return false;
        try
        {
            var json = await Http.GetStringAsync("https://store.steampowered.com/api/storesearch/?l=english&cc=US&term=" + Uri.EscapeDataString(name));
            using var doc = JsonDocument.Parse(json);
            foreach (var item in doc.RootElement.GetProperty("items").EnumerateArray())
            {
                if (Plain(item.GetProperty("name").GetString() ?? "") != plain) continue;
                var bytes = await Http.GetByteArrayAsync(
                    $"https://shared.cloudflare.steamstatic.com/store_item_assets/steam/apps/{item.GetProperty("id").GetInt32()}/library_600x900.jpg");
                if (!IsPicture(bytes)) return false;
                Directory.CreateDirectory(CacheDir);
                await File.WriteAllBytesAsync(OnlineFile(name), bytes);
                return true;
            }
        }
        catch (HttpRequestException) { } // offline, or this game has no tall picture
        catch (Exception ex) { Log.Error(ex); }
        return false;
    }

    /// <summary>A stored cover; one that cannot be read (from an older version) is removed so it is fetched again.</summary>
    static ImageSource? LoadOrDrop(string file, int widthPx)
    {
        try { return GameInfo.Load(file, widthPx); }
        catch (Exception ex)
        {
            Log.Error(ex);
            try { File.Delete(file); } catch (Exception) { }
            return null;
        }
    }

    static Uri? EpicUri(string? url) =>
        url != null && Uri.TryCreate(url, UriKind.Absolute, out var uri) && FromEpic(uri) ? uri : null;

    /// <summary>A cover from the icon: its main color as background, the icon large, the name below.</summary>
    public static ImageSource? Paint(string path, string name, int widthPx)
    {
        var key = path + "|" + widthPx;
        if (Painted.TryGetValue(key, out var done)) return done;
        if (Painted.Count > 400) Painted.Clear(); // e.g. after many icon sizes; they are quickly painted again
        ImageSource? result = null;
        try
        {
            if (ShellIcons.Get(path, widthPx) is BitmapSource icon)
            {
                var bgra = new FormatConvertedBitmap(icon, PixelFormats.Bgra32, null, 0);
                var px = new byte[bgra.PixelWidth * bgra.PixelHeight * 4];
                bgra.CopyPixels(px, bgra.PixelWidth * 4, 0);
                var opaque = new MemoryStream();
                for (int i = 0; i < px.Length; i += 4)
                    if (px[i + 3] >= 128) opaque.Write(px, i, 4);
                var main = opaque.Length == 0 ? Color.FromRgb(60, 60, 70) : WallpaperColor.FromPixels(opaque.ToArray());

                int w = widthPx, h = widthPx * 3 / 2;
                var visual = new DrawingVisual();
                using (var dc = visual.RenderOpen())
                {
                    var light = Color.FromRgb((byte)Math.Min(255, main.R * 1.7 + 25), (byte)Math.Min(255, main.G * 1.7 + 25), (byte)Math.Min(255, main.B * 1.7 + 25));
                    var dark = Color.FromRgb((byte)(main.R / 2), (byte)(main.G / 2), (byte)(main.B / 2));
                    dc.DrawRectangle(new LinearGradientBrush(light, dark, 70), null, new Rect(0, 0, w, h));
                    double size = w * 0.62;
                    dc.DrawImage(icon, new Rect((w - size) / 2, h * 0.38 - size / 2, size, size));
                    var text = new FormattedText(name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                        new Typeface(new FontFamily("Segoe UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal),
                        w * 0.12, Brushes.White, 1.0)
                    { MaxTextWidth = w * 0.9, MaxLineCount = 3, TextAlignment = TextAlignment.Center, Trimming = TextTrimming.CharacterEllipsis };
                    dc.DrawText(text, new Point(w * 0.05, h * 0.72));
                }
                var bmp = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                bmp.Render(visual);
                bmp.Freeze();
                result = bmp;
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        return Painted[key] = result;
    }
}
