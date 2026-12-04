using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

namespace DeskHaven.Fences;

/// <summary>A wrap panel that places every row left, centred or right.</summary>
public sealed class AlignWrapPanel : Panel
{
    public static readonly DependencyProperty AlignProperty = DependencyProperty.Register(
        nameof(Align), typeof(HorizontalAlignment), typeof(AlignWrapPanel),
        new FrameworkPropertyMetadata(HorizontalAlignment.Left, FrameworkPropertyMetadataOptions.AffectsArrange));

    public HorizontalAlignment Align
    {
        get => (HorizontalAlignment)GetValue(AlignProperty);
        set => SetValue(AlignProperty, value);
    }

    List<(int Start, int End, double Width, double Height)> Rows(double max)
    {
        var rows = new List<(int, int, double, double)>();
        int start = 0;
        double w = 0, h = 0;
        for (int i = 0; i < InternalChildren.Count; i++)
        {
            var size = InternalChildren[i].DesiredSize;
            if (i > start && w + size.Width > max + 0.5)
            {
                rows.Add((start, i, w, h));
                start = i;
                w = h = 0;
            }
            w += size.Width;
            h = Math.Max(h, size.Height);
        }
        if (InternalChildren.Count > 0) rows.Add((start, InternalChildren.Count, w, h));
        return rows;
    }

    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double width = 0, height = 0;
        foreach (var row in Rows(available.Width))
        {
            width = Math.Max(width, row.Width);
            height += row.Height;
        }
        return new Size(width, height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        double y = 0;
        foreach (var row in Rows(final.Width))
        {
            double free = Math.Max(0, final.Width - row.Width);
            double x = Align == HorizontalAlignment.Center ? free / 2 : Align == HorizontalAlignment.Right ? free : 0;
            for (int i = row.Start; i < row.End; i++)
            {
                var child = InternalChildren[i];
                child.Arrange(new Rect(x, y, child.DesiredSize.Width, row.Height));
                x += child.DesiredSize.Width;
            }
            y += row.Height;
        }
        return final;
    }
}
