using System;
using DeskHaven.Native;
using static DeskHaven.Native.NativeMethods;

namespace DeskHaven.Fences;

/// <summary>
/// The arrangement grid. Cells are counted in DIPs from the top-left corner of the work area of the
/// screen a haven is on, so the grid looks the same on every screen and scaling. A haven covers whole
/// cells; half the gap stays free on each side, so neighbours keep exactly one gap between them.
/// </summary>
internal readonly struct GridSnap
{
    public const int MinSize = 16, MaxSize = 200, MaxGap = 40, DefaultSize = 40, DefaultGap = 8;

    readonly int _ox, _oy;
    readonly double _cell, _gap;

    /// <summary>One cell in pixels.</summary>
    public double Cell => _cell;

    GridSnap(int ox, int oy, double cell, double gap)
    {
        _ox = ox; _oy = oy; _cell = cell; _gap = gap;
    }

    public static int Size(GlobalSettings s) => Math.Clamp(s.GridSize, MinSize, MaxSize);
    public static int Gap(GlobalSettings s) => Math.Clamp(s.GridGap, 0, Math.Min(MaxGap, Size(s) / 2));

    /// <summary>The grid of the screen under the middle of the rectangle (physical pixels).</summary>
    public static GridSnap At(RECT r, GlobalSettings s)
    {
        var center = new POINT { X = (r.Left + r.Right) / 2, Y = (r.Top + r.Bottom) / 2 };
        double scale = DesktopLayer.ScaleAt(center, out var wa);
        return new GridSnap(wa.Left, wa.Top, Size(s) * scale, Gap(s) * scale);
    }

    // Cell boundaries are numbered; a haven's left/top edge sits half a gap after one, its right/bottom edge half a gap before one.
    static int Index(double v, int origin, double cell) => (int)Math.Round((v - origin) / cell);
    int Px(int k, int origin, double offset) => origin + (int)Math.Round(k * _cell + offset);

    /// <summary>The nearest boundary between cells: where a divider inside a combo haven belongs.</summary>
    public int LineX(int x) => Px(Index(x, _ox, _cell), _ox, 0);
    public int LineY(int y) => Px(Index(y, _oy, _cell), _oy, 0);

    public int Left(int x) => Px(Index(x - _gap / 2, _ox, _cell), _ox, _gap / 2);
    public int Top(int y) => Px(Index(y - _gap / 2, _oy, _cell), _oy, _gap / 2);
    public int Right(int x) => Px(Index(x + _gap / 2, _ox, _cell), _ox, -_gap / 2);
    public int Bottom(int y) => Px(Index(y + _gap / 2, _oy, _cell), _oy, -_gap / 2);

    /// <summary>Whole cells needed for a minimum size in pixels.</summary>
    int Cells(int min) => Math.Max(1, (int)Math.Ceiling((min + _gap) / _cell - 0.001));

    /// <summary>Moves the left edge to the nearest boundary while the right edge stays, keeping the minimum size.</summary>
    public int LeftKeeping(int x, int right, int min)
    {
        int k = Math.Min(Index(x - _gap / 2, _ox, _cell), Index(right + _gap / 2, _ox, _cell) - Cells(min));
        return Math.Min(Px(k, _ox, _gap / 2), right - min);
    }

    public int RightKeeping(int x, int left, int min)
    {
        int k = Math.Max(Index(x + _gap / 2, _ox, _cell), Index(left - _gap / 2, _ox, _cell) + Cells(min));
        return Math.Max(Px(k, _ox, -_gap / 2), left + min);
    }

    public int TopKeeping(int y, int bottom, int min)
    {
        int k = Math.Min(Index(y - _gap / 2, _oy, _cell), Index(bottom + _gap / 2, _oy, _cell) - Cells(min));
        return Math.Min(Px(k, _oy, _gap / 2), bottom - min);
    }

    public int BottomKeeping(int y, int top, int min)
    {
        int k = Math.Max(Index(y + _gap / 2, _oy, _cell), Index(top - _gap / 2, _oy, _cell) + Cells(min));
        return Math.Max(Px(k, _oy, -_gap / 2), top + min);
    }

    /// <summary>The whole rectangle on the grid: corners to the nearest boundaries, at least the minimum size.</summary>
    public RECT Rect(RECT r, int minW, int minH)
    {
        int left = Left(r.Left), top = Top(r.Top);
        return new RECT
        {
            Left = left, Top = top,
            Right = RightKeeping(r.Right, left, minW),
            Bottom = BottomKeeping(r.Bottom, top, minH),
        };
    }
}
