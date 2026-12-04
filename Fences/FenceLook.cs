using System;
using System.Windows;
using System.Windows.Media;

namespace DeskHaven.Fences;

/// <summary>All brushes and shapes of one fence, computed from design, color and opacity.</summary>
public sealed class FenceLook
{
    public const string Kantig = "Kantig", Abgerundet = "Abgerundet", Kristall = "Kristall", Bonbon = "Bonbon", Studio = "Studio";

    public static readonly (string Id, string Name)[] Styles =
    {
        (Kantig, "Kantig"),
        (Abgerundet, "Abgerundet"),
        (Kristall, "Kristall (Glas)"),
        (Bonbon, "Bonbon (verspielt)"),
        (Studio, "Studio (dunkel, bunt)"),
    };

    public static readonly (string Name, string Hex)[] Palette =
    {
        ("Graphit", "#161616"), ("Schiefer", "#2B3440"), ("Nachtblau", "#14213D"), ("Tanne", "#1B3A2F"),
        ("Aubergine", "#3A1F3D"), ("Bordeaux", "#4A1520"), ("Kupfer", "#7A4A2A"), ("Lagune", "#1E5F74"),
        ("Sand", "#E8DCC8"), ("Weiß", "#F4F4F4"),
    };

    public static readonly (string Name, int Size)[] IconSizes = { ("Klein", 32), ("Mittel", 40), ("Groß", 56) };

    public static string StyleName(string id)
    {
        foreach (var (sid, name) in Styles) if (sid == id) return name;
        return id;
    }

    public CornerRadius Outer, TitleCorners, TitleCornersCollapsed, ItemCorner;
    public Thickness BorderThickness, TitleMargin, TitleBorderThickness;
    public Brush Background = Brushes.Transparent, Border = Brushes.Transparent,
                 TitleBackground = Brushes.Transparent, TitleBorder = Brushes.Transparent,
                 TitleForeground = Brushes.White, Text = Brushes.White,
                 Hover = Brushes.Transparent, Selected = Brushes.Transparent, ActiveTab = Brushes.Transparent;
    public Color TitleForegroundColor = Colors.White;
    public double TitleRowHeight = 28, TitleFontSize = 12;
    public FontWeight TitleWeight = FontWeights.SemiBold;
    public HorizontalAlignment TitleAlign = HorizontalAlignment.Center;
    public bool Uppercase, TextShadow, TitleShadow, Sheen;
    public Brush SheenBrush = Brushes.Transparent;

    // Scroll bar: a thin thumb that widens under the mouse, no arrows.
    public Brush ScrollThumb = Brushes.Gray, ScrollThumbHover = Brushes.White, ScrollTrack = Brushes.Transparent;
    public double ScrollThin = 4, ScrollWide = 8;
    // Keep radii of thin bars small: WPF draws a too large radius as a pointed oval, not as a pill.
    public CornerRadius ScrollCorner = new(3), BarCorner = new(2), TextButtonCorner = new(6);

    // Widget controls (media buttons, progress bar, cover).
    public Brush ButtonBackground = Brushes.Transparent, PlayBackground = Brushes.White,
                 PlayForeground = Brushes.Black, ControlBorder = Brushes.Transparent, ProgressFill = Brushes.White;
    public CornerRadius ControlCorner = new(99), CoverCorner = new(6);
    public Thickness ControlBorderThickness;
    public double ProgressHeight = 4;

    /// <summary>Studio design: every channel or value has its own color, a ring as knob and a card behind it.</summary>
    public static readonly Color[] Accents =
    {
        Color.FromRgb(0x4C, 0xC2, 0x52), Color.FromRgb(0x3F, 0xC4, 0xD6), Color.FromRgb(0x4B, 0x7B, 0xF0), Color.FromRgb(0xA2, 0x4B, 0xE0),
        Color.FromRgb(0xE6, 0x4B, 0xD0), Color.FromRgb(0xF0, 0x45, 0x45), Color.FromRgb(0xF2, 0x84, 0x3B), Color.FromRgb(0xE8, 0xBC, 0x3A),
    };

    /// <summary>Marks a fader or value for the right-click menu.</summary>
    internal sealed record ColorKey(string Key, string Name);

    /// <summary>The own color if one was chosen, otherwise Studio's color by position, otherwise the design's.</summary>
    public static void ColorRow(FrameworkElement row, FenceConfig config, string key, bool studio, int position, bool upright)
    {
        Color? own = config.ChannelColors.TryGetValue(key, out var hex) ? ParseColor(hex, Accents[0]) : null;
        if (studio) Paint(row, own ?? Accents[position % Accents.Length], upright);
        else if (own is { } c) row.Resources["ProgressFill"] = B(c);
    }

