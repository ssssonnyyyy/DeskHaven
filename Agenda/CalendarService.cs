using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using DeskHaven.Fences;
using System.Windows.Threading;

namespace DeskHaven.Agenda;

/// <summary>
/// Fetches the subscribed calendars, shared by all calendar widgets. The addresses are secrets:
/// they are stored encrypted for this Windows user (DPAPI) and never written to the log.
/// </summary>
internal static class CalendarService
{
    static readonly string StorePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskHaven", "calendar.dat");

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30), MaxResponseContentBufferSize = 20_000_000 };
    static readonly DispatcherTimer Timer = new(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(15) };
    static Dictionary<string, string> _texts = new(); // address -> last good download
    static int _users, _generation;

    static CalendarService() => Timer.Tick += async (_, _) => await RefreshAsync();

    public static List<string> Addresses { get; private set; } = LoadAddresses();

    /// <summary>Message of the last failed refresh, empty if all calendars loaded.</summary>
    public static string Error { get; private set; } = "";
    public static bool Loaded { get; private set; }

    public static event Action? Changed;

    /// <summary>Downloads run only while at least one widget exists.</summary>
    public static void Attach()
    {
        if (_users++ > 0) return;
        Timer.Start();
        _ = RefreshAsync();
    }

    public static void Detach()
    {
        if (--_users == 0) Timer.Stop();
    }

    /// <summary>Accepts https and webcal addresses; null if the text is neither.</summary>
    public static string? Normalize(string text)
    {
        text = text.Trim();
        if (text.StartsWith("webcal://", StringComparison.OrdinalIgnoreCase)) text = "https://" + text[9..];
        return Uri.TryCreate(text, UriKind.Absolute, out var u) && u.Scheme == Uri.UriSchemeHttps ? text : null;
    }

    public static void SetAddresses(List<string> addresses)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(StorePath)!);
        if (addresses.Count == 0) File.Delete(StorePath);
        else File.WriteAllBytes(StorePath, ProtectedData.Protect(
            Encoding.UTF8.GetBytes(string.Join("\n", addresses)), null, DataProtectionScope.CurrentUser));
        Addresses = addresses;
        Loaded = false;
        Error = "";
        Changed?.Invoke();
        _ = RefreshAsync();
    }

    static List<string> LoadAddresses()
    {
        try
        {
            if (!File.Exists(StorePath)) return new();
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(StorePath), null, DataProtectionScope.CurrentUser);
            return Encoding.UTF8.GetString(plain).Split('\n', StringSplitOptions.RemoveEmptyEntries).ToList();
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            return new();
        }
    }

    public static async Task RefreshAsync()
    {
        int generation = ++_generation;
        var addresses = Addresses.ToList();
        var texts = new Dictionary<string, string>();
        string error = "";
        foreach (var address in addresses)
        {
            try
            {
                var text = await Http.GetStringAsync(address);
                if (!text.Contains("BEGIN:VCALENDAR")) throw new FormatException();
                texts[address] = text;
            }
            catch (Exception ex)
            {
                // Only a short reason: exception texts may contain the secret address.
                error = ex is FormatException
                    ? L.T("Die Adresse liefert keinen Kalender.")
                    : L.T("Kalender nicht erreichbar.");
                if (_texts.TryGetValue(address, out var old)) texts[address] = old; // keep showing the last state
            }
        }
        if (generation != _generation) return; // the addresses changed meanwhile
        _texts = texts;
        Error = error;
        Loaded = true;
        Changed?.Invoke();
    }

    public static List<Appointment> Upcoming(int days)
    {
        var now = DateTime.Now;
        var all = new List<Appointment>();
        for (int i = 0; i < Addresses.Count; i++)
        {
            if (!_texts.TryGetValue(Addresses[i], out var text)) continue;
            try { all.AddRange(Ics.Read(text, now, now.Date.AddDays(days), i)); }
            catch (Exception ex) { Log.Error(ex); }
        }
        return all.OrderBy(a => a.Start).ThenByDescending(a => a.AllDay).ThenBy(a => a.Title).ToList();
    }
}
