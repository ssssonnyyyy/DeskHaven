using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using DeskHaven.Fences;

namespace DeskHaven.Extras;

/// <summary>Opens things and remembers when, for "last played" and the quick search ranking.</summary>
internal static class LaunchLog
{
    static string FilePath => Path.Combine(LayoutStore.Dir, "launches.json");
    static Dictionary<string, DateTime>? _times;

    static Dictionary<string, DateTime> Times
    {
        get
        {
            if (_times != null) return _times;
            _times = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (File.Exists(FilePath))
                    foreach (var p in JsonSerializer.Deserialize<Dictionary<string, DateTime>>(File.ReadAllText(FilePath))!)
                        _times[p.Key] = p.Value;
            }
            catch (Exception ex) { Log.Error(ex); }
            return _times;
        }
    }

    public static DateTime LastOpened(string path) => Times.TryGetValue(path, out var t) ? t : DateTime.MinValue;

    public static void Open(string path)
    {
        try
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(path) });
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) { return; } // UAC cancelled
        catch (Exception ex)
        {
            Log.Error(ex);
            System.Windows.MessageBox.Show(L.F("„{0}“ konnte nicht geöffnet werden.\n\n{1}", Path.GetFileName(path), ex.Message), "DeskHaven");
            return;
        }
        Times[path] = DateTime.UtcNow;
        try
        {
            Directory.CreateDirectory(LayoutStore.Dir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(Times));
        }
        catch (Exception ex) { Log.Error(ex); }
    }
}
