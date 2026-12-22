using System.Text.Json;
using System.Text.Json.Serialization;
using Shturmap.Core.Logs;

namespace Shturmap.Core.Desk;

/// <summary>What a reading did to the page in hand: the page now, the regions it changed (the fold opens these and folds
/// the rest; docs/DESIGN.md §4, *The head line and the fold*), and whether it was the mode's first.</summary>
public sealed record DeskChange(DeskPage Page, IReadOnlySet<string> Changed, bool First)
{
    /// <summary>The regions the reading showed but read too little of to replace the page's (<see cref="DeskLedger.Blank"/>):
    /// kept as they were, unchanged; the session logs them.</summary>
    public IReadOnlySet<string> Refused { get; init; } = new HashSet<string>();

    /// <summary>The regions the reading showed in part (<see cref="DeskRegion.Partial"/>: the column's foot cut their grid,
    /// or none of it was in view) whose page's cells and compartments outside the part read were kept; the session logs
    /// them.</summary>
    public IReadOnlySet<string> Kept { get; init; } = new HashSet<string>();

    /// <summary>The windows that left the page: attached to nothing and not shown by three readings in a row (owner,
    /// 2026-10-25); the session logs them.</summary>
    public IReadOnlySet<string> Dropped { get; init; } = new HashSet<string>();

    /// <summary>The reading as it was taken, its windows under the keys the page has them by (<see cref="DeskLedger.Placed"/>):
    /// what <see cref="Changed"/>, <see cref="Refused"/> and <see cref="Kept"/> name, for the logs.</summary>
    public DeskPage? Reading { get; init; }
}

/// <summary>
/// The stash desk's page in hand, one per game mode, kept in <c>desk.json</c> in the data folder (docs/DESIGN.md §8, "The
/// desk file"): a newer reading replaces the regions it shows and keeps the others; the cells a window covered keep their
/// last reading. "Unchanged" compares a reading with this page only, never with a register of the stash (§1).
/// </summary>
public sealed class DeskLedger
{
    public const int Version = 1;

    private readonly Dictionary<GameMode, DeskPage> _pages = [];

    /// <summary>Whether something changed since the file was last written.</summary>
    public bool Dirty { get; private set; }

    /// <summary>The mode's page, or null before its first reading.</summary>
    public DeskPage? Page(GameMode mode) => _pages.GetValueOrDefault(mode);

    /// <summary>Takes a reading into the mode's page.</summary>
    public DeskChange Apply(GameMode mode, DeskPage reading)
    {
        var change = ChangeOf(Held(mode), reading);
        _pages[mode] = change.Page;
        Dirty = true;
        return change;
    }

    /// <summary>
    /// Takes a reading into an empty page in place of the mode's (owner, 2026-10-26: "Button + fresh after raid"; the first
    /// desk reading after a raid): nothing of the page before stays, the reading's regions as a first reading has them.
    /// Also what the reading would have made of the page in hand (<see cref="Apply"/>'s page), for the notice's UNDO.
    /// </summary>
    public (DeskChange Fresh, DeskChange Kept) ApplyFresh(GameMode mode, DeskPage reading)
    {
        var kept = ChangeOf(Held(mode), reading);
        var fresh = ChangeOf(null, reading);
        _pages[mode] = fresh.Page;
        Dirty = true;
        return (fresh, kept);
    }

    // The mode's page a reading is taken into: none before the first reading, nor where the page has no region (a file
    // written so by the desk's CLEAR, 2026-10-26 to 27), so the next is the mode's first again.
    private DeskPage? Held(GameMode mode) => Page(mode) is { Regions.Count: > 0 } page ? page : null;

    // What a reading makes of a page (none: the mode's first reading), as a change.
    private static DeskChange ChangeOf(DeskPage? old, DeskPage reading)
    {
        var merge = MergeAll(old, reading);
        return new DeskChange(merge.Page, merge.Changed, old is null)
        {
            Refused = merge.Refused, Kept = merge.Kept, Dropped = merge.Dropped, Reading = merge.Reading,
        };
    }

    /// <summary>
    /// Forgets the mode's page (owner, 2026-11-01: "add a button to reset the desk"; settings' CLEAR THE DESK): the mode
    /// has no page, as before its first reading, and the next reading is its first. The other mode's page stays. The page
    /// it had, for the notice's UNDO (<see cref="Restore"/>); null when there was none.
    /// </summary>
    public DeskPage? Forget(GameMode mode)
    {
        if (!_pages.Remove(mode, out var had))
            return null;
        Dirty = true;
        return had;
    }

    /// <summary>
    /// Takes one container window off the mode's page (owner, 2026-12-22: the × at its head): its contents leave the totals
    /// and the file with it (<see cref="Without"/>). Only a reading that shows it open brings it back. The page as it was,
    /// for the notice's UNDO (<see cref="Restore"/>); null where the page has no such window (every other region stays).
    /// </summary>
    public DeskPage? Remove(GameMode mode, string window)
    {
        if (Page(mode) is not { } had || had.Region(window) is not { Kind: DeskRegionKind.ContainerWindow })
            return null;
        // Its last region gone, the mode has no page, as before its first reading (Held).
        if (Without(had, window) is { Regions.Count: > 0 } left)
            _pages[mode] = left;
        else
            _pages.Remove(mode);
        Dirty = true;
        return had;
    }

