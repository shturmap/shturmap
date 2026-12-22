namespace Shturmap.Core.Desk;

/// <summary>
/// A desk reading under way (owner, 2026-11-04, decision page: D1 C + D, with the owner's note "Also maybe the sweep
/// animation in the outlines?"; docs/DESIGN.md §4, *The stash desk*, *While a screenshot is read*): the screenshot's
/// regions not read yet, whose heads say "· READING" and whose outlines sweep, and whether a page stood before it (D: its
/// head line keeps its totals and says READING at its right end; C: "READING YOUR SCREENSHOT" until the totals count up at
/// the end). The page itself is <see cref="DeskView.Sheet"/>: the page in hand with the regions read so far merged in and
/// the screenshot's item frames standing as cells of no item where nothing is read yet (<see cref="Compose"/>).
/// </summary>
/// <param name="Reading">The keys of the regions this screenshot shows that aren't read yet.</param>
/// <param name="HadPage">A page with a region read stood before this reading.</param>
public sealed record DeskUnderway(IReadOnlySet<string> Reading, bool HadPage)
{
    /// <summary>
    /// The page while a screenshot is read: the page in hand (<paramref name="before"/>, null for none) with the regions read
    /// so far merged in as the reading's end will merge them (<see cref="DeskLedger.Merge"/>), the regions not reached yet as
    /// they stood (one more reading unseen only once the reading is taken); and for each region of the outline not read yet,
    /// its item frames (cells of no item) where the page has nothing at their place, or the outline whole where the region
    /// isn't on the page or its grid has another shape (another container). The page's time stays the one before the reading,
    /// so no region steps back before the reading is taken; the screenshot's windows are of its time from the outline on, and
    /// stand in front, a folded one unfolded (owner, 2026-12-22). The regions not read yet, and those read so far that changed
    /// (their cells come in, as a reading's do).
    /// </summary>
    public static (DeskPage Page, IReadOnlySet<string> Reading, IReadOnlySet<string> Changed) Compose(DeskPage? before, DeskPage outline,
        IReadOnlyList<DeskRegion> read)
    {
        // The outline's windows are keyed as the screenshot has them, the page's as the ledger keeps them (DeskLedger.Placed).
        var outlined = read.Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
        var placed = DeskLedger.Placed(before, new DeskPage(outline.ReadAt, read)).Regions;
        var readKeys = placed.Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
        // The screenshot's windows, each with how many lie over it: they stand in front from the outline on.
        var under = placed.Where(r => r.Kind == DeskRegionKind.ContainerWindow).ToDictionary(r => r.Key, r => r.Under, StringComparer.Ordinal);
        var changed = new HashSet<string>(StringComparer.Ordinal);
        var regions = new List<DeskRegion>();
        if (read.Count > 0)
        {
            var (merged, all) = DeskLedger.Merge(before, new DeskPage(outline.ReadAt, read));
            foreach (var region in merged.Regions)
                regions.Add(!readKeys.Contains(region.Key) && before?.Region(region.Key) is { } stood ? stood : region);
            // A window the merge took off (three readings unseen) is taken off when the reading is, not before.
            foreach (var region in before?.Regions ?? [])
            {
                if (regions.All(r => r.Key != region.Key))
                    regions.Add(region);
            }
            changed.UnionWith(all.Where(readKeys.Contains));
        }
        else
            regions.AddRange(before?.Regions ?? []);

        var reading = new HashSet<string>(StringComparer.Ordinal);
        foreach (var outlinedRegion in outline.Regions)
        {
            if (outlined.Contains(outlinedRegion.Key))
                continue;
            var frames = outlinedRegion;
            // A window read already has the page's window of this key: this one is another of its name, the page's next or new.
            if (frames.Kind == DeskRegionKind.ContainerWindow && (readKeys.Contains(frames.Key) || reading.Contains(frames.Key)))
            {
                var name = DeskLedger.NameOf(frames);
                var taken = readKeys.Union(reading).ToHashSet(StringComparer.Ordinal);
                frames = frames with
                {
                    Key = before?.Regions.FirstOrDefault(r => r.Kind == DeskRegionKind.ContainerWindow && DeskLedger.NameOf(r) == name && !taken.Contains(r.Key))?.Key
                          ?? DeskLedger.FreeKey(name, taken),
                };
            }
            reading.Add(frames.Key);
            if (frames.Kind == DeskRegionKind.ContainerWindow)
                under[frames.Key] = frames.Under;
            var at = regions.FindIndex(r => r.Key == frames.Key);
            if (at < 0)
            {
                regions.Add(frames);
                continue;
            }
            var had = regions[at];
            if (had.Kind != DeskRegionKind.Loadout && (had.Cols != frames.Cols || had.Rows != frames.Rows || !had.Parts.SequenceEqual(frames.Parts)))
            {
                // Another grid in its place: the screenshot's frames alone, the window still where it was attached.
                regions[at] = frames with { AttachedTo = had.AttachedTo, Title = frames.Title ?? had.Title };
                continue;
            }
            var fresh = frames.Cells.Where(c => c.IsSlot
                ? had.Cells.All(h => h.Slot != c.Slot)
                : had.Cells.All(h => h.IsSlot || !h.Rect.Overlaps(c.Rect))).ToList();
            if (fresh.Count > 0)
                regions[at] = had with { Cells = had.Cells.Concat(fresh).ToList() };
        }
        var windows = regions.Select(r => reading.Contains(r.Key) && r.Kind == DeskRegionKind.ContainerWindow ? r with { ReadAt = outline.ReadAt, Missed = 0 } : r).ToList();
        return (new DeskPage(before?.ReadAt ?? outline.ReadAt, DeskLedger.Stacked(windows, under)), reading, changed);
    }
}
