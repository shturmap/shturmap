using SkiaSharp;

namespace Shturmap.Game.Screenshots;

/// <summary>
/// The grids of the raid's see-through inventory, from where the game sets them (build ruling, 2026-12-22; docs/DESIGN.md
/// §2, "For the stash desk", *Over a bright world*). The raid's inventory lies over the world: beside a bright one (sky, a
/// wall in the sun) a grid's outer line has something lighter past it and is no light line between two darker fields
/// (<see cref="StashLines"/>), and between empty cells it hardly shows, so <see cref="DeskFrames"/> finds no frame round the
/// grid, or one round a single cell of it. The line stays lighter than the grid's own field, on its inner side: here a side
/// counts where it is lighter than the field on one side at least. That says less, so it is only asked where a heading says
/// a grid's top left corner stands.
/// </summary>
internal static class DeskPane
{
    // How much of a side must show a line against the field on one side, and against both (as DeskFrames).
    private const double Edged = 0.8;
    private const double Framed = 0.7;

    // A line is this much lighter than the field two pixels off (as StashLines).
    private const float Step = 7;

    // The largest grid looked for, in cells (as DeskFrames).
    private const int MostCols = 12;
    private const int MostRows = 14;

    // How much of a side is lighter than the field two pixels off on one side of it at least. A row's or a column's count is
    // made once, when first asked for (the search asks for the same few hundred over and over).
    private sealed class Edges(StashGray gray)
    {
        private readonly int[]?[] _rows = new int[gray.H][], _columns = new int[gray.W][];

        /// <summary>A horizontal side at row <paramref name="at"/>, or a vertical one at that column (the best of it and the
        /// two beside it).</summary>
        public double Side(bool horizontal, int at, int from, int to)
        {
            from = Math.Max(0, from);
            to = Math.Min(horizontal ? gray.W : gray.H, to);
            if (to <= from)
                return 0;
            var best = 0;
            for (var c = Math.Max(2, at - 1); c <= Math.Min((horizontal ? gray.H : gray.W) - 4, at + 1); c++)
            {
                var counts = (horizontal ? _rows : _columns)[c] ??= Counts(horizontal, c);
                best = Math.Max(best, counts[to] - counts[from]);
            }
            return best / (double)(to - from);
        }

        private int[] Counts(bool horizontal, int c)
        {
            var counts = new int[(horizontal ? gray.W : gray.H) + 1];
            for (var i = 0; i < counts.Length - 1; i++)
            {
                var (line, before, after) = horizontal
                    ? (Math.Max(gray[i, c], gray[i, c + 1]), gray[i, c - 2], gray[i, c + 3])
                    : (Math.Max(gray[c, i], gray[c + 1, i]), gray[c - 2, i], gray[c + 3, i]);
                counts[i + 1] = counts[i] + (line >= before + Step || line >= after + Step ? 1 : 0);
            }
            return counts;
        }
    }

    /// <summary>
    /// The grid whose top left corner stands within a few pixels of (<paramref name="x0"/>, <paramref name="y0"/>): the
    /// largest rectangle of whole cells with a line on all four sides, inside <paramref name="area"/>; null where there is
    /// none (one the foot cuts has no bottom).
    /// </summary>
    /// <param name="alone">Whether the grid stands alone, its lines ending at its corners (a backpack's in the middle column):
    /// its sides are then asked for against one side only, and a rectangle whose top or left line runs on past its corner is
    /// a part of the grid. The LOOT pane's frame runs on along its grid, so there the right and the bottom side must be light
    /// lines between two darker fields.</param>
    internal static SKRectI? Anchored(StashLines lines, StashGray gray, int x0, int y0, SKRectI area, int pitch, bool alone)
    {
        var edges = new Edges(gray);
        var k = pitch / 84.0;
        int reach = Math.Max(4, (int)Math.Round(6 * k)), slack = Math.Max(2, (int)Math.Round(3 * k)), past = pitch / 3;
        // The cell is 84.2 px at 1440p, not 84.
        int Side(int cells) => (int)Math.Round(cells * 84.2 * k);
        double Best(bool horizontal, int at, int from, int to)
        {
            double best = 0;
            for (var d = -slack; d <= slack; d++)
                best = Math.Max(best, horizontal ? lines.Horizontal(at + d, from, to) : lines.Vertical(at + d, from, to));
            return best;
        }
        // A side the grid ends with: its right or its bottom.
        bool Closes(bool horizontal, int at, int from, int to) => alone
            ? edges.Side(horizontal, at - 2, from, to) >= Edged || edges.Side(horizontal, at, from, to) >= Edged || edges.Side(horizontal, at + 2, from, to) >= Edged
            : Best(horizontal, at, from, to) >= Framed;
        bool Whole(int x, int y, int right, int bottom)
        {
            if (alone && (edges.Side(true, y, right + 4, right + past) >= 0.6 || edges.Side(false, x, bottom + 4, bottom + past) >= 0.6))
                return false;
            if (!Closes(false, right, y + 2, bottom - 2) || !Closes(true, bottom, x + 2, right - 2) ||
                edges.Side(true, y, x + 2, right - 2) < Edged || edges.Side(false, x, y + 2, bottom - 2) < Edged)
                return false;
            return !Split(edges, true, y, bottom, x, right, pitch) && !Split(edges, false, x, right, y, bottom, pitch) &&
                   (alone || !DeskLayout.Continues(lines, new SKRectI(x, y, right, bottom), pitch));
        }

        var found = new List<(int X, int Y, int Cols, int Rows)>();
        var most = 0;
        for (var y = y0 - reach; y <= y0 + reach; y++)
        {
            for (var x = x0 - reach; x <= x0 + reach; x++)
            {
                if (edges.Side(true, y, x + 2, x + pitch - 2) < Edged || edges.Side(false, x, y + 2, y + pitch - 2) < Edged)
                    continue;
                for (var rows = MostRows; rows >= 1; rows--)
                {
                    for (var cols = MostCols; cols >= 1 && cols * rows >= most; cols--)
                    {
                        int right = x + Side(cols), bottom = y + Side(rows);
                        if (right > area.Right + slack || bottom > area.Bottom + slack || !Whole(x, y, right, bottom))
                            continue;
                        if (cols * rows > most)
                            found.Clear();
                        most = cols * rows;
                        found.Add((x, y, cols, rows));
                    }
                }
            }
        }
        if (found.Count == 0)
            return null;
        // The corners that frame it, a few pixels about: placed where all its cells' lines stand.
        var (_, _, c, r) = found[0];
        int left = found.Select(f => f.X).Order().ElementAt(found.Count / 2), top = found.Select(f => f.Y).Order().ElementAt(found.Count / 2);
        return SKRectI.Create(OnLines(gray, false, left, c, Side, top, top + Side(r)), OnLines(gray, true, top, r, Side, left, left + Side(c)), Side(c) + 1, Side(r) + 1);
    }