    /// <summary>A page without one of its regions: the windows opened from it are attached anew without it, and count on
    /// where they did (<see cref="DeskRegion.LastIn"/>).</summary>
    public static DeskPage Without(DeskPage page, string region) =>
        Attach(page with { Regions = page.Regions.Where(r => r.Key != region).ToList() });

    /// <summary>Puts a page back as the mode's, exactly as it was (the UNDO of a new page after a raid's notice, of
    /// settings' CLEAR THE DESK, and of a window taken off): its regions, cells, picks and reading times.</summary>
    public void Restore(GameMode mode, DeskPage page)
    {
        _pages[mode] = page;
        Dirty = true;
    }

    /// <summary>A "?" cell's pick (step C: a candidate clicked on its card): kept with the cell until a reading changes it;
    /// null takes it back. A slot by its key, a grid's cell by its top left. False when no such cell, or the item isn't one
    /// of its candidates.</summary>
    public bool Pick(GameMode mode, string region, string? slot, int i, int j, string? itemId)
    {
        if (Page(mode) is not { } page || page.Region(region) is not { } r)
            return false;
        var cell = r.Cells.FirstOrDefault(c => slot is not null ? c.Slot == slot : !c.IsSlot && c.I == i && c.J == j);
        if (cell is null || (itemId is not null && !cell.Ids.Contains(itemId)))
            return false;
        var cells = r.Cells.Select(c => ReferenceEquals(c, cell) ? c with { Pick = itemId } : c).ToList();
        _pages[mode] = page with { Regions = page.Regions.Select(x => ReferenceEquals(x, r) ? r with { Cells = cells } : x).ToList() };
        Dirty = true;
        return true;
    }

    /// <summary>
    /// The page after a reading, and the regions that changed: each region the reading shows replaces the old one, the
    /// cells a window covered (and the covered slots) taken from the old one where they don't meet a cell read, unless
    /// its slot reads another container; the others stay. A region changed when it is new, or its cells, title or
    /// attachment differ from the old one's.
    /// </summary>
    public static (DeskPage Page, IReadOnlySet<string> Changed) Merge(DeskPage? old, DeskPage reading)
    {
        var merge = MergeAll(old, reading);
        return (merge.Page, merge.Changed);
    }

    /// <summary>How many readings in a row that didn't show a window attached to nothing take it off the page (owner,
    /// 2026-10-25).</summary>
    public const int MissedToDrop = 3;

    /// <summary>A window no reading should have made, never kept (owner, 2026-10-25): no cell read (no item, no "one of N")
    /// and no title that names a container of the catalogue (owner's second test, 2026-10-25: a pistol's rounds "0/17" in
    /// the stash, read "Ø/17", made a window of one cell of nothing; until then only a window of no cell and no
    /// title).</summary>
    public static bool Junk(DeskRegion region) =>
        region.Kind == DeskRegionKind.ContainerWindow && region.ReadCells == 0 &&
        (string.IsNullOrWhiteSpace(region.Title) || region.TitleIds.Count == 0);

    /// <summary>A middle region a reading made from its heading alone (code review, 2026-10-25): read in part, no grid and
    /// no cell in it, its frames out of view, under a window or under no heading. It says nothing of the region: a page
    /// that has no version of it doesn't take it, and draws the region as never read (a container's stood as its empty
    /// slot box, "empty" for "not read"; docs/DESIGN.md §4, *A region never read*); one that has keeps its own.</summary>
    public static bool HeadingAlone(DeskRegion region) => region.Partial && region.Cells.Count == 0 && region.Parts.Count == 0;

    // A window attached to nothing (no container of its name on the page) that enough readings in a row didn't show; never one
    // whose title names a container and in which items were read (owner, 2026-12-22): a real look at a real container, whose
    // contents go on counting. What the rule is for has neither: misread headings and a region's grid taken for a window.
    private static bool Gone(DeskRegion region) =>
        region.Kind == DeskRegionKind.ContainerWindow && region.AttachedTo is null && region.SameName == 0 && region.Missed >= MissedToDrop &&
        (region.TitleIds.Count == 0 || region.ReadCells == 0);

    /// <summary>
    /// Whether a container's region reads another container in its slot than the page's version holds (owner,
    /// 2026-10-26: the page's grid was the other one's): nothing of the page's version stays, read in part or whole,
    /// covered by a window or not, and the cells a window covers of the new grid stay unread until a reading shows them. A
    /// slot read as nothing (its label unread, or under a window) says nothing of the container.
    /// </summary>
    private static bool AnotherContainer(DeskRegion before, DeskRegion region)
    {
        if (!DeskRegion.IsContainer(region.Kind))
            return false;
        var slotRead = region.Cells.FirstOrDefault(c => c.IsSlot && c.Ids.Count > 0);
        var slotKept = before.Cells.FirstOrDefault(c => c.IsSlot && c.Ids.Count > 0);
        return slotRead is not null && slotKept is not null && !slotRead.Ids.Intersect(slotKept.Ids).Any();
    }

