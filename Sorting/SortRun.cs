using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using DeskHaven.Fences;
using DeskHaven.Native;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Sorting;

public enum SortMode { PerGroup, Tabs, Single, Skip }

public sealed class MoveRecord
{
    public string From { get; set; } = "";
    public string To { get; set; } = "";
    public bool Elevated { get; set; }
}

/// <summary>What a sort run did, so it can be undone (saved next to the layout).</summary>
public sealed class SortLog
{
    public DateTime Started { get; set; } = DateTime.Now;
    public List<MoveRecord> Moves { get; set; } = new();
    public List<string> Havens { get; set; } = new();
    public List<string> CreatedFolders { get; set; } = new();
    /// <summary>Havens taken apart for re-sorting, exactly as they were before.</summary>
    public List<FenceConfig> DissolvedHavens { get; set; } = new();
    /// <summary>Folders of those havens that ended up empty and were deleted.</summary>
    public List<string> DeletedFolders { get; set; } = new();

    static string FilePath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "DeskHaven", "last-sort.json");

    public static bool Exists => File.Exists(FilePath);

    public static SortLog? Load()
    {
        try { return File.Exists(FilePath) ? JsonSerializer.Deserialize<SortLog>(File.ReadAllText(FilePath)) : null; }
        catch (Exception ex) { Log.Error(ex); return null; }
    }

    public void Save()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, new JsonSerializerOptions { WriteIndented = true }));
    }

    public static void Delete() { try { File.Delete(FilePath); } catch { } }
}

public sealed record SectionResult(int Havens, int Moved, int Failed, int NeedAdminDeclined);

/// <summary>Turns the wizard's decisions into havens and moves the files.</summary>
internal sealed class SortRun
{
    readonly FenceManager _manager;
    List<RECT> _occupied;
    readonly List<string> _toDissolve;
    bool _dissolved, _finished;
    public SortLog Log { get; } = new();

    /// <param name="resortHavens">Ids of havens whose contents are sorted anew.</param>
    public SortRun(FenceManager manager, IEnumerable<string> resortHavens)
    {
        _manager = manager;
        _toDissolve = resortHavens.ToList();
        _occupied = manager.HavenRects();
    }

    /// <summary>
    /// Before the first change: closes the havens being re-sorted (files stay in their folders),
    /// so their names can be reused and their space is free for the new havens.
    /// </summary>
    void DissolveOnce()
    {
        if (_dissolved) return;
        _dissolved = true;
        foreach (var id in _toDissolve)
        {
            var c = _manager.TakeHaven(id);
            if (c != null) Log.DissolvedHavens.Add(Clone(c));
        }
        _occupied = _manager.HavenRects();
        Log.Save();
    }

    static FenceConfig Clone(FenceConfig c) => JsonSerializer.Deserialize<FenceConfig>(JsonSerializer.Serialize(c))!;

    /// <summary>
    /// End of the wizard: whatever is left in the old havens' folders (e.g. a skipped step) gets
    /// its haven back; old folders that are now empty are deleted. Safe to call more than once.
    /// </summary>
    public void Finish()
    {
        if (_finished) return;
        _finished = true;
        if (Log.DissolvedHavens.Count == 0) return;
        foreach (var original in Log.DissolvedHavens)
        {
            var keep = Clone(original);
            keep.Tabs.RemoveAll(t => !Directory.Exists(t.Folder) || IsEmpty(t.Folder) || _manager.IsReferenced(t.Folder));
            foreach (var t in original.Tabs)
            {
                if (!Directory.Exists(t.Folder) || !IsEmpty(t.Folder) || _manager.IsReferenced(t.Folder)) continue;
                try { Directory.Delete(t.Folder); Log.DeletedFolders.Add(t.Folder); }
                catch (Exception ex) { Fences.Log.Error(ex); }
            }
            if (keep.Tabs.Count > 0)
            {
                keep.ActiveTab = 0;
                _manager.PutBackHaven(keep);
            }
        }
        Log.Save();
    }

    static bool IsEmpty(string folder) => !Directory.EnumerateFileSystemEntries(folder).Any();

