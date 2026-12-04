using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Threading.Tasks;
using System.Windows;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>
/// Frames per second through Intel's PresentMon, which listens to Windows' own graphics events.
/// Nothing is injected into games. PresentMon is downloaded only after the user agrees, runs only while
/// an FPS value is on screen, and needs the account to be in the group "Performance Log Users".
/// </summary>
internal static class Fps
{
    const string FileName = "PresentMon-2.6.0-x64.exe";
    const string Address = "https://github.com/GameTechDev/PresentMon/releases/download/v2.6.0/" + FileName;
    const string Sha256 = "b2a706bc6ad475749e3b7e3409263aa1e6906d45bdcf993f6dbc0f660188f1af";

    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);

    static string Exe => Path.Combine(LayoutStore.Dir, "tools", FileName);
    public static bool Installed => File.Exists(Exe);

    static readonly object Gate = new();
    static readonly Dictionary<int, (string Name, int Count)> Frames = new();
    static Process? s_process;
    static long s_since, s_asked, s_failedAt;
    static System.Threading.Timer? s_idle;
    static string s_error = "";
    static (double? Value, string Text) s_last = (null, "…");

    const string PerformanceLogUsers = "S-1-5-32-559";

    /// <summary>Windows only lets members of "Performance Log Users" (or an elevated admin) listen to graphics events.</summary>
    static bool Allowed()
    {
        var me = new WindowsPrincipal(WindowsIdentity.GetCurrent());
        return me.IsInRole(new SecurityIdentifier(PerformanceLogUsers)) || me.IsInRole(WindowsBuiltInRole.Administrator);
    }

    static bool Verified() => File.Exists(Exe) &&
        Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(Exe))).Equals(Sha256, StringComparison.OrdinalIgnoreCase);

    /// <summary>The value to show, and a hint if something is missing.</summary>
    public static (double? Value, string Text, string Hint) Read()
    {
        if (!Installed) return (null, "–", L.T("FPS braucht einmalig eine Einrichtung: Rechtsklick → FPS einrichten."));
        s_asked = Environment.TickCount64;
        if (s_process == null && !Allowed())
            return (null, "–", L.T("FPS: Die Freigabe fehlt noch. Nach der Einrichtung einmal bei Windows ab- und wieder anmelden."));
        if (s_process == null)
        {
            if (s_failedAt != 0 && Environment.TickCount64 - s_failedAt < 30000) return (null, "–", s_error);
            Start();
            return (null, "…", s_error);
        }
        long now = Environment.TickCount64;
        if (now - s_since >= 1000)
        {
            GetWindowThreadProcessId(GetForegroundWindow(), out var front);
            lock (Gate)
            {
                double seconds = (now - s_since) / 1000.0;
                var apps = Frames.Where(f => !f.Value.Name.StartsWith("dwm", StringComparison.OrdinalIgnoreCase) &&
                                             f.Key != Environment.ProcessId).ToList();
                // the program in front, otherwise (widget on a second screen) the busiest one
                var pick = apps.Where(f => f.Key == (int)front).Concat(apps.OrderByDescending(f => f.Value.Count)).FirstOrDefault();
                s_last = pick.Value.Count == 0 ? (null, "–")
                    : (pick.Value.Count / seconds, $"{pick.Value.Count / seconds:0}  ·  {Path.GetFileNameWithoutExtension(pick.Value.Name)}");
                Frames.Clear();
                s_since = now;
            }
        }
        return (s_last.Value, s_last.Text, "");
    }

    static void Start()
    {
        try
        {
            if (!Verified()) { Fail(L.T("Die PresentMon-Datei ist verändert und wird nicht gestartet.")); return; }
            var info = new ProcessStartInfo(Exe)
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                Arguments = "--output_stdout --no_console_stats --stop_existing_session --session_name DeskHavenFps " +
                            "--no_track_display --no_track_gpu --no_track_input",
            };
            var p = new Process { StartInfo = info, EnableRaisingEvents = true };
            p.OutputDataReceived += (_, e) =>
            {
                // CSV: Application,ProcessID,… - one line per presented frame
                var parts = e.Data?.Split(',');
                if (parts == null || parts.Length < 2 || !int.TryParse(parts[1], out var id)) return;
                lock (Gate) Frames[id] = (parts[0], Frames.GetValueOrDefault(id).Count + 1);
            };
            p.ErrorDataReceived += (_, _) => { };
            p.Exited += (_, _) => OnUi(() =>
            {
                if (s_process != p) return;
                s_process = null;
                EndSession();
                Fail(L.T("PresentMon wurde unerwartet beendet."));
            });
            s_process = p;
            s_since = Environment.TickCount64;
            s_error = "";
            p.Start();
            p.BeginOutputReadLine();
            p.BeginErrorReadLine();
            s_idle ??= new System.Threading.Timer(_ => OnUi(() => { if (Environment.TickCount64 - s_asked > 8000) Stop(); }), null, 4000, 4000);
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            s_process = null;
            Fail(L.T("PresentMon lässt sich nicht starten."));
        }
    }

    static void OnUi(Action a) => Application.Current?.Dispatcher.BeginInvoke(a);

    /// <summary>
    /// Killing PresentMon leaves its Windows trace session running until the next start or a restart,
    /// so it is stopped by name. logman comes with Windows.
    /// </summary>
    static void EndSession()
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "logman.exe"), "stop DeskHavenFps -ets")
                { UseShellExecute = false, CreateNoWindow = true });
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    static void Fail(string why)
    {
        s_error = why;
        s_failedAt = Environment.TickCount64;
    }

    public static void Stop()
    {
        var p = s_process;
        s_process = null;
        s_idle?.Dispose();
        s_idle = null;
        if (p == null) return;
        try
        {
            p.Kill();
            p.WaitForExit(2000);
        }
        catch (Exception ex) { Log.Error(ex); }
        p.Dispose();
        EndSession();
    }

    /// <summary>Asks, downloads PresentMon from Intel's release page and requests the one-time permission.</summary>
    public static async Task SetupAsync()
    {
        if (MessageBox.Show(L.T("Für die FPS-Anzeige wird Folgendes eingerichtet:\n\n1. Download von PresentMon-2.6.0-x64.exe (Intel, kostenlos, ca. 1 MB) von github.com/GameTechDev/PresentMon.\n2. Dein Windows-Konto kommt in die Gruppe „Leistungsprotokollbenutzer“. Dafür fragt Windows einmal nach Adminrechten.\n\nDanach einmal ab- und wieder anmelden. Fortfahren?"),
                "DeskHaven", MessageBoxButton.YesNo, MessageBoxImage.Question, MessageBoxResult.No) != MessageBoxResult.Yes) return;
        try
        {
            if (!Verified())
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 8 * 1024 * 1024 };
                var bytes = await http.GetByteArrayAsync(Address);
                if (!Convert.ToHexString(SHA256.HashData(bytes)).Equals(Sha256, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("PresentMon: checksum mismatch");
                Directory.CreateDirectory(Path.GetDirectoryName(Exe)!);
                await File.WriteAllBytesAsync(Exe, bytes);
            }
            s_failedAt = 0;
            if (Allowed())
            {
                MessageBox.Show(L.T("Fertig. Das System-Widget zeigt jetzt die FPS."), "DeskHaven");
                return;
            }
            var me = WindowsIdentity.GetCurrent().User!.Value;
            // exit code 0: added or already a member; 1: Windows refused (e.g. some work or school accounts)
            var script = $"try {{ Add-LocalGroupMember -SID {PerformanceLogUsers} -Member {me} -ErrorAction Stop }} " +
                         "catch { if ($_.FullyQualifiedErrorId -notlike 'MemberExists*') { exit 1 } }; exit 0";
            var grant = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe"),
                $"-NoProfile -Command \"{script}\"")
            { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden };
            using var p = Process.Start(grant);
            if (p == null) return;
            await p.WaitForExitAsync();
            if (p.ExitCode != 0)
            {
                MessageBox.Show(L.T("Windows hat dein Konto nicht in die Gruppe „Leistungsprotokollbenutzer“ aufgenommen. Das passiert manchmal bei Firmen- oder Schulkonten. Ein Administrator kann es unter Computerverwaltung → Lokale Benutzer und Gruppen → Gruppen nachholen."), "DeskHaven", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            MessageBox.Show(L.T("Fertig. Bitte einmal bei Windows ab- und wieder anmelden, dann zeigt das System-Widget die FPS."), "DeskHaven");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            MessageBox.Show(L.T("Ohne die Adminfreigabe bleibt die FPS-Anzeige leer."), "DeskHaven");
        }
        catch (Exception ex)
        {
            Log.Error(ex);
            MessageBox.Show(L.T("Die Einrichtung hat nicht geklappt:") + "\n" + ex.Message, "DeskHaven");
        }
    }
}