    /// <summary>
    /// A region read in part (<see cref="DeskRegion.Partial"/>) filled from the page's version (owner, 2026-10-25): the
    /// cells read stand; the page's cells outside the compartments read (below the column's foot, or all of them when none
    /// was in view) and under a window stay, as does its slot where none was read; a compartment the foot cut stands as
    /// tall as the page had it. Never when the slot reads another container than the page's (<see cref="AnotherContainer"/>).
    /// Null when the page's version adds nothing to the reading (the region whole after all).
    /// </summary>
    private static DeskRegion? Filled(DeskRegion before, DeskRegion region)
    {
        var view = region.Parts;
        // The page's slot stays where the reading has none, or one whose label it couldn't read.
        var pageSlot = before.Cells.FirstOrDefault(c => c.IsSlot);
        var readSlot = region.Cells.FirstOrDefault(c => c.IsSlot);
        var keepSlot = pageSlot is not null && (readSlot is null || (readSlot.Ids.Count == 0 && pageSlot.Ids.Count > 0));
        if (keepSlot && readSlot is not null)
            region = region with { Cells = region.Cells.Where(c => !c.IsSlot).ToList() };
        // A page's cell in part in the compartments read is what the reading saw there, unless a window covered it there
        // (owner's second test, 2026-10-25: the Beta 2 backpack, five by five, stood on in the backpack after the four
        // rows in view read empty; until then only a cell wholly in them gave way).
        var kept = before.Cells.Where(c => c.IsSlot
            ? keepSlot
            : !region.Cells.Any(n => !n.IsSlot && n.Rect.Overlaps(c.Rect)) && (!view.Any(p => p.Overlaps(c.Rect)) || region.Covered.Any(r => r.Overlaps(c.Rect)))).ToList();
        var parts = view.Select(p => before.Parts.FirstOrDefault(q => q.I == p.I && q.J == p.J && q.W == p.W && q.H > p.H) is { W: > 0 } whole ? whole : p).ToList();
        parts.AddRange(before.Parts.Where(q => !parts.Any(p => p.Overlaps(q))));
        var cols = parts.Count > 0 ? Math.Max(region.Cols, parts.Max(p => p.I + p.W)) : Math.Max(region.Cols, before.Cols);
        var rows = parts.Count > 0 ? Math.Max(region.Rows, parts.Max(p => p.J + p.H)) : Math.Max(region.Rows, before.Rows);
        if (kept.Count == 0 && parts.SequenceEqual(view) && cols == region.Cols && rows == region.Rows)
            return null;
        var cells = region.Cells.Concat(kept).OrderBy(c => c.IsSlot ? 0 : 1).ThenBy(c => c.J).ThenBy(c => c.I).ToList();
        return region with { Cells = cells, Parts = parts, Cols = cols, Rows = rows };
    }

    /// <summary>
    /// A reading's items whose foot a window or the view's end hid, each as the page has it where that may be the same item
    /// (build ruling, 2026-12-22): in the same place, as wide, one of the items read there, and over no other cell read (how
    /// tall it is, the reading can't say). Until then such a look took the count and the condition the page had, and left "one of N" for an item named.
    /// </summary>
    private static DeskRegion Footed(DeskRegion before, DeskRegion region)
    {
        if (!region.Cells.Any(c => c.FootHidden && !c.IsSlot))
            return region;
        return region with
        {
            Cells = region.Cells.Select(c => c.FootHidden && !c.IsSlot &&
                before.Cells.FirstOrDefault(o => !o.IsSlot && o.I == c.I && o.J == c.J && o.W == c.W && o.ItemId is { } item && c.Ids.Contains(item) &&
                                                 !region.Cells.Any(n => n != c && !n.IsSlot && n.Rect.Overlaps(o.Rect))) is { } had ? had : c).ToList(),
        };
    }

    // Whether two cells are the one place a pick is kept for: a slot by its key, a grid's cell by its top left.
    private static bool SamePlace(DeskCell a, DeskCell b) => a.IsSlot || b.IsSlot ? a.Slot == b.Slot : a.I == b.I && a.J == b.J;

    /// <summary>
    /// Whether a region as read is too blank to replace the page's version of it (owner's test of 2026-10-19: the Keys
    /// window after the game's SORT read as one "?" and took the place of its 73 keys; docs/DESIGN.md §4, *What it
    /// mirrors*): a window in which no cell was read (no item, no "one of N"), or a region that comes out with fewer than a
    /// third of the cells read that the page has for it while more of its grid held something unread than was read (a
    /// failed reading: the lines between the items not found). A region the player emptied reads its empty cells as
    /// empty, so it still replaces the page's: an unloaded backpack, a stash page paged to an emptier one.
    /// </summary>
    /// <param name="before">The page's version, kept cells and all.</param>
    /// <param name="reading">The region as this reading showed it.</param>
    /// <param name="merged">The reading with the cells a window covered kept from the page's.</param>
    public static bool Blank(DeskRegion before, DeskRegion reading, DeskRegion merged)
    {
        var had = before.ReadCells;
        if (had == 0)
            return false;
        var read = reading.ReadCells;
        if (reading.Kind == DeskRegionKind.ContainerWindow && read == 0)
            return true;
        var readArea = reading.Cells.Where(c => c.Ids.Count > 0).Sum(c => c.IsSlot ? 1 : c.W * c.H);
        return merged.ReadCells * 3 < had && reading.Unread > readArea;
    }

