namespace Shturmap.App.Rules;

/// <summary>How a quest's pictures stand in the middle: columns, rows, the first picture's span and each cell's size.</summary>
/// <param name="FirstSpan">How many rows the first picture spans in the first column (1 where no cell would stay empty).</param>
/// <param name="Scrolls">The frames would be under <see cref="PictureGrid.Floor"/> DIP wide: the rows take that width and
/// the view scrolls down.</param>
public sealed record PictureGridLayout(int Columns, int Rows, int FirstSpan, double CellWidth, double CellHeight, bool Scrolls);

/// <summary>
/// All of a quest's pictures at once (docs/QUESTVIEW.md §16, *All pictures*; build ruling, from the mock-up's three): for
/// each count of columns <c>c</c> from 1 to <c>n</c>, <c>r = ceil(n / c)</c> rows and <c>s = c × r − n</c> empty cells;
/// where <c>0 &lt; s &lt; r</c> the first picture spans <c>s + 1</c> rows of the first column, so no cell stays empty; a
/// <c>c</c> with <c>s ≥ r</c> is skipped. Each cell holds a 16 : 9 frame contained in it over its caption block; the
/// <c>c</c> that makes the smallest frame largest wins, fewer rows on a tie. Cells are <see cref="Gap"/> DIP apart. Where
/// the smallest frame would be under <see cref="Floor"/> DIP wide, the frames take at least that width, as many columns as fit
/// (never sideways, principle 13), and the view scrolls down.
/// </summary>
public static class PictureGrid
{
    /// <summary>The space between cells.</summary>
    public const double Gap = 14;

    /// <summary>The least frame width before the view scrolls.</summary>
    public const double Floor = 200;

    /// <param name="n">The pictures, at least 1.</param>
    /// <param name="width">The room's width.</param>
    /// <param name="height">The room's height under the head.</param>
    /// <param name="caption">A caption block's height under each frame.</param>
    public static PictureGridLayout Of(int n, double width, double height, double caption) => Of(n, width, height, _ => caption);

    /// <param name="n">The pictures, at least 1.</param>
    /// <param name="width">The room's width.</param>
    /// <param name="height">The room's height under the head.</param>
    /// <param name="caption">A caption block's height under a frame of the given width: its words wrap where it is narrow.</param>
    public static PictureGridLayout Of(int n, double width, double height, Func<double, double> caption)
    {
        n = Math.Max(1, n);
        PictureGridLayout? best = null;
        var bestFrame = -1.0;
        for (var c = 1; c <= n; c++)
        {
            var (r, span) = Shape(n, c);
            if (span < 0)
                continue;
            var cellWidth = (width - (c - 1) * Gap) / c;
            var cellHeight = (height - (r - 1) * Gap) / r;
            var frame = FrameWidth(cellWidth, cellHeight, caption);
            // The smallest frame largest; a tie goes to fewer rows.
            if (frame > bestFrame + 0.001 || (Math.Abs(frame - bestFrame) <= 0.001 && best is not null && r < best.Rows))
            {
                bestFrame = frame;
                best = new PictureGridLayout(c, r, span, cellWidth, cellHeight, false);
            }
        }
        if (best is not null && bestFrame >= Floor)
            return best;
        // Too small: frames Floor wide, as many columns as fit, a column at least; rows as tall as such a frame and its caption.
        var columns = Math.Clamp((int)Math.Floor((width + Gap) / (Floor + Gap)), 1, n);
        while (columns > 1 && Shape(n, columns).Span < 0)
            columns--;
        var (rows, first) = Shape(n, columns);
        var cell = (width - (columns - 1) * Gap) / columns;
        return new PictureGridLayout(columns, rows, first, cell, Math.Round(cell * 9 / 16) + caption(cell), true);
    }

    // Rows and the first picture's span for c columns; a span of -1 where c leaves as many empty cells as rows or more.
    private static (int Rows, int Span) Shape(int n, int c)
    {
        var r = (n + c - 1) / c;
        var s = c * r - n;
        return s >= r ? (r, -1) : (r, s + 1);
    }

    /// <summary>The 16 : 9 frame's width contained in a cell over its caption block.</summary>
    public static double FrameWidth(double cellWidth, double cellHeight, double caption) =>
        Math.Max(0, Math.Min(cellWidth, (cellHeight - caption) * 16 / 9));

    /// <summary>The 16 : 9 frame's width contained in a cell over its caption block, the caption's height measured at the
    /// frame's own width (a narrower frame, a taller caption: a few rounds settle it).</summary>
    public static double FrameWidth(double cellWidth, double cellHeight, Func<double, double> caption)
    {
        var frame = cellWidth;
        for (var round = 0; round < 4; round++)
            frame = FrameWidth(cellWidth, cellHeight, caption(frame));
        return frame;
    }
}
