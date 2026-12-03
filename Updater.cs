using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using DeskHaven.Fences;

namespace DeskHaven;

/// <summary>
/// Looks once after start for a newer release, downloads its installer, checks the SHA-256 GitHub
/// publishes for it and runs it silently. The installer waits for this process to end and starts
/// DeskHaven again.
/// </summary>
internal static class Updater
{
    const string Repo = "ssssonnyyyy/DeskHaven-Releases";
    const string Latest = "https://api.github.com/repos/" + Repo + "/releases/latest";

    internal sealed record Release(Version Version, string Name, string Url, string Sha256);

    /// <summary>Only an installed copy updates itself, never a build from source.</summary>
    static bool IsInstalled => File.Exists(Path.Combine(AppContext.BaseDirectory, "unins000.exe"));

    public static async Task RunAsync(Func<bool> busy, Func<bool> autostart, Action exit)
    {
        if (!IsInstalled) return;
        try
        {
            await Task.Delay(TimeSpan.FromSeconds(30)); // let Windows and the network settle
            using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("DeskHaven");

            var release = Parse(await http.GetStringAsync(Latest));
            var current = typeof(Updater).Assembly.GetName().Version!;
            if (release == null || release.Version <= new Version(current.Major, current.Minor, current.Build)) return;

            var dir = Path.Combine(Path.GetTempPath(), "DeskHaven-Update");
            Directory.CreateDirectory(dir);
            var setup = Path.Combine(dir, release.Name);
            var data = await http.GetByteArrayAsync(release.Url);
            if (!Convert.ToHexString(SHA256.HashData(data)).Equals(release.Sha256, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("Update: checksum of " + release.Name + " does not match.");
            await File.WriteAllBytesAsync(setup, data);

            while (busy()) await Task.Delay(TimeSpan.FromMinutes(1)); // don't close an open dialog

            // keep the autostart choice made inside the app
            Process.Start(new ProcessStartInfo(setup,
                "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /RELAUNCH /MERGETASKS=" + (autostart() ? "autostart" : "!autostart"))
            { UseShellExecute = true });
            exit();
        }
        catch (Exception ex)
        {
            Log.Error(ex); // offline etc.: try again at the next start
        }
    }

    /// <summary>The installer of a release answer, or null if there is none with a checksum.</summary>
    internal static Release? Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        if (!Version.TryParse(root.GetProperty("tag_name").GetString()?.TrimStart('v'), out var version)) return null;
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            var name = asset.GetProperty("name").GetString() ?? "";
            var url = asset.GetProperty("browser_download_url").GetString() ?? "";
            var digest = asset.TryGetProperty("digest", out var d) ? d.GetString() ?? "" : "";
            if (name == Path.GetFileName(name) && name.StartsWith("DeskHaven-Setup-") && name.EndsWith(".exe") &&
                url.StartsWith("https://github.com/" + Repo + "/") && digest.StartsWith("sha256:"))
                return new Release(version, name, url, digest[7..]);
        }
        return null;
    }
}