    /// <summary>
    /// A reading with each container window under the key of the page's window it is another look at, and under a key of its
    /// own where the page has none (build ruling, 2026-12-22; docs/DESIGN.md §4, *What it mirrors*, "Two containers of one
    /// name"): until then a window was its title alone, so a second Key case took the first one's place and its keys left
    /// the page. The windows of one name are matched one to one, the likest first (<see cref="Likeness"/>); two windows of
    /// one screenshot are never one. A window whose title names no container keeps its key.
    /// </summary>
    public static DeskPage Placed(DeskPage? old, DeskPage reading)
    {
        if (old is null)
            return reading;
        var regions = reading.Regions.ToList();
        foreach (var shown in Enumerable.Range(0, regions.Count).Where(n => regions[n].Kind == DeskRegionKind.ContainerWindow && regions[n].TitleIds.Count > 0)
                     .GroupBy(n => NameOf(regions[n])).ToList())
        {
            var had = old.Regions.Where(r => r.Kind == DeskRegionKind.ContainerWindow && NameOf(r) == shown.Key).ToList();
            if (had.Count == 0)
                continue;
            var several = shown.Count() > 1 || had.Count > 1 || Math.Max(Containers(old, regions[shown.First()]), Containers(reading, regions[shown.First()])) > 1;
            var pairs = (from n in shown
                         from before in had
                         let likeness = Likeness(before, regions[n], several)
                         where likeness is not null
                         orderby likeness descending, before.Key == regions[n].Key descending
                         select (Shown: n, Before: before.Key)).ToList();
            var keys = new Dictionary<int, string>();
            foreach (var (n, key) in pairs)
            {
                if (!keys.ContainsKey(n) && !keys.ContainsValue(key))
                    keys[n] = key;
            }
            var taken = had.Select(r => r.Key).ToHashSet(StringComparer.Ordinal);
            foreach (var n in shown)
            {
                if (!keys.TryGetValue(n, out var key))
                    taken.Add(key = FreeKey(shown.Key, taken));
                regions[n] = regions[n] with { Key = key };
            }
        }
        return reading with { Regions = regions };
    }

    /// <summary>A window's key for one more container of a name: the first the page has none by ("window:keys",
    /// "window:keys#2").</summary>
    internal static string FreeKey(string name, IReadOnlySet<string> taken)
    {
        for (var nth = 1; ; nth++)
        {
            var key = nth == 1 ? name : $"{name}#{nth}";
            if (!taken.Contains(key))
                return key;
        }
    }

    /// <summary>A window's key without its number: what the containers of one name share.</summary>
    internal static string NameOf(DeskRegion window) => window.Key.Split('#')[0];

    // How many cells of a page are containers a window's title names.
    private static int Containers(DeskPage page, DeskRegion window) => page.Regions.SelectMany(r => r.Cells)
        .Count(c => c.Holds == DeskHolds.Contents && c.Ids.Any(window.TitleIds.Contains));

    /// <summary>Below this many cells read in the emptier of two looks, and <see cref="ManyTell"/> in the fuller, what they
    /// hold tells too little.</summary>
    private const int FewTell = 3, ManyTell = 6;

    /// <summary>
    /// How alike two windows of one name are, 0 (nothing to tell by) to 2, or null when they are two containers. What they
    /// hold decides, not where it lies, as the game's SORT moves every item: two thirds of the emptier look's items are in
    /// the fuller one too (a few taken out or put in, or a part under a window), or half of them lie in the same cells (a
    /// good part swapped, nothing sorted). On real screenshots a case weeks apart kept over four fifths of its keys, most in
    /// their cells, and two cases of one name shared less than half, hardly one in its cell.
    /// Where that tells too little, one container is taken for as long as the page shows no second of its name: a copy too
    /// many would count its items twice for good, one too few comes back with its next screenshot. So for a look too blank
    /// (<see cref="Blank"/>), which leaves the page's as it stands; for looks of one or two items; and for the same kinds
    /// of item in other amounts (two Money cases, or one after a purchase).
    /// </summary>
    private static double? Likeness(DeskRegion before, DeskRegion shown, bool several)
    {
        var had = before.Cells.Where(c => c.Ids.Count > 0).ToList();
        var has = shown.Cells.Where(c => c.Ids.Count > 0).ToList();
        var (few, many) = (Math.Min(had.Count, has.Count), Math.Max(had.Count, has.Count));
        if (few == 0 || Blank(before, shown, shown))
            return 0;
        var shared = Shared(had, has, MayBeSame);
        var inPlace = has.Count(c => had.Any(o => SamePlace(o, c) && MayBeSame(o, c)));
        if (shared * 3 < few * 2 && inPlace * 2 < few)
        {
            var tells = few >= FewTell || many >= ManyTell || before.Cols != shown.Cols || before.Rows != shown.Rows;
            return tells || several ? null : 0;
        }
        if (several && few > 1 && Shared(had, has, (a, b) => MayBeSame(a, b) && (a.Count == b.Count || a.Count == 1 || b.Count == 1)) * 2 < few)
            return null;
        return (shared + inPlace) / (double)few;
    }

