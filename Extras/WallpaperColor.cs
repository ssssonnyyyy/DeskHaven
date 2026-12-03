using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>
/// A calm tone taken from the desktop background. With Wallpaper Engine running, its preview picture
/// of the selected wallpaper is used, otherwise the Windows wallpaper file.
/// </summary>
internal static class WallpaperColor
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern bool SystemParametersInfo(int action, int param, StringBuilder value, int flags);

    /// <summary>The picture the color comes from, or null.</summary>
    public static string? Source()
    {
        try
        {
            if (WallpaperEnginePreview() is string preview) return preview;
        }
        catch (Exception ex) { Log.Error(ex); }
        var path = new StringBuilder(520);
        return SystemParametersInfo(0x0073 /* SPI_GETDESKWALLPAPER */, path.Capacity, path, 0) && File.Exists(path.ToString())
            ? path.ToString() : null;
    }

    static string? WallpaperEnginePreview()
    {
        using var process = Process.GetProcessesByName("wallpaper64").Concat(Process.GetProcessesByName("wallpaper32")).FirstOrDefault();
        var exe = process?.MainModule?.FileName;
        if (exe == null) return null;
        var config = Path.Combine(Path.GetDirectoryName(exe)!, "config.json");
        if (!File.Exists(config)) return null;
        using var doc = JsonDocument.Parse(File.ReadAllText(config));
        var file = FindSelected(doc.RootElement);
        var dir = file == null ? null : Path.GetDirectoryName(file.Replace('/', '\\'));
        if (dir == null || !Directory.Exists(dir)) return null;
        return new[] { "preview.jpg", "preview.png", "preview.gif", "preview.jpeg" }
            .Select(n => Path.Combine(dir, n)).FirstOrDefault(File.Exists);
    }

    /// <summary>First "file" below any "selectedwallpapers" node.</summary>
    internal static string? FindSelected(JsonElement e, bool inside = false)
    {
        if (e.ValueKind != JsonValueKind.Object) return null;
        foreach (var p in e.EnumerateObject())
        {
            if (inside && p.Name == "file" && p.Value.ValueKind == JsonValueKind.String) return p.Value.GetString();
            if (FindSelected(p.Value, inside || p.Name == "selectedwallpapers") is string found) return found;
        }
        return null;
    }

    public static Color? FromFile(string file)
    {
        try
        {
            // animated previews often start black, so several frames spread over the loop are counted
            var frames = BitmapDecoder.Create(new Uri(file), BitmapCreateOptions.IgnoreImageCache, BitmapCacheOption.OnLoad).Frames;
            var all = new System.IO.MemoryStream();
            int step = Math.Max(1, frames.Count / 8);
            for (int f = 0; f < frames.Count; f += step)
            {
                var small = new TransformedBitmap(frames[f], new ScaleTransform(64.0 / frames[f].PixelWidth, 64.0 / frames[f].PixelWidth));
                var image = new FormatConvertedBitmap(small, PixelFormats.Bgra32, null, 0);
                var one = new byte[image.PixelWidth * image.PixelHeight * 4];
                image.CopyPixels(one, image.PixelWidth * 4, 0);
                for (int i = 0; i < one.Length; i += 4)
                    if (one[i + 3] >= 128) all.Write(one, i, 4); // animation frames are partly transparent
            }
            var px = all.ToArray();
            if (px.Length == 0) return null;
            return FromPixels(px);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return null;
        }
    }

    /// <summary>Most prominent colorful hue (12 buckets), darkened so light text stays readable.</summary>
    internal static Color FromPixels(byte[] bgra)
    {
        var weight = new double[12];
        var sum = new double[12, 3];
        double allR = 0, allG = 0, allB = 0;
        int n = bgra.Length / 4;
        for (int i = 0; i < bgra.Length; i += 4)
        {
            double b = bgra[i], g = bgra[i + 1], r = bgra[i + 2];
            allR += r; allG += g; allB += b;
            double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
            if (max < 40 || d / max < 0.25) continue; // black and grey say nothing about the mood
            double hue = max == r ? (g - b) / d : max == g ? 2 + (b - r) / d : 4 + (r - g) / d;
            int k = (int)Math.Floor((hue * 60 + 360) % 360 / 30) % 12;
            double s = d / max * max / 255;
            weight[k] += s;
            sum[k, 0] += r * s; sum[k, 1] += g * s; sum[k, 2] += b * s;
        }
        int best = Array.IndexOf(weight, weight.Max());
        double cr, cg, cb;
        if (weight[best] > n * 0.02) { cr = sum[best, 0] / weight[best]; cg = sum[best, 1] / weight[best]; cb = sum[best, 2] / weight[best]; }
        else { cr = allR / n; cg = allG / n; cb = allB / n; }
        double scale = Math.Min(1, 90 / Math.Max(1, Math.Max(cr, Math.Max(cg, cb))));
        return Color.FromRgb((byte)(cr * scale), (byte)(cg * scale), (byte)(cb * scale));
    }
}
