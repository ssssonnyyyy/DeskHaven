using System;
using System.IO;
using DeskHaven.Fences;
using DeskHaven.Native;
using Microsoft.Win32;

namespace DeskHaven;

/// <summary>
/// The app used to be called "DeskNest". Moves its settings folder, its fence folder and its
/// autostart entry over to the DeskHaven names. Safe to run on every start.
/// </summary>
internal static class LegacyMigration
{
    const string OldName = "DeskNest";

    public static string OldRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), OldName);

    public static void Run()
    {
        string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        Move(Path.Combine(appData, OldName), Path.Combine(appData, "DeskHaven"));
        Move(OldRoot, FenceManager.Root);

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", writable: true);
            if (key?.GetValue(OldName) is string)
            {
                key.DeleteValue(OldName, false);
                Autostart.Set(true);
            }
            // The build output folder changed with the target framework: don't autostart the stale exe.
            if (key?.GetValue("DeskHaven") is string run &&
                run.Contains(@"\net8.0-windows\DeskHaven.exe", StringComparison.OrdinalIgnoreCase))
                Autostart.Set(true);
        }
        catch (Exception ex) { Log.Error(ex); }
    }

    static void Move(string from, string to)
    {
        try
        {
            if (Directory.Exists(from) && !Directory.Exists(to)) Directory.Move(from, to);
        }
        catch (Exception ex) { Log.Error(ex); } // e.g. open in Explorer: retried on the next start
    }

    /// <summary>Points fence folders that still use the old root at the new one, once that exists.</summary>
    public static void FixPaths(LayoutFile layout)
    {
        if (!Directory.Exists(FenceManager.Root)) return;
        foreach (var list in new[] { layout.Fences, layout.Removed })
            foreach (var c in list)
                foreach (var t in c.Tabs)
                    if (FileOps.IsSameOrInside(t.Folder, OldRoot) && !Directory.Exists(t.Folder))
                        t.Folder = FenceManager.Root + t.Folder.Substring(OldRoot.Length);
    }
}