    private static bool MayBeSame(DeskCell a, DeskCell b) => a.Ids.Any(b.Ids.Contains);

    // How many items two looks have in common, each counted once: the ones named first, "one of N" from what is left.
    private static int Shared(IEnumerable<DeskCell> a, IEnumerable<DeskCell> b, Func<DeskCell, DeskCell, bool> same)
    {
        var left = a.OrderBy(c => c.Ids.Count).ToList();
        var shared = 0;
        foreach (var cell in b.OrderBy(c => c.Ids.Count))
        {
            var at = left.FindIndex(c => same(c, cell));
            if (at < 0)
                continue;
            left.RemoveAt(at);
            shared++;
        }
        return shared;
    }

    private sealed record Merged(DeskPage Page, IReadOnlySet<string> Changed, IReadOnlySet<string> Refused, IReadOnlySet<string> Kept, IReadOnlySet<string> Dropped,
        DeskPage Reading);

    private static Merged MergeAll(DeskPage? old, DeskPage reading)
    {
        reading = Placed(old, reading);
        var changed = new HashSet<string>(StringComparer.Ordinal);
        var refused = new HashSet<string>(StringComparer.Ordinal);
        var keptFrom = new HashSet<string>(StringComparer.Ordinal);
        var regions = new List<DeskRegion>();
        foreach (var shown in reading.Regions)
        {
            var region = shown;
            // A window of no cell and no title is no reading of anything (owner, 2026-10-25).
            if (Junk(region))
                continue;
            var before = old?.Region(region.Key);
            if (before is null && HeadingAlone(region))
                continue;
            var merged = region;
            // Another container in the slot (owner, 2026-10-26): the page's cells were the other one's, none of them stays.
            var mine = before is not null && !AnotherContainer(before, region) ? before : null;
            if (mine is not null)
                merged = region = Footed(mine, region);
            if (mine is not null && region.Partial && Filled(mine, region) is { } filled)
            {
                merged = filled;
                keptFrom.Add(region.Key);
            }
            else if (mine is not null && (region.Covered.Count > 0 || region.CoveredSlots.Count > 0))
            {
                var kept = mine.Cells.Where(c =>
                    c.IsSlot
                        ? region.CoveredSlots.Contains(c.Slot!) && !region.Cells.Any(n => n.Slot == c.Slot)
                        : region.Covered.Any(r => r.Overlaps(c.Rect)) && !region.Cells.Any(n => !n.IsSlot && n.Rect.Overlaps(c.Rect)));
                merged = region with { Cells = region.Cells.Concat(kept).OrderBy(c => c.IsSlot ? 0 : 1).ThenBy(c => c.J).ThenBy(c => c.I).ToList() };
            }
            merged = merged with { Covered = [], CoveredSlots = [], Unread = 0, Partial = false, Under = 0, LastIn = before?.LastIn, ReadAt = reading.ReadAt, Missed = 0 };
            // A reading too blank to stand for the region: the page's version stays, unchanged, shown all the same.
            if (before is not null && Blank(before, region, merged))
            {
                refused.Add(region.Key);
                keptFrom.Remove(region.Key);
                regions.Add(before with { Missed = 0 });
                continue;
            }
            // A "?" cell keeps its pick while the item picked is still among its candidates (owner, 2026-10-25: "until its
            // label changes"; until then only while it read exactly as it was): a slot by its key, a grid's cell by its place;
            // not in another container's grid.
            if (mine is not null && mine.Cells.Any(c => c.Pick is not null))
            {
                merged = merged with
                {
                    // A cell its picture settled has one id and no pick (owner, 2026-10-25: DeskIcons).
                    Cells = merged.Cells.Select(c => c.Pick is null && c.Ids.Count > 1 && mine.Cells.FirstOrDefault(o => o.Pick is { } pick && SamePlace(o, c) && c.Ids.Contains(pick)) is { } picked
                        ? c with { Pick = picked.Pick } : c).ToList(),
                };
            }
            if (before is null || !Same(before, merged))
                changed.Add(region.Key);
            regions.Add(merged);
        }
        // The regions the reading didn't show stay as they were, one more reading unseen.
        foreach (var region in old?.Regions ?? [])
        {
            if (regions.All(r => r.Key != region.Key))
                regions.Add(region with { Missed = region.Missed + 1 });
        }
        var page = Attach(new DeskPage(reading.ReadAt, regions));
        page = page with { Regions = Stacked(page.Regions, reading.Regions.Where(r => r.Kind == DeskRegionKind.ContainerWindow).ToDictionary(r => r.Key, r => r.Under, StringComparer.Ordinal)) };
        // A window attached to nothing that three readings in a row didn't show leaves the page (owner, 2026-10-25): what the
        // reading made of a misread heading or a region's grid, which nothing would ever take away. A real container's stays
        // (Gone).
        // The windows opened from it are attached anew without it, and leave with it when they were unseen as long: until
        // 2026-12-22 one stood on attached to a region the page no longer had, in no total (build ruling).
        var dropped = new HashSet<string>(StringComparer.Ordinal);
        while (page.Regions.Where(Gone).Select(r => r.Key).ToList() is { Count: > 0 } gone)
        {
            dropped.UnionWith(gone);
            page = Attach(page with { Regions = page.Regions.Where(r => !dropped.Contains(r.Key)).ToList() });
        }
        // A window kept from before whose container this reading brought (or took away) changed too.
        foreach (var window in page.Regions.Where(r => r.Kind == DeskRegionKind.ContainerWindow && !refused.Contains(r.Key)))
        {
            if (old?.Region(window.Key) is { } before && (before.AttachedTo != window.AttachedTo || before.SameName != window.SameName))
                changed.Add(window.Key);
            else if (changed.Contains(window.Key) && old?.Region(window.Key) is { } same && Same(same, window))
                changed.Remove(window.Key);
        }
        return new Merged(page, changed, refused, keptFrom, dropped, reading);
    }