    /// <summary>
    /// The special slots under their heading that hold an item: three side by side and one under the first, the same for
    /// everyone. An item's ground there is see-through too, and beside a bright world as light as the slot's frame, so no line
    /// shows; its label does, lighter than its ground whatever that is. An empty slot has none.
    /// </summary>
    internal static List<SKRectI> SpecialSlots(StashGray gray, DeskWord heading, int foot, int pitch)
    {
        var k = pitch / 84.0;
        // From the heading's word, at 1440p and at 1080p, as every framed slot of the real pictures stands.
        return new (double X, double Y)[] { (-6, 5), (92.4, 5), (191, 5), (-5, 104) }
            .Select(s => SKRectI.Create(heading.X + (int)Math.Round(s.X * k, MidpointRounding.AwayFromZero), heading.Bottom + (int)(s.Y * k),
                (int)Math.Round(87 * k), (int)Math.Round(87 * k)))
            .Where(box => box.Bottom <= foot && Lettered(gray, box, pitch)).ToList();
    }

    // Whether a cell's label band shows lettering against its own ground, however light that is: pixels much lighter than the
    // band's middle level (a label 114 of them and more on ten slots at 1440p, an empty slot's hatch and a bare ground none).
    private static bool Lettered(StashGray gray, SKRectI cell, int pitch)
    {
        var band = new List<float>();
        for (var y = Math.Max(0, cell.Top + 3); y < Math.Min(gray.H, cell.Top + (int)Math.Round(0.2 * pitch)); y++)
        {
            for (var x = Math.Max(0, cell.Left + (int)Math.Round(0.3 * pitch)); x < Math.Min(gray.W, cell.Left + pitch - 2); x++)
                band.Add(gray[x, y]);
        }
        if (band.Count == 0)
            return false;
        band.Sort();
        var ground = band[band.Count / 2];
        return band.Count(v => v >= ground + 40) >= 0.04 * band.Count;
    }

    // Whether two opposite sides both show nothing over the same few pixels, away from the corners: the gap between two
    // compartments side by side (as DeskFrames).
    private static bool Split(Edges edges, bool horizontal, int a, int b, int from, int to, int pitch)
    {
        var gap = Math.Max(3, (int)Math.Round(5 * pitch / 84.0));
        for (var p = from + 8; p + gap < to - 8; p++)
        {
            if (edges.Side(horizontal, a, p, p + gap) == 0 && edges.Side(horizontal, b, p, p + gap) == 0)
                return true;
        }
        return false;
    }

    // Where the grid's first line stands, within a few pixels of at: where all its lines together, two pixels wide and a cell
    // apart, stand out most against both their sides, each pixel weighing little (one line alone may be an item's edge or
    // the world's: a backpack's grid was placed two pixels left by its right side, and its items' lines missed).
    private static int OnLines(StashGray gray, bool horizontal, int at, int cells, Func<int, int> side, int from, int to)
    {
        int end = horizontal ? gray.H : gray.W, first = Math.Max(0, from + 4), last = Math.Min(horizontal ? gray.W : gray.H, to - 4);
        double Shown(int start)
        {
            double sum = 0;
            for (var n = 0; n <= cells; n++)
            {
                var c = start + side(n);
                if (c < 3 || c >= end - 3)
                    continue;
                for (var i = first; i < last; i++)
                {
                    sum += Math.Clamp(horizontal ? gray[i, c] - Math.Max(gray[i, c - 3], gray[i, c + 3])
                        : gray[c, i] - Math.Max(gray[c - 3, i], gray[c + 3, i]), -2f, 8f);
                }
            }
            return sum;
        }
        return Enumerable.Range(at - 4, 9).MaxBy(start => Shown(start) + Shown(start + 1));
    }
}
