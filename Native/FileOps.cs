using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace DeskHaven.Native;

/// <summary>File operations through the shell: progress dialog, conflict prompts and Ctrl+Z undo like in Explorer.</summary>
internal static class FileOps
{
    const uint FO_MOVE = 1, FO_COPY = 2, FO_DELETE = 3, FO_RENAME = 4;
    const ushort FOF_RENAMEONCOLLISION = 0x0008, FOF_NOCONFIRMATION = 0x0010, FOF_ALLOWUNDO = 0x0040,
                 FOF_NOCONFIRMMKDIR = 0x0200, FOF_WANTNUKEWARNING = 0x4000;

    public static bool Move(IntPtr owner, IReadOnlyCollection<string> src, string targetDir) =>
        Run(owner, FO_MOVE, src, targetDir, FOF_ALLOWUNDO | FOF_NOCONFIRMMKDIR);

    public static bool Copy(IntPtr owner, IReadOnlyCollection<string> src, string targetDir)
    {
        ushort flags = FOF_ALLOWUNDO | FOF_NOCONFIRMMKDIR;
        if (src.Any(p => PathsEqual(Path.GetDirectoryName(p), targetDir)))
            flags |= FOF_RENAMEONCOLLISION; // copy into the same folder -> "Name - Kopie"
        return Run(owner, FO_COPY, src, targetDir, flags);
    }

    /// <param name="alreadyConfirmed">We asked ourselves: skip the shell prompt, but still warn if something
    /// cannot go to the recycle bin and would be deleted for good.</param>
    public static bool Delete(IntPtr owner, IReadOnlyCollection<string> paths, bool permanent, bool alreadyConfirmed = false)
    {
        ushort flags = permanent ? (ushort)0 : FOF_ALLOWUNDO;
        if (alreadyConfirmed) flags |= FOF_NOCONFIRMATION | FOF_WANTNUKEWARNING;
        return Run(owner, FO_DELETE, paths, null, flags);
    }

    public static bool Rename(IntPtr owner, string from, string to) =>
        Run(owner, FO_RENAME, new[] { from }, to, FOF_ALLOWUNDO);

    static bool Run(IntPtr owner, uint func, IReadOnlyCollection<string> src, string? to, ushort flags)
    {
        if (src.Count == 0) return false;
        var op = new Shell32.SHFILEOPSTRUCT
        {
            hwnd = owner,
            wFunc = func,
            pFrom = string.Join("\0", src) + "\0", // marshaller adds the second terminator
            pTo = to == null ? null : to + "\0",
            fFlags = flags,
        };
        return Shell32.SHFileOperation(ref op) == 0 && !op.fAnyOperationsAborted;
    }

    public static bool PathsEqual(string? a, string? b) =>
        !string.IsNullOrEmpty(a) && !string.IsNullOrEmpty(b) &&
        string.Equals(Path.TrimEndingDirectorySeparator(Path.GetFullPath(a)),
                      Path.TrimEndingDirectorySeparator(Path.GetFullPath(b)),
                      StringComparison.OrdinalIgnoreCase);

    /// <summary>True if <paramref name="candidate"/> is <paramref name="folder"/> or lies inside it.</summary>
    public static bool IsSameOrInside(string candidate, string folder)
    {
        if (string.IsNullOrEmpty(candidate) || string.IsNullOrEmpty(folder)) return false;
        var c = Path.TrimEndingDirectorySeparator(Path.GetFullPath(candidate));
        var f = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return c.Equals(f, StringComparison.OrdinalIgnoreCase)
               || c.StartsWith(f + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