    /// <summary>
    /// A page's regions with a screenshot's windows in the order they stand in on the desk (owner, 2026-12-22): the one on top
    /// in the game first, as far as the reading tells which lies over which (<see cref="DeskRegion.Under"/>); else a window
    /// before the one its container is in. Every other region keeps its place.
    /// </summary>
    /// <param name="under">The screenshot's windows by their key on the page, each with how many lie over it.</param>
    internal static IReadOnlyList<DeskRegion> Stacked(IReadOnlyList<DeskRegion> regions, IReadOnlyDictionary<string, int> under)
    {
        int Depth(DeskRegion window)
        {
            var depth = 0;
            for (var at = window; depth < regions.Count && at?.AttachedTo is { } a; depth++)
                at = regions.FirstOrDefault(r => r.Key == a.Region);
            return depth;
        }
        var windows = new Queue<DeskRegion>(regions.Where(r => under.ContainsKey(r.Key)).OrderBy(r => under[r.Key]).ThenByDescending(Depth));
        return regions.Select(r => under.ContainsKey(r.Key) ? windows.Dequeue() : r).ToList();
    }

    /// <summary>
    /// Each window attached to its container: the one cell of the page (outside the window itself) that holds contents and
    /// may be an item the window's title names. Several such cells: attached to none, with how many and where they are
    /// ("Not attached: 3 wallets on the page"); none: attached to none. "Zhuk" names two rigs of one size, so its cell is a
    /// "?" whose candidates are both: the window attaches to it either way (docs/DESIGN.md §4, *The cell*). A container has
    /// one window (build ruling, 2026-12-22): of several windows with the same one cell to attach to, the one attached to it
    /// already stays, and else none is, as nothing says whose it is; until then all were.
    /// </summary>
    public static DeskPage Attach(DeskPage page)
    {
        var regions = page.Regions.ToList();
        for (var w = 0; w < regions.Count; w++)
        {
            var window = regions[w];
            if (window.Kind != DeskRegionKind.ContainerWindow || window.TitleIds.Count == 0)
                continue;
            var holders = Holders(regions, window);
            if (holders.Count == 1 && Its(regions, window, holders[0].Cell))
            {
                // The window's grid says its cell is a container of the window's name: a "?" cell narrows to those.
                var (holder, cell) = holders[0];
                var narrowed = cell.Ids.Where(window.TitleIds.Contains).ToList();
                if (narrowed.Count < cell.Ids.Count)
                {
                    var at = regions.IndexOf(holder);
                    regions[at] = holder with { Cells = holder.Cells.Select(c => ReferenceEquals(c, cell) ? c with { Ids = narrowed } : c).ToList() };
                }
                regions[w] = window with { AttachedTo = new DeskAnchor(holder.Key, cell.I, cell.J, cell.Slot), SameName = 0, SameNameIn = [] };
            }
            else
                regions[w] = window with { AttachedTo = null, SameName = holders.Count, SameNameIn = holders.Select(h => h.Region.Key).Distinct().ToList() };
        }
        return Remembered(page with { Regions = regions });
    }

    // Each window with the part it counts in, for a page that has lost its container (DeskRegion.LastIn).
    private static DeskPage Remembered(DeskPage page) => page with
    {
        Regions = page.Regions.Select(r => r.Kind == DeskRegionKind.ContainerWindow && page.PartOf(r) is var part and (DeskPart.OnYou or DeskPart.Stash)
            ? r with { LastIn = part } : r).ToList(),
    };

    // The cells of a page (outside the window itself) that are containers a window's title names.
    private static List<(DeskRegion Region, DeskCell Cell)> Holders(IEnumerable<DeskRegion> regions, DeskRegion window) =>
        regions.Where(r => r.Key != window.Key)
            .SelectMany(r => r.Cells.Where(c => c.Holds == DeskHolds.Contents && c.Ids.Any(window.TitleIds.Contains)
                                                && !(c.IsSlot && DeskRegion.IsContainer(r.Kind)))
                .Select(c => (Region: r, Cell: c)))
            .ToList();

