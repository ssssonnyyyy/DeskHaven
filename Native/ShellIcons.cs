using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Native;

/// <summary>Loads the same icons / thumbnails Explorer shows, with correct alpha.</summary>
internal static class ShellIcons
{
    const int SIIGBF_RESIZETOFIT = 0x0;

    public static ImageSource? Get(string path, int sizePx)
    {
        IntPtr hbmp = IntPtr.Zero;
        object? factoryObj = null;
        try
        {
            var iid = typeof(IShellItemImageFactory).GUID;
            if (Shell32.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out factoryObj) != 0) return null;
            var factory = (IShellItemImageFactory)factoryObj;
            if (factory.GetImage(new SIZE { cx = sizePx, cy = sizePx }, SIIGBF_RESIZETOFIT, out hbmp) != 0) return null;
            return FromHBitmap(hbmp);
        }
        catch
        {
            return null;
        }
        finally
        {
            if (hbmp != IntPtr.Zero) DeleteObject(hbmp);
            if (factoryObj != null) System.Runtime.InteropServices.Marshal.ReleaseComObject(factoryObj);
        }
    }

    static BitmapSource? FromHBitmap(IntPtr hbmp)
    {
        if (GetObject(hbmp, System.Runtime.InteropServices.Marshal.SizeOf<BITMAP>(), out BITMAP bm) == 0) return null;
        int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
        if (w <= 0 || h <= 0) return null;

        var bmi = new BITMAPINFOHEADER
        {
            biSize = System.Runtime.InteropServices.Marshal.SizeOf<BITMAPINFOHEADER>(),
            biWidth = w,
            biHeight = -h, // top-down
            biPlanes = 1,
            biBitCount = 32,
        };
        var pixels = new byte[w * h * 4];
        IntPtr hdc = GetDC(IntPtr.Zero);
        try
        {
            if (GetDIBits(hdc, hbmp, 0, (uint)h, pixels, ref bmi, 0) == 0) return null;
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, hdc);
        }

        // Some handlers return bitmaps without an alpha channel: treat them as opaque.
        bool hasAlpha = false;
        for (int i = 3; i < pixels.Length; i += 4)
            if (pixels[i] != 0) { hasAlpha = true; break; }
        if (!hasAlpha)
            for (int i = 3; i < pixels.Length; i += 4) pixels[i] = 255;

        var src = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, pixels, w * 4);
        src.Freeze();
        return src;
    }
}