    /// <summary>The havens (title + groups) a section would produce, for the preview.</summary>
    public static List<(string Title, List<(string Group, List<SortItem> Items)> Tabs)> Plan(
        SortSection section, IEnumerable<SortItem> items, SortMode mode, bool mergeSmall)
    {
        var result = new List<(string, List<(string, List<SortItem>)>)>();
        var chosen = items.Where(i => i.Include).ToList();
        if (mode == SortMode.Skip || chosen.Count == 0) return result;

        string other = Classifier.OtherGroup(section);
        string Clean(string g) => string.IsNullOrWhiteSpace(g) ? other : g.Trim();
        var groups = chosen.GroupBy(i => Clean(i.Group)).Select(g => (Group: g.Key, Items: g.ToList())).ToList();

        if (mergeSmall && groups.Count > 1)
        {
            var small = groups.Where(g => g.Items.Count == 1 && g.Group != other).ToList();
            if (small.Count > 0)
            {
                groups.RemoveAll(g => small.Contains(g));
                var rest = groups.FirstOrDefault(g => g.Group == other);
                var merged = small.SelectMany(g => g.Items).Concat(rest.Items ?? new List<SortItem>()).ToList();
                groups.RemoveAll(g => g.Group == other);
                groups.Add((other, merged));
            }
        }
        // largest groups first, "other" always last
        groups = groups.OrderBy(g => g.Group == other).ThenByDescending(g => g.Items.Count).ThenBy(g => g.Group).ToList();

        string sectionName = Classifier.SectionName(section);
        switch (mode)
        {
            case SortMode.PerGroup:
                foreach (var g in groups) result.Add((g.Group, new List<(string, List<SortItem>)> { g }));
                break;
            case SortMode.Tabs:
                result.Add((sectionName, groups));
                break;
            case SortMode.Single:
                result.Add((sectionName, new List<(string, List<SortItem>)> { (sectionName, groups.SelectMany(g => g.Items).ToList()) }));
                break;
        }
        return result;
    }

    public async Task<SectionResult> ApplyAsync(SortSection section, IEnumerable<SortItem> items, SortMode mode, bool mergeSmall)
    {
        var plan = Plan(section, items, mode, mergeSmall);
        int havens = 0, moved = 0, failed = 0, declined = 0;
        if (plan.Count > 0) DissolveOnce();
        var elevated = new List<(SortItem Item, MoveRecord Rec)>();

        foreach (var (title, groups) in plan)
        {
            // 1. folders and the haven first, so the folder watcher finds them already in use
            var newTabs = new List<FenceTab>();
            var folders = new List<(string Folder, List<SortItem> Items)>();
            foreach (var (group, groupItems) in groups)
            {
                var folder = Path.Combine(FenceManager.Root, SafeName(group));
                bool inUse = Directory.Exists(folder) && _manager.IsReferenced(folder);
                if (!Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                    Log.CreatedFolders.Add(folder);
                }
                if (!inUse) newTabs.Add(new FenceTab { Title = Path.GetFileName(folder), Folder = folder });
                folders.Add((folder, groupItems));
            }
            if (newTabs.Count > 0)
            {
                int maxItems = folders.Where(f => newTabs.Any(t => t.Folder == f.Folder)).Max(f => f.Items.Count);
                var id = _manager.CreateHaven(newTabs, Place(maxItems));
                Log.Havens.Add(id);
                havens++;
            }

            // 2. move the items
            foreach (var (folder, groupItems) in folders)
                foreach (var it in groupItems)
                {
                    if (FileOps.PathsEqual(Path.GetDirectoryName(it.Path), folder)) { moved++; continue; } // already there
                    var to = UniquePath(Path.Combine(folder, Path.GetFileName(it.Path)));
                    var rec = new MoveRecord { From = it.Path, To = to, Elevated = it.IsPublic };
                    if (it.IsPublic) { elevated.Add((it, rec)); continue; }
                    if (TryMove(it.Path, to)) { Log.Moves.Add(rec); moved++; }
                    else failed++;
                }
        }

        // 3. the shared desktop needs admin rights: one UAC prompt for all of them
        if (elevated.Count > 0)
        {
            var ok = await ElevatedMover.RunAsync(elevated.Select(e => e.Rec).ToList());
            for (int i = 0; i < elevated.Count; i++)
            {
                if (ok == null) { declined++; continue; }
                if (ok[i]) { Log.Moves.Add(elevated[i].Rec); moved++; }
                else failed++;
            }
        }

        Log.Save();
        _manager.RefreshAll();
        return new SectionResult(havens, moved, failed, declined);
    }