    // Whether the one cell a window could attach to is its own: no other window has it as its only one, or this one alone is
    // attached to it already.
    private static bool Its(IReadOnlyList<DeskRegion> regions, DeskRegion window, DeskCell cell)
    {
        var claims = regions.Where(r => r.Kind == DeskRegionKind.ContainerWindow && r.TitleIds.Count > 0 &&
                                        Holders(regions, r) is [var only] && ReferenceEquals(only.Cell, cell)).ToList();
        if (claims.Count <= 1)
            return true;
        var attached = claims.Where(r => r.AttachedTo is { } a && regions.Any(h => a.Region == h.Key && h.Cells.Any(c => ReferenceEquals(c, cell) && a.Is(h, c)))).ToList();
        return attached is [var one] && one.Key == window.Key;
    }

    private static bool Same(DeskRegion a, DeskRegion b) =>
        a.Kind == b.Kind && a.Title == b.Title && a.AttachedTo == b.AttachedTo && a.SameName == b.SameName && a.Cells.Count == b.Cells.Count &&
        a.Cells.All(c => b.Cells.Any(c.SameAs));

    // ---- the file ----

    /// <summary>The pages in a file, or none when there is none; a file that can't be read is set aside as
    /// <c>desk.json.unreadable</c> and the pages start over (the next screenshot brings them back).</summary>
    public static DeskLedger Load(string path, Action<string>? warn = null)
    {
        var ledger = new DeskLedger();
        if (!File.Exists(path))
            return ledger;
        try
        {
            var model = JsonSerializer.Deserialize(File.ReadAllText(path), DeskJson.Default.DeskFile);
            foreach (var (name, page) in model?.Modes ?? [])
            {
                if (ModeOf(name) is not { } mode || page is null)
                    continue;
                // A window of no cell and no title, or one attached to nothing that three readings didn't show, never stays
                // (owner, 2026-10-25). A file written before then says neither when a region was last shown nor how many
                // readings missed it: its windows attached to nothing are taken as long unseen (the owner's file of
                // 2026-10-19 carried four such, made of misread headings and the POUCH's grid).
                var regions = (page.Regions ?? []).Select(r => FromFile(r, page.ReadAt)).OfType<DeskRegion>().Where(r => !Junk(r) && !Gone(r)).ToList();
                // A file written before 2026-12-22 doesn't say which part its windows count in: as they are attached now.
                ledger._pages[mode] = Remembered(new DeskPage(page.ReadAt, regions));
            }
            return ledger;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException or FormatException)
        {
            warn?.Invoke($"The desk file couldn't be read ({e.GetType().Name}); starting over");
            try
            {
                File.Move(path, path + ".unreadable", overwrite: true);
            }
            catch (Exception moving) when (moving is IOException or UnauthorizedAccessException)
            {
            }
            return new DeskLedger();
        }
    }

