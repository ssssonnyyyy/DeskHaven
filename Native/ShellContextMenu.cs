using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Input;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Native;

/// <summary>Custom menu entry. Id 0 = separator; with Sub it becomes a submenu.</summary>
internal sealed record MenuEntry(int Id, string Text, bool Checked = false, IReadOnlyList<MenuEntry>? Sub = null, bool Enabled = true)
{
    public static readonly MenuEntry Separator = new(0, "-");
}

/// <summary>Shows the real Explorer context menu for files, or for a folder background, plus custom entries.</summary>
internal static class ShellContextMenu
{
    public readonly record struct Result(int? CustomId, string? Verb);

    const uint FirstShellCmd = 1, LastShellCmd = 0x7FFF;
    const uint CMF_NORMAL = 0x0, CMF_CANRENAME = 0x10, CMF_EXTENDEDVERBS = 0x100;
    const uint GCS_VERBW = 0x4;
    const uint CMIC_MASK_UNICODE = 0x4000, CMIC_MASK_PTINVOKE = 0x20000000,
               CMIC_MASK_SHIFT_DOWN = 0x10000000, CMIC_MASK_CONTROL_DOWN = 0x40000000;

    static IContextMenu2? s_cm2;
    static IContextMenu3? s_cm3;

    /// <summary>Forward owner-draw / submenu messages while a shell menu is open ("Send to", "Open with" ...).</summary>
    public static bool HandleMenuMessage(int msg, IntPtr wParam, IntPtr lParam, out IntPtr result)
    {
        result = IntPtr.Zero;
        if (s_cm2 == null && s_cm3 == null) return false;
        if (msg != WM_INITMENUPOPUP && msg != WM_DRAWITEM && msg != WM_MEASUREITEM && msg != WM_MENUCHAR) return false;
        try
        {
            if (s_cm3 != null)
                return s_cm3.HandleMenuMsg2(msg, wParam, lParam, out result) == 0;
            if (s_cm2 != null && msg != WM_MENUCHAR)
            {
                s_cm2.HandleMenuMsg(msg, wParam, lParam);
                result = msg == WM_INITMENUPOPUP ? IntPtr.Zero : new IntPtr(1);
                return true;
            }
        }
        catch { }
        return false;
    }

    /// <param name="intercept">Called with the chosen verb before it runs; return true to handle it yourself.</param>
    public static Result ShowForItems(IntPtr owner, IReadOnlyList<string> paths, POINT pt, bool extended,
        Func<string?, bool>? intercept = null, IReadOnlyList<MenuEntry>? custom = null)
    {
        var pidls = new List<IntPtr>();
        IntPtr parentPtr = IntPtr.Zero, cmPtr = IntPtr.Zero;
        object? parentObj = null, cmObj = null;
        try
        {
            foreach (var p in paths)
                if (Shell32.SHParseDisplayName(p, IntPtr.Zero, out var pidl, 0, out _) == 0) pidls.Add(pidl);
            if (pidls.Count == 0) return default;

            var iidSF = typeof(IShellFolder).GUID;
            if (Shell32.SHBindToParent(pidls[0], ref iidSF, out parentPtr, out _) != 0) return default;
            parentObj = Marshal.GetObjectForIUnknown(parentPtr);
            var parent = (IShellFolder)parentObj;

            var children = new IntPtr[pidls.Count];
            for (int i = 0; i < pidls.Count; i++) children[i] = Shell32.ILFindLastID(pidls[i]);

            var iidCM = typeof(IContextMenu).GUID;
            if (parent.GetUIObjectOf(owner, (uint)children.Length, children, ref iidCM, IntPtr.Zero, out cmPtr) != 0) return default;
            cmObj = Marshal.GetObjectForIUnknown(cmPtr);

            uint flags = CMF_NORMAL | CMF_CANRENAME | (extended ? CMF_EXTENDEDVERBS : 0);
            return Track(owner, cmObj, pt, flags, custom, null, intercept);
        }
        finally
        {
            if (cmObj != null) Marshal.ReleaseComObject(cmObj);
            if (cmPtr != IntPtr.Zero) Marshal.Release(cmPtr);
            if (parentObj != null) Marshal.ReleaseComObject(parentObj);
            if (parentPtr != IntPtr.Zero) Marshal.Release(parentPtr);
            foreach (var p in pidls) Shell32.ILFree(p);
        }
    }