    // ------------------------------------------------------------------ helpers

    static string SafeName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
        name = name.Trim().TrimEnd('.');
        return name.Length == 0 ? "DeskHaven" : name;
    }

    static string UniquePath(string path)
    {
        if (!File.Exists(path) && !Directory.Exists(path)) return path;
        string dir = Path.GetDirectoryName(path)!, stem = Path.GetFileNameWithoutExtension(path), ext = Path.GetExtension(path);
        for (int i = 2; ; i++)
        {
            var p = Path.Combine(dir, $"{stem} ({i}){ext}");
            if (!File.Exists(p) && !Directory.Exists(p)) return p;
        }
    }

    internal static bool TryMove(string from, string to)
    {
        try
        {
            if (Directory.Exists(from)) Directory.Move(from, to);
            else File.Move(from, to);
            return true;
        }
        catch (Exception ex)
        {
            Fences.Log.Error(ex); // in use, no rights, other drive for a folder ...
            return false;
        }
    }

    /// <summary>Finds a free spot for a new haven on the primary screen (physical pixels).</summary>
    RECT Place(int itemCount)
    {
        var work = System.Windows.Forms.Screen.PrimaryScreen!.WorkingArea;
        double scale = DesktopLayer.ScaleAt(new POINT { X = work.Left + 10, Y = work.Top + 10 }, out _);
        var s = _manager.Settings;
        double itemW = s.ShowLabels ? Math.Max(76, s.IconSize + 36) : s.IconSize + 14;
        double itemH = s.IconSize + (s.ShowLabels ? 44 : 14);
        int cols = Math.Clamp((int)Math.Ceiling(Math.Sqrt(itemCount * 1.6)), 2, 6);
        int rows = Math.Clamp((int)Math.Ceiling(itemCount / (double)cols), 1, 5);
        int w = (int)((cols * itemW + 28) * scale), h = (int)((36 + rows * itemH + 20) * scale);
        int gap = (int)(14 * scale), step = (int)(16 * scale);

        // start right of the desktop icon columns, left to right, top to bottom
        for (int y = work.Top + gap; y + h <= work.Bottom; y += step)
            for (int x = work.Left + (int)(120 * scale); x + w <= work.Right - gap; x += step)
            {
                var r = new RECT { Left = x, Top = y, Right = x + w, Bottom = y + h };
                if (_occupied.Any(o => Overlaps(o, r, gap))) continue;
                _occupied.Add(r);
                return r;
            }
        var fallback = new RECT { Left = work.Left + 200 + _occupied.Count * 24, Top = work.Top + 40 + _occupied.Count * 24 };
        fallback.Right = fallback.Left + w;
        fallback.Bottom = fallback.Top + h;
        _occupied.Add(fallback);
        return fallback;
    }

    static bool Overlaps(RECT a, RECT b, int gap) =>
        a.Left - gap < b.Right && b.Left < a.Right + gap && a.Top - gap < b.Bottom && b.Top < a.Bottom + gap;

    // ------------------------------------------------------------------ undo

    public static async Task<(int Back, int Failed)> UndoAsync(FenceManager manager)
    {
        var log = SortLog.Load();
        if (log == null) return (0, 0);
        int back = 0, failed = 0;

        // re-sorted havens first: their folders and the havens themselves come back as they were
        // (synchronously, before the folder watcher sees the recreated folders)
        foreach (var folder in log.DeletedFolders)
            try { Directory.CreateDirectory(folder); } catch (Exception ex) { Fences.Log.Error(ex); }
        foreach (var original in log.DissolvedHavens)
        {
            foreach (var t in original.Tabs)
                try { Directory.CreateDirectory(t.Folder); } catch (Exception ex) { Fences.Log.Error(ex); }
            manager.PutBackHaven(original);
        }
        var restoredFolders = log.DissolvedHavens.SelectMany(c => c.Tabs.Select(t => t.Folder)).ToList();

        var normal = log.Moves.Where(m => !m.Elevated).Reverse().ToList();
        foreach (var m in normal)
        {
            if (!File.Exists(m.To) && !Directory.Exists(m.To)) { failed++; continue; }
            var target = File.Exists(m.From) || Directory.Exists(m.From) ? UniquePath(m.From) : m.From;
            if (TryMove(m.To, target)) back++; else failed++;
        }
        var admin = log.Moves.Where(m => m.Elevated && (File.Exists(m.To) || Directory.Exists(m.To)))
            .Select(m => new MoveRecord { From = m.To, To = m.From, Elevated = true }).ToList();
        if (admin.Count > 0)
        {
            var ok = await ElevatedMover.RunAsync(admin);
            int good = ok?.Count(x => x) ?? 0;
            back += good;
            failed += admin.Count - good;
        }

        // havens and folders this run created go away again, but only if they are empty now
        foreach (var id in log.Havens) manager.DiscardHavenIfEmpty(id, log.CreatedFolders, restoredFolders);
        foreach (var folder in log.CreatedFolders.Where(f => !restoredFolders.Any(r => FileOps.PathsEqual(r, f))))
            try { if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); }
            catch (Exception ex) { Fences.Log.Error(ex); }

        SortLog.Delete();
        return (back, failed);
    }
}

