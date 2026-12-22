using Shturmap.Core.Desk;
using SkiaSharp;

namespace Shturmap.Game.Screenshots;

// The desk's outline of a picture (owner, 2026-11-04, decision page: D1 C + D; docs/DESIGN.md §4, *The stash desk*, *While
// a screenshot is read*): once the layout pass knows the regions, every item's frame in them as the lines give it, before a
// single label is read, so the desk can stand the screenshot's own shapes as empty outlines while its labels are read.
public sealed partial class DeskReader
{
    /// <summary>
    /// The page of the layout's regions, keyed as the reading keys them (<see cref="LookAsync"/>), each item's frame a cell of
    /// no item: a loadout slot or a container's slot whose box shows a label's ink, each rectangle the grid's lines give
    /// (<see cref="StashGrids.Items"/>, as the cells' reading starts from it; an odd shape, whose frame the lines don't give,
    /// is left out). Pixels alone, no recognition: a few milliseconds. What a window or a toast covers is left out.
    /// </summary>
    internal static DeskPage Outline(SKBitmap bitmap, DeskLayoutFound layout, int pitch, StashLines lines, StashGray highPassed, DateTimeOffset at)
    {
        var regions = new List<DeskRegion>();
        bool Labelled(SKRectI box) => !Under(box, layout.Over) && LabelInk(bitmap, box, pitch);

        if (layout.Slots.Count > 0)
        {
            var cells = layout.Slots.Where(s => Labelled(s.Box))
                .Select(s => new DeskCell(DeskSlots.Order(s.Key), 0, 1, 1, []) { Slot = s.Key })
                .OrderBy(c => c.I).ToList();
            regions.Add(new DeskRegion("loadout", DeskRegionKind.Loadout, 0, 0, cells));
        }

        foreach (var place in layout.Regions)
        {
            var key = place.Kind == DeskRegionKind.ContainerWindow
                ? DeskRegion.WindowKey(place.Title ?? "", regions.Count(r => r.Kind == DeskRegionKind.ContainerWindow && r.Title == place.Title))
                : DeskRegion.KeyOf(place.Kind);
            var cells = new List<DeskCell>();
            if (place.SlotBox is { } box && Labelled(box))
                cells.Add(new DeskCell(0, 0, 1, 1, []) { Slot = DeskRegion.KeyOf(place.Kind) });
            var over = place.Area is { } own ? layout.Over.Where(o => o != own && !place.Over.Contains(o)).ToList() : layout.Over.ToList();
            // As GridAsync places them: the compartments apart, each in the region's units.
            var found = place.Parts;
            var compartments = found.Where((c, n) => !found.Take(n).Any(o => DeskLayout.Overlapping(o, c))).ToList();
            var xs = Units(compartments.Select(c => (c.Left, c.Right)), pitch);
            var ys = Units(compartments.Select(c => (c.Top, c.Bottom)), pitch);
            var parts = new List<DeskRect>();
            foreach (var c in compartments)
            {
                int cols = Math.Max(1, (int)Math.Round(c.Width / (double)pitch)), rows = Math.Max(1, (int)Math.Round(c.Height / (double)pitch));
                var grid = new StashGrid(c.Left, c.Top, cols, rows, StashGridPlace.Window);
                int i0 = xs[c.Left], j0 = ys[c.Top];
                parts.Add(new DeskRect(i0, j0, cols, rows));
                cells.AddRange(Frames(bitmap, grid, over, lines, highPassed, pitch, i0, j0));
            }
            var region = new DeskRegion(key, place.Kind, parts.Count > 0 ? parts.Max(p => p.I + p.W) : 0, parts.Count > 0 ? parts.Max(p => p.J + p.H) : 0, cells)
            {
                Parts = parts,
            };
            if (place.Kind == DeskRegionKind.ContainerWindow)
                region = region with { Title = place.Title, Under = place.Under };
            regions.Add(region);
        }

        if (layout.Stash is { } stash)
            regions.Add(new DeskRegion("stash", DeskRegionKind.Stash, stash.Cols, stash.Rows, Frames(bitmap, stash, layout.Over, lines, highPassed, pitch, 0, 0)));

        return new DeskPage(at, regions);
    }

    // A grid's item frames as cells of no item, placed at the region's units; the cells under a window or a toast hidden.
    private static List<DeskCell> Frames(SKBitmap bitmap, StashGrid grid, IReadOnlyList<SKRectI> over, StashLines lines, StashGray highPassed, int pitch,
        int i0, int j0)
    {
        var hidden = new bool[grid.Area];
        for (var k = 0; k < grid.Area; k++)
        {
            int cx = grid.X0 + k % grid.Cols * pitch + pitch / 2, cy = grid.Y0 + k / grid.Cols * pitch + pitch / 2;
            hidden[k] = over.Any(o => o.Contains(cx, cy));
        }
        var empty = StashGrids.Empty(grid, highPassed, pitch);
        for (var k = 0; k < grid.Area; k++)
        {
            if (empty[k] && !hidden[k] && LabelInk(bitmap, SKRectI.Create(grid.X0 + k % grid.Cols * pitch, grid.Y0 + k / grid.Cols * pitch, pitch, pitch), pitch))
                empty[k] = false;
        }
        var lit = StashGrids.Lit(grid, bitmap.GetPixelSpan(), bitmap.Width, bitmap.Height, pitch);
        for (var k = 0; k < grid.Area; k++)
        {
            if (lit[k] && !hidden[k])
                empty[k] = false;
        }
        return StashGrids.Items(grid, lines, hidden, empty, pitch, lit)
            .Where(r => !r.Odd && !Touches(grid, r, hidden))
            .Select(r => new DeskCell(i0 + r.I0, j0 + r.J0, r.W, r.H, []))
            .OrderBy(c => c.J).ThenBy(c => c.I).ToList();
    }
}