    /// <param name="custom">Entries shown above the shell entries. Id 0 = separator.</param>
    public static Result ShowForFolderBackground(IntPtr owner, string? folder, POINT pt,
        IReadOnlyList<MenuEntry> custom, bool extended)
    {
        IntPtr pidl = IntPtr.Zero, deskPtr = IntPtr.Zero, folderPtr = IntPtr.Zero, cmPtr = IntPtr.Zero;
        object? deskObj = null, folderObj = null, cmObj = null;
        try
        {
            if (folder != null &&
                Shell32.SHParseDisplayName(folder, IntPtr.Zero, out pidl, 0, out _) == 0 &&
                Shell32.SHGetDesktopFolder(out deskPtr) == 0)
            {
                deskObj = Marshal.GetObjectForIUnknown(deskPtr);
                var iidSF = typeof(IShellFolder).GUID;
                if (((IShellFolder)deskObj).BindToObject(pidl, IntPtr.Zero, ref iidSF, out folderPtr) == 0)
                {
                    folderObj = Marshal.GetObjectForIUnknown(folderPtr);
                    var iidCM = typeof(IContextMenu).GUID;
                    if (((IShellFolder)folderObj).CreateViewObject(owner, ref iidCM, out cmPtr) == 0)
                        cmObj = Marshal.GetObjectForIUnknown(cmPtr);
                }
            }
            return Track(owner, cmObj, pt, CMF_NORMAL | (extended ? CMF_EXTENDEDVERBS : 0), custom, folder, null);
        }
        finally
        {
            if (cmObj != null) Marshal.ReleaseComObject(cmObj);
            if (cmPtr != IntPtr.Zero) Marshal.Release(cmPtr);
            if (folderObj != null) Marshal.ReleaseComObject(folderObj);
            if (folderPtr != IntPtr.Zero) Marshal.Release(folderPtr);
            if (deskObj != null) Marshal.ReleaseComObject(deskObj);
            if (deskPtr != IntPtr.Zero) Marshal.Release(deskPtr);
            if (pidl != IntPtr.Zero) Shell32.ILFree(pidl);
        }
    }

    static Result Track(IntPtr owner, object? cmObj, POINT pt, uint flags,
        IReadOnlyList<MenuEntry>? custom, string? workingDir, Func<string?, bool>? intercept)
    {
        var cm = cmObj as IContextMenu;
        IntPtr hMenu = CreatePopupMenu();
        try
        {
            if (custom != null)
            {
                AppendEntries(hMenu, custom);
                if (cm != null && custom.Count > 0) AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
            }

            if (cm != null)
            {
                cm.QueryContextMenu(hMenu, (uint)GetMenuItemCount(hMenu), FirstShellCmd, LastShellCmd, flags);
                s_cm2 = cmObj as IContextMenu2;
                s_cm3 = cmObj as IContextMenu3;
            }

            SetForegroundWindow(owner);
            uint cmd = TrackPopupMenuEx(hMenu, TPM_RETURNCMD | TPM_RIGHTBUTTON, pt.X, pt.Y, owner, IntPtr.Zero);
            PostMessage(owner, WM_NULL, IntPtr.Zero, IntPtr.Zero);
            s_cm2 = null;
            s_cm3 = null;

            if (cmd == 0) return default;
            if (cmd > LastShellCmd) return new Result((int)cmd, null);
            if (cm == null) return default;

            uint offset = cmd - FirstShellCmd;
            string? verb = GetVerb(cm, offset);
            if (intercept != null && intercept(verb))
                return new Result(null, verb); // handled by the caller (inline rename, protected delete ...)

            var mods = Keyboard.Modifiers;
            var info = new CMINVOKECOMMANDINFOEX
            {
                cbSize = Marshal.SizeOf<CMINVOKECOMMANDINFOEX>(),
                fMask = CMIC_MASK_UNICODE | CMIC_MASK_PTINVOKE
                        | (mods.HasFlag(ModifierKeys.Shift) ? CMIC_MASK_SHIFT_DOWN : 0)
                        | (mods.HasFlag(ModifierKeys.Control) ? CMIC_MASK_CONTROL_DOWN : 0),
                hwnd = owner,
                lpVerb = (IntPtr)offset,
                lpVerbW = (IntPtr)offset,
                lpDirectoryW = workingDir,
                nShow = 1, // SW_SHOWNORMAL
                ptInvoke = pt,
            };
            cm.InvokeCommand(ref info);
            return new Result(null, verb);
        }
        finally
        {
            s_cm2 = null;
            s_cm3 = null;
            DestroyMenu(hMenu);
        }
    }

    static void AppendEntries(IntPtr hMenu, IReadOnlyList<MenuEntry> entries)
    {
        foreach (var e in entries)
        {
            if (e.Sub != null)
            {
                IntPtr sub = CreatePopupMenu(); // destroyed together with its parent
                AppendEntries(sub, e.Sub);
                AppendMenu(hMenu, MF_POPUP, (UIntPtr)(ulong)sub.ToInt64(), e.Text);
            }
            else if (e.Id == 0) AppendMenu(hMenu, MF_SEPARATOR, UIntPtr.Zero, null);
            else AppendMenu(hMenu, MF_STRING | (e.Checked ? MF_CHECKED : 0) | (e.Enabled ? 0 : MF_GRAYED),
                            (UIntPtr)(uint)e.Id, e.Text);
        }
    }

    static string? GetVerb(IContextMenu cm, uint offset)
    {
        IntPtr buf = Marshal.AllocHGlobal(1024);
        try
        {
            Marshal.WriteInt16(buf, 0);
            return cm.GetCommandString((UIntPtr)offset, GCS_VERBW, IntPtr.Zero, buf, 512) == 0
                ? Marshal.PtrToStringUni(buf)
                : null;
        }
        catch { return null; }
        finally { Marshal.FreeHGlobal(buf); }
    }
}