    /// <summary>Writes the pages: a temporary file, then one move, so a crash leaves the old file whole.</summary>
    public void Save(string path)
    {
        var model = new DeskFile(Version, _pages.OrderBy(p => p.Key).ToDictionary(p => NameOf(p.Key),
            p => new PageFile(p.Value.ReadAt, p.Value.Regions.Select(r => ToFile(r, p.Value.ReadAt)).ToList()), StringComparer.Ordinal));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(model, DeskJson.Default.DeskFile));
        File.Move(temp, path, overwrite: true);
        Dirty = false;
    }

    // "pve", "pvp": the mode's name in lower case, as the notes and operational files write it.
    private static string NameOf(GameMode mode) => mode.ToString().ToLowerInvariant();

    private static GameMode? ModeOf(string? name) =>
        Enum.GetValues<GameMode>().Where(m => NameOf(m) == name).Select(m => (GameMode?)m).FirstOrDefault();

    private static RegionFile ToFile(DeskRegion r, DateTimeOffset pageAt) => new(r.Key, KindName(r.Kind), r.Cols, r.Rows,
        r.Cells.Select(c => new CellFile(c.I, c.J, c.W, c.H, c.Ids.ToList())
        {
            Slot = c.Slot,
            Count = c.Count > 1 ? c.Count : null,
            Print = c.Print?.ToString(),
            Fir = c.FoundInRaid,
            Holds = c.Holds switch { DeskHolds.Contents => "contents", DeskHolds.Mods => "mods", _ => null },
            Pick = c.Pick,
        }).ToList())
    {
        Title = r.Title,
        TitleIds = r.TitleIds.Count > 0 ? r.TitleIds.ToList() : null,
        AttachedTo = r.AttachedTo is { } a ? new AnchorFile(a.Region, a.I, a.J, a.Slot) : null,
        SameName = r.SameName > 0 ? r.SameName : null,
        SameNameIn = r.SameNameIn.Count > 0 ? r.SameNameIn.ToList() : null,
        LastIn = r.LastIn switch { DeskPart.OnYou => "you", DeskPart.Stash => "stash", _ => null },
        Parts = r.Parts.Count > 0 ? r.Parts.Select(p => new[] { p.I, p.J, p.W, p.H }).ToList() : null,
        ReadAt = r.ReadAt == DateTimeOffset.MinValue ? pageAt : r.ReadAt,
        Missed = r.Missed > 0 ? r.Missed : null,
    };

    private static DeskRegion? FromFile(RegionFile? r, DateTimeOffset pageAt)
    {
        if (r is null || KindOf(r.Kind) is not { } kind || r.Key.Length == 0)
            return null;
        return new DeskRegion(r.Key, kind, Math.Max(0, r.Cols), Math.Max(0, r.Rows), Once((r.Cells ?? []).Where(c => c is not null).Select(c => new DeskCell(c.I, c.J,
            Math.Max(1, c.W), Math.Max(1, c.H), (c.Ids ?? []).Where(id => id.Length > 0).ToList())
        {
            Slot = c.Slot,
            Count = Math.Max(1, c.Count ?? 1),
            Print = DeskPrint.Parse(c.Print),
            FoundInRaid = c.Fir,
            Holds = c.Holds switch { "contents" => DeskHolds.Contents, "mods" => DeskHolds.Mods, _ => DeskHolds.Nothing },
            Pick = c.Pick,
        })))
        {
            Title = r.Title,
            TitleIds = (r.TitleIds ?? []).Where(id => id.Length > 0).ToList(),
            AttachedTo = r.AttachedTo is { } a ? new DeskAnchor(a.Region, a.I, a.J, a.Slot) : null,
            SameName = r.SameName ?? 0,
            SameNameIn = r.SameNameIn ?? [],
            LastIn = r.LastIn switch { "you" => DeskPart.OnYou, "stash" => DeskPart.Stash, _ => null },
            Parts = (r.Parts ?? []).Where(p => p is { Length: 4 }).Select(p => new DeskRect(p[0], p[1], p[2], p[3])).ToList(),
            ReadAt = r.ReadAt ?? pageAt,
            // Written before 2026-10-25 (no time of its own): a window attached to nothing is taken as long unseen.
            Missed = r.Missed ?? (r.ReadAt is null && kind == DeskRegionKind.ContainerWindow && r.AttachedTo is null && (r.SameName ?? 0) == 0 ? MissedToDrop : 0),
        };
    }

    // A region's cells with each place taken once: a grid's cell lying over one before it is the same item read twice (a
    // file written before 2026-10-19's fix kept a window's compartment found twice, its cells counted twice), and so is a
    // second cell of one slot.
    private static List<DeskCell> Once(IEnumerable<DeskCell> cells)
    {
        var kept = new List<DeskCell>();
        foreach (var cell in cells)
        {
            if (!kept.Any(k => cell.IsSlot ? k.Slot == cell.Slot : !k.IsSlot && k.Rect.Overlaps(cell.Rect)))
                kept.Add(cell);
        }
        return kept;
    }

    private static string KindName(DeskRegionKind kind) => kind switch
    {
        DeskRegionKind.ContainerWindow => "window",
        _ => DeskRegion.KeyOf(kind),
    };

    private static DeskRegionKind? KindOf(string? name) => name switch
    {
        "loadout" => DeskRegionKind.Loadout,
        "rig" => DeskRegionKind.Rig,
        "pockets" => DeskRegionKind.Pockets,
        "special" => DeskRegionKind.SpecialSlots,
        "backpack" => DeskRegionKind.Backpack,
        "pouch" => DeskRegionKind.Pouch,
        "stash" => DeskRegionKind.Stash,
        "window" => DeskRegionKind.ContainerWindow,
        _ => null,
    };
}

// The file's shape (docs/DESIGN.md §8, "The desk file"): per mode the page's time and regions; per region its kind, size,
// compartments, a window's title and attachment; per cell its place, the ids it may be, count, printed condition,
// found-in-raid mark, what it holds unseen and a pick. Item ids and the containers' names only: no pixel, no other word.
internal sealed record DeskFile(int Version, Dictionary<string, PageFile>? Modes);

internal sealed record PageFile(DateTimeOffset ReadAt, List<RegionFile>? Regions);

internal sealed record RegionFile(string Key, string Kind, int Cols, int Rows, List<CellFile>? Cells)
{
    public string? Title { get; init; }
    public List<string>? TitleIds { get; init; }
    public AnchorFile? AttachedTo { get; init; }
    public int? SameName { get; init; }
    public List<string>? SameNameIn { get; init; }
    public string? LastIn { get; init; }
    public List<int[]>? Parts { get; init; }
    public DateTimeOffset? ReadAt { get; init; }
    public int? Missed { get; init; }
}

internal sealed record AnchorFile(string Region, int I, int J, string? Slot);

internal sealed record CellFile(int I, int J, int W, int H, List<string>? Ids)
{
    public string? Slot { get; init; }
    public int? Count { get; init; }
    public string? Print { get; init; }
    public bool? Fir { get; init; }
    public string? Holds { get; init; }
    public string? Pick { get; init; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, WriteIndented = true)]
[JsonSerializable(typeof(DeskFile))]
internal sealed partial class DeskJson : JsonSerializerContext;
