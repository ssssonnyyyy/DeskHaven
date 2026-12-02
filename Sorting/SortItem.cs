using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows.Media;

namespace DeskHaven.Sorting;

public enum SortSection { Games, Programs, Files }

/// <summary>One thing on the Windows desktop, with the group the wizard suggests for it.</summary>
public sealed class SortItem : INotifyPropertyChanged
{
    public string Path { get; init; } = "";
    public string Name { get; init; } = "";
    public bool IsDirectory { get; init; }
    /// <summary>Lies on the shared desktop of all users (moving it needs admin rights).</summary>
    public bool IsPublic { get; init; }
    /// <summary>Title of the haven it comes from when re-sorting, else null (= desktop).</summary>
    public string? FromHaven { get; init; }
    public string? Target { get; set; }
    public string? Arguments { get; set; }
    public string? Url { get; set; }
    public int? SteamAppId { get; set; }

    public SortSection Section { get; set; }
    /// <summary>A game whose genre still has to be looked up online.</summary>
    internal bool NeedsGenre { get; set; }
    /// <summary>An unknown program that might turn out to be a game.</summary>
    internal bool MaybeGame { get; set; }

    string _group = "";
    public string Group
    {
        get => _group;
        set { if (_group == value) return; _group = value; On(nameof(Group)); }
    }

    bool _include = true;
    public bool Include
    {
        get => _include;
        set { if (_include == value) return; _include = value; On(nameof(Include)); }
    }

    string _source = "";
    /// <summary>How it was recognized ("Steam", "online erkannt", ...), shown small next to the name.</summary>
    public string Source
    {
        get => _source;
        set { if (_source == value) return; _source = value; On(nameof(Source)); }
    }

    ImageSource? _icon;
    public ImageSource? Icon
    {
        get => _icon;
        set { _icon = value; On(nameof(Icon)); }
    }

    public string Extension => IsDirectory ? "" : System.IO.Path.GetExtension(Path).ToLowerInvariant();

    public event PropertyChangedEventHandler? PropertyChanged;
    void On(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>Reads the user's and the shared desktop.</summary>
internal static class DesktopScanner
{
    static readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase) { "desktop.ini", "thumbs.db" };

    public static string UserDesktop => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
    public static string PublicDesktop => Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory);

    public static List<SortItem> Scan(bool includePublic, IEnumerable<(string Folder, string Title)>? havens = null)
    {
        var list = new List<SortItem>();
        Add(list, UserDesktop, false, null);
        if (includePublic) Add(list, PublicDesktop, true, null);
        foreach (var (folder, title) in havens ?? Enumerable.Empty<(string, string)>()) Add(list, folder, false, title);
        return list;
    }

    static void Add(List<SortItem> list, string dir, bool isPublic, string? fromHaven)
    {
        if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
        foreach (var path in Directory.EnumerateFileSystemEntries(dir))
        {
            try
            {
                var name = System.IO.Path.GetFileName(path);
                if (Skip.Contains(name)) continue;
                var attr = File.GetAttributes(path);
                if ((attr & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                bool isDir = (attr & FileAttributes.Directory) != 0;
                var ext = isDir ? "" : System.IO.Path.GetExtension(path).ToLowerInvariant();
                var item = new SortItem
                {
                    Path = path, IsDirectory = isDir, IsPublic = isPublic, FromHaven = fromHaven,
                    Name = ext is ".lnk" or ".url" ? System.IO.Path.GetFileNameWithoutExtension(path) : name,
                };
                if (ext == ".lnk") ResolveShortcut(item);
                else if (ext == ".url") item.Url = ReadUrl(path);
                list.Add(item);
            }
            catch (Exception ex) { Fences.Log.Error(ex); }
        }
    }

    static Type? _shellType;

    static void ResolveShortcut(SortItem item)
    {
        try
        {
            _shellType ??= Type.GetTypeFromProgID("WScript.Shell");
            if (_shellType == null) return;
            dynamic shell = Activator.CreateInstance(_shellType)!;
            dynamic sc = shell.CreateShortcut(item.Path);
            item.Target = (string?)sc.TargetPath;
            item.Arguments = (string?)sc.Arguments;
        }
        catch (Exception ex) { Fences.Log.Error(ex); }
    }

    static string? ReadUrl(string path)
    {
        try
        {
            foreach (var line in File.ReadLines(path))
                if (line.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) return line[4..].Trim();
        }
        catch { }
        return null;
    }
}