/// <summary>
/// Moves items on the shared desktop (C:\Users\Public\Desktop), which needs admin rights:
/// starts DeskHaven once elevated with a list of moves. The elevated side only accepts moves
/// between the shared desktop and the DeskHaven folder.
/// </summary>
internal static class ElevatedMover
{
    public const string Arg = "--move-batch";

    /// <summary>Returns one flag per move, or null when the user declined the UAC prompt.</summary>
    public static async Task<List<bool>?> RunAsync(List<MoveRecord> moves)
    {
        var file = Path.Combine(Path.GetTempPath(), $"deskhaven-moves-{Guid.NewGuid():N}.json");
        try
        {
            File.WriteAllText(file, JsonSerializer.Serialize(moves));
            var psi = new ProcessStartInfo(Environment.ProcessPath!, $"{Arg} \"{file}\"") { UseShellExecute = true, Verb = "runas" };
            using var p = Process.Start(psi);
            if (p == null) return null;
            await p.WaitForExitAsync();
            var result = file + ".result";
            if (!File.Exists(result)) return moves.Select(_ => false).ToList();
            var ok = JsonSerializer.Deserialize<List<bool>>(File.ReadAllText(result)) ?? new();
            File.Delete(result);
            while (ok.Count < moves.Count) ok.Add(false);
            return ok;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223) { return null; } // UAC declined
        catch (Exception ex) { Log.Error(ex); return moves.Select(_ => false).ToList(); }
        finally { try { File.Delete(file); } catch { } }
    }

    /// <summary>Runs in the elevated process.</summary>
    public static void Execute(string file)
    {
        var results = new List<bool>();
        try
        {
            var moves = JsonSerializer.Deserialize<List<MoveRecord>>(File.ReadAllText(file)) ?? new();
            string pub = DesktopScanner.PublicDesktop, root = FenceManager.Root;
            foreach (var m in moves)
            {
                bool allowed =
                    (FileOps.IsSameOrInside(m.From, pub) && FileOps.IsSameOrInside(m.To, root)) ||
                    (FileOps.IsSameOrInside(m.From, root) && FileOps.IsSameOrInside(m.To, pub));
                results.Add(allowed && CopyThenDelete(m.From, m.To));
            }
        }
        catch (Exception ex) { Log.Error(ex); }
        File.WriteAllText(file + ".result", JsonSerializer.Serialize(results));
    }

    /// <summary>Copy + delete instead of a move, so the copy gets the target folder's permissions.</summary>
    static bool CopyThenDelete(string from, string to)
    {
        try
        {
            if (Directory.Exists(from)) { Directory.Move(from, to); return true; }
            File.Copy(from, to, overwrite: false);
            File.Delete(from);
            return true;
        }
        catch (Exception ex) { Log.Error(ex); return false; }
    }
}
