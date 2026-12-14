using System;
using System.Windows;
using System.Windows.Controls;

namespace ClaudeLauncher.UI;

/// <summary>
/// Lays children out in equal-width columns that always fill the full width: as many columns as fit
/// (each at least MinItemWidth wide), the cells then grow to use the leftover space. Items in one row
/// get the same height. Used for the profile cards so the page stays symmetric at any window size.
/// </summary>
public class FlowGrid : Panel
{
    public double MinItemWidth { get; set; } = 300;
    public double Gap { get; set; } = 14;

    int Columns(double width)
    {
        if (double.IsInfinity(width) || double.IsNaN(width)) return 1;
        int n = (int)Math.Floor((width + Gap) / (MinItemWidth + Gap));
        return Math.Max(1, n);
    }

    double CellWidth(double width, int cols)
    {
        return Math.Max(0, (width - Gap * (cols - 1)) / cols);
    }

    protected override Size MeasureOverride(Size available)
    {
        double w = double.IsInfinity(available.Width) ? MinItemWidth : available.Width;
        int cols = Columns(available.Width);
        double cell = CellWidth(w, cols);
        double total = 0, rowH = 0;
        int col = 0, rows = 0;
        foreach (UIElement c in InternalChildren)
        {
            c.Measure(new Size(cell, double.PositiveInfinity));
            rowH = Math.Max(rowH, c.DesiredSize.Height);
            if (++col == cols) { total += rowH; rows++; col = 0; rowH = 0; }
        }
        if (col > 0) { total += rowH; rows++; }
        if (rows > 1) total += Gap * (rows - 1);
        return new Size(w, total);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        int cols = Columns(finalSize.Width);
        double cell = CellWidth(finalSize.Width, cols);
        var kids = new UIElement[InternalChildren.Count];
        for (int i = 0; i < kids.Length; i++) kids[i] = InternalChildren[i];

        double y = 0;
        for (int start = 0; start < kids.Length; start += cols)
        {
            double rowH = 0;
            int end = Math.Min(kids.Length, start + cols);
            for (int i = start; i < end; i++) rowH = Math.Max(rowH, kids[i].DesiredSize.Height);
            for (int i = start; i < end; i++)
                kids[i].Arrange(new Rect((i - start) * (cell + Gap), y, cell, rowH));
            y += rowH + Gap;
        }
        return finalSize;
    }
}
