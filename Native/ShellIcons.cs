using System;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Native;

/// <summary>Loads the same icons / thumbnails Explorer shows, with correct alpha.</summary>
internal static class ShellIcons
{
    const int SIIGBF_RESIZETOFIT = 0x0;

    /// <summary>
    /// The shell's own scaling to small sizes leaves jagged edges, so the large picture is requested
    /// and scaled down with high quality. Only the small result is kept in memory.
    /// </summary>
    public static ImageSource? Get(string path, int sizePx)
    {
        var large = Load(path, Math.Max(256, sizePx));
        if (large is BitmapSource padded && IsPadded(padded)) large = Load(path, 48); // any larger request gets the frame again
        if (large is not BitmapSource b || Math.Max(b.PixelWidth, b.PixelHeight) <= sizePx) return large;
        double scale = (double)sizePx / Math.Max(b.PixelWidth, b.PixelHeight);
        int w = Math.Max(1, (int)Math.Round(b.PixelWidth * scale)), h = Math.Max(1, (int)Math.Round(b.PixelHeight * scale));
        // the scaling mode only takes effect on a drawing group; set on the visual it is ignored when rendering
        var group = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.Fant);
        group.Children.Add(new ImageDrawing(b, new System.Windows.Rect(0, 0, w, h)));
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen()) dc.DrawDrawing(group);
        var result = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        result.Render(visual);
        result.Freeze();
        return result;
    }

    /// <summary>
    /// Programs without a large icon come back as a small one in the middle of an empty (sometimes framed)
    /// canvas: then nothing but the outermost pixels lies outside the central half.
    /// </summary>
    static bool IsPadded(BitmapSource b)
    {
        int w = b.PixelWidth, h = b.PixelHeight;
        if (w < 128 || h < 128 || b.Format.BitsPerPixel != 32) return false;
        var px = new byte[w * h * 4];
        b.CopyPixels(px, w * 4, 0);
        int edge = w / 16; // the frame and its shadow
        for (int y = edge; y < h - edge; y++)
            for (int x = edge; x < w - edge; x++)
                if (px[(y * w + x) * 4 + 3] > 16 && (x < w / 4 || x >= w * 3 / 4 || y < h / 4 || y >= h * 3 / 4))
                    return false;
        return true;
    }

    static ImageSource? Load(string path, int sizePx)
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