    /// <summary>Colors one row: bar fading in towards the knob, and the knob's centre.</summary>
    static void Paint(FrameworkElement row, Color c, bool upright)
    {
        var fill = new LinearGradientBrush(Color.FromArgb(0x70, c.R, c.G, c.B), c, upright ? -90 : 0);
        fill.Freeze();
        row.Resources["ProgressFill"] = fill;
        row.Resources["KnobRing"] = Brushes.White;
        row.Resources["KnobCore"] = B(c);
    }

    /// <summary>Height of a rolled-up fence in DIPs.</summary>
    public double CollapsedHeight => TitleRowHeight + BorderThickness.Top + BorderThickness.Bottom;

    /// <summary>Mirrors the title shapes for a title row at the bottom of the fence.</summary>
    public void FlipTitle()
    {
        static CornerRadius F(CornerRadius c) => new(c.BottomLeft, c.BottomRight, c.TopRight, c.TopLeft);
        static Thickness T(Thickness t) => new(t.Left, t.Bottom, t.Right, t.Top);
        TitleCorners = F(TitleCorners);
        TitleCornersCollapsed = F(TitleCornersCollapsed);
        TitleMargin = T(TitleMargin);
        TitleBorderThickness = T(TitleBorderThickness);
    }

    public static Color ParseColor(string? hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex)) return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch { }
        return fallback;
    }

    public static string ToHex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static FenceLook Build(string style, Color c, int opacityPercent)
    {
        double o = Math.Clamp(opacityPercent, 0, 100) / 100.0;
        double bgA = o * 255;
        var white = Colors.White;
        var black = Colors.Black;
        bool light = Lum(c) > 0.6 && o >= 0.45; // light background visible enough -> dark text
        var textCol = light ? Color.FromRgb(0x20, 0x20, 0x20) : Color.FromRgb(0xF2, 0xF2, 0xF2);
        var lineCol = light ? black : white;

        var L = new FenceLook
        {
            Text = B(textCol),
            TitleForegroundColor = textCol,
            TitleForeground = B(A(textCol, 0xE6)),
            Hover = B(light ? A(black, 0x16) : A(white, 0x22)),
            Selected = B(light ? Color.FromArgb(0x40, 0x1A, 0x5F, 0xD0) : Color.FromArgb(0x55, 0x5A, 0xA0, 0xFF)),
            TextShadow = !light,
            TitleShadow = !light,
        };

        // Default scroll bar: the text color, faint at rest, stronger under the mouse.
        L.ScrollThumb = B(A(textCol, 0x60));
        L.ScrollThumbHover = B(A(textCol, 0xA8));
        L.ScrollTrack = B(A(textCol, 0x14));

        // Default controls: filled play button in the text color.
        L.PlayBackground = B(A(textCol, 0xE8));
        L.PlayForeground = B(light ? white : Color.FromRgb(0x18, 0x18, 0x18));
        L.ProgressFill = B(A(textCol, 0xE0));

        switch (style)
        {
            case Kantig:
                L.ScrollThin = 3;
                L.ScrollWide = 6;
                L.ScrollCorner = L.BarCorner = L.TextButtonCorner = new CornerRadius(0);
                // square, outlined, flat
                L.ControlCorner = L.CoverCorner = new CornerRadius(0);
                L.ControlBorder = B(A(lineCol, 0x60));
                L.ControlBorderThickness = new Thickness(1);
                L.ProgressHeight = 3;
                L.ScrollTrack = B(A(lineCol, 0x10));
                L.Outer = L.TitleCorners = L.TitleCornersCollapsed = L.ItemCorner = new CornerRadius(0);
                L.BorderThickness = new Thickness(1);
                L.Background = B(Bg(c, bgA));
                L.Border = B(A(lineCol, 0x40 * o));
                L.TitleRowHeight = 26;
                L.TitleBackground = B(Bg(lineCol, 0x0C * o));
                L.TitleBorder = B(A(lineCol, 0x30 * o));
                L.TitleBorderThickness = new Thickness(0, 0, 0, 1);
                L.TitleAlign = HorizontalAlignment.Left;
                L.Uppercase = true;
                L.TitleFontSize = 11;
                break;

            case Kristall:
            {
                var top = Mix(c, white, 0.09);
                var mid = Mix(c, white, 0.03);
                var tint = Mix(c, white, 0.45); // highlights are a lighter shade of the chosen color
                L.Outer = new CornerRadius(16);
                L.TitleCorners = new CornerRadius(15, 15, 0, 0);
                L.TitleCornersCollapsed = new CornerRadius(15);
                L.ItemCorner = new CornerRadius(10);
                L.BorderThickness = new Thickness(1);
                L.Background = V((Bg(top, bgA * 0.80), 0), (Bg(mid, bgA * 0.60), 0.18), (Bg(c, bgA * 0.45), 1));
                L.Border = V((A(tint, 0xC0), 0), (A(tint, 0x40), 0.5), (A(tint, 0x78), 1)); // light rim
                L.SheenBrush = V((A(tint, 0x40), 0), (A(tint, 0x00), 0.45));
                L.TitleBackground = B(Bg(white, 0));
                L.TitleRowHeight = 30;
                L.TitleFontSize = 13;
                L.TitleWeight = FontWeights.Medium;
                L.Text = B(Color.FromRgb(0xFA, 0xFA, 0xFA));
                L.TitleForegroundColor = white;
                L.TitleForeground = B(white);
                L.Hover = B(A(white, 0x26));
                L.Selected = B(A(white, 0x45));
                L.TextShadow = L.TitleShadow = true;
                L.Sheen = true;
                // frosted glass rod with a light rim feel
                L.ScrollThumb = V((A(white, 0x90), 0), (A(white, 0x55), 1));
                L.ScrollThumbHover = V((A(white, 0xE0), 0), (A(white, 0x99), 1));
                L.ScrollTrack = B(A(white, 0x1C));
                L.ScrollThin = 4;
                L.ScrollWide = 8;
                // glass buttons with a light rim
                L.CoverCorner = new CornerRadius(12);
                L.TextButtonCorner = new CornerRadius(9);
                L.ButtonBackground = V((A(white, 0x40), 0), (A(white, 0x14), 1));
                L.PlayBackground = V((A(Mix(c, black, 0.35), 0x90), 0), (A(Mix(c, black, 0.55), 0xB0), 1));
                L.PlayForeground = B(white);
                L.ControlBorder = B(A(white, 0x70));
                L.ControlBorderThickness = new Thickness(1);
                L.ProgressFill = V((A(white, 0xFF), 0), (A(white, 0xA0), 1));
                L.ProgressHeight = 5;
                break;
            }

            case Bonbon:
            {
                // Tonal colors from a seed; grey seeds get a friendly blue so the style stays recognisable.
                var seed = Sat(c) < 0.18 ? Color.FromRgb(0x7C, 0x9C, 0xFF) : c;
                bool lightSeed = Lum(c) > 0.6;
                var surface = lightSeed ? Mix(seed, white, 0.80) : Mix(seed, Color.FromRgb(0x1C, 0x1B, 0x1F), 0.80);
                bool lightSurface = Lum(surface) > 0.6 && o >= 0.45;
                var pill = lightSurface ? Mix(seed, white, 0.35) : Mix(seed, white, 0.55);
                var onPill = Color.FromRgb(0x1D, 0x1B, 0x20);
                var onSurface = lightSurface ? Color.FromRgb(0x1D, 0x1B, 0x20) : Color.FromRgb(0xF4, 0xEF, 0xF4);
                L.Outer = new CornerRadius(24);
                L.TitleCorners = L.TitleCornersCollapsed = new CornerRadius(16);
                L.ItemCorner = new CornerRadius(16);
                L.BorderThickness = new Thickness(0);
                L.Background = B(Bg(surface, bgA));
                L.TitleRowHeight = 44;
                L.TitleMargin = new Thickness(8, 7, 8, 5);
                L.TitleBackground = B(pill);
                L.TitleForegroundColor = onPill;
                L.TitleForeground = B(onPill);
                L.TitleFontSize = 13;
                L.Text = B(onSurface);
                L.Hover = B(A(Mix(seed, white, 0.5), 0x2A));
                L.Selected = B(A(Mix(seed, white, 0.5), 0x60));
                L.TextShadow = !lightSurface && o < 0.45;
                L.TitleShadow = false;
                // chunky pill in the title color
                L.ScrollThumb = B(A(pill, 0xC0));
                L.ScrollThumbHover = B(pill);
                L.ScrollTrack = B(A(Mix(seed, white, 0.5), 0x26));
                L.ScrollThin = 6;
                L.ScrollWide = 10;
                // chunky tonal buttons in the title color
                L.CoverCorner = new CornerRadius(18);
                L.ScrollCorner = L.BarCorner = new CornerRadius(3);
                L.TextButtonCorner = new CornerRadius(12);
                L.ButtonBackground = B(A(Mix(seed, white, 0.5), 0x40));
                L.PlayBackground = B(pill);
                L.PlayForeground = B(onPill);
                L.ProgressFill = B(pill);
                L.ProgressHeight = 8;
                break;
            }

            case Studio:
            {
                // near black panel with a title that floats on its own; the chosen color only tints it
                var panel = Mix(c, Color.FromRgb(0x0D, 0x0D, 0x0F), 0.88);
                var card = Mix(c, Color.FromRgb(0x20, 0x20, 0x24), 0.88);
                L.Outer = new CornerRadius(18);
                L.TitleCorners = L.TitleCornersCollapsed = new CornerRadius(12);
                L.ItemCorner = L.CoverCorner = new CornerRadius(12);
                L.BorderThickness = new Thickness(1);
                L.Background = B(Bg(panel, bgA));
                L.Border = B(A(white, 0x1A));
                L.TitleRowHeight = 42;
                L.TitleMargin = new Thickness(7, 7, 7, 4);
                L.TitleBackground = B(Bg(card, bgA));
                L.TitleAlign = HorizontalAlignment.Left;
                L.TitleFontSize = 13;
                L.Text = B(Color.FromRgb(0xF4, 0xF4, 0xF6));
                L.TitleForegroundColor = white;
                L.TitleForeground = B(white);
                L.Hover = B(A(white, 0x1E));
                L.Selected = B(A(white, 0x38));
                L.TextShadow = L.TitleShadow = false;
                var green = new LinearGradientBrush(Color.FromArgb(0x70, 0x4C, 0xC2, 0x52), Accents[0], 0);
                green.Freeze();
                L.ProgressFill = green;
                L.ProgressHeight = 4;
                L.ScrollThumb = B(A(Accents[0], 0xA0));
                L.ScrollThumbHover = B(Accents[0]);
                L.ScrollTrack = B(A(white, 0x14));
                L.TextButtonCorner = new CornerRadius(10);
                L.ButtonBackground = B(A(white, 0x14));
                L.PlayBackground = B(white);
                L.PlayForeground = B(Color.FromRgb(0x12, 0x12, 0x14));
                break;
            }

            default: // Abgerundet
                L.Outer = new CornerRadius(8);
                L.TitleCorners = new CornerRadius(7, 7, 0, 0);
                L.TitleCornersCollapsed = new CornerRadius(7);
                L.ItemCorner = new CornerRadius(5);
                L.BorderThickness = new Thickness(1);
                L.Background = B(Bg(c, bgA));
                L.Border = B(A(lineCol, 0x40 * o));
                L.TitleBackground = B(Bg(lineCol, 0x18 * o));
                break;
        }

        L.ActiveTab = B(A(L.TitleForegroundColor, 0x30));
        return L;
    }

    // ---- helpers

    static Color A(Color c, double alpha) => Color.FromArgb((byte)Math.Clamp(Math.Round(alpha), 0, 255), c.R, c.G, c.B);

    /// <summary>Background alpha never 0: fully transparent pixels of a layered window let clicks through.</summary>
    static Color Bg(Color c, double alpha) => A(c, Math.Max(1, alpha));

    static Color Mix(Color a, Color b, double t) => Color.FromRgb(
        (byte)(a.R + (b.R - a.R) * t), (byte)(a.G + (b.G - a.G) * t), (byte)(a.B + (b.B - a.B) * t));

    static double Lum(Color c) => (0.2126 * c.R + 0.7152 * c.G + 0.0722 * c.B) / 255.0;

    static double Sat(Color c)
    {
        int max = Math.Max(c.R, Math.Max(c.G, c.B)), min = Math.Min(c.R, Math.Min(c.G, c.B));
        return max == 0 ? 0 : (max - min) / (double)max;
    }

    static SolidColorBrush B(Color c)
    {
        var b = new SolidColorBrush(c);
        b.Freeze();
        return b;
    }

    static LinearGradientBrush V(params (Color Color, double Offset)[] stops)
    {
        var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        foreach (var (color, offset) in stops) b.GradientStops.Add(new GradientStop(color, offset));
        b.Freeze();
        return b;
    }
}
