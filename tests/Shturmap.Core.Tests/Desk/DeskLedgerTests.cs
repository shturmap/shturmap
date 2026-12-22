using Shturmap.Core.Desk;
using Shturmap.Core.Logs;

namespace Shturmap.Core.Tests.Desk;

// The stash desk's page in hand (docs/DESIGN.md §2, "For the stash desk", what is kept; §4, *What it mirrors*, *The head
// line and the fold*; §8, "The desk file"): a newer reading replaces the regions it shows and keeps the others, the cells a
// window covered keep their last reading, a container window attaches to its one container, and the fold learns which
// regions changed. Made-up ids, 2026-01-01.
public sealed class DeskLedgerTests : IDisposable
{
    private const string Zhuk = "000000000000000000000201", ZhukOther = "000000000000000000000202", Water = "000000000000000000000203",
        Wallet = "000000000000000000000204", Salewa = "000000000000000000000205";

    private static readonly DateTimeOffset At = new(2026, 1, 1, 15, 40, 0, TimeSpan.FromHours(1));

    private readonly string _root = Directory.CreateTempSubdirectory("shturmap-desk-").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    private static DeskCell Cell(int i, int j, int w, int h, params string[] ids) => new(i, j, w, h, ids);

    private static DeskRegion Stash(params DeskCell[] cells) => new("stash", DeskRegionKind.Stash, 10, 12, cells);

    private static DeskRegion Backpack(params DeskCell[] cells) => new("backpack", DeskRegionKind.Backpack, 5, 7, cells);

    private static DeskRegion Window(string title, string[] titleIds, params DeskCell[] cells) =>
        new(DeskRegion.WindowKey(title), DeskRegionKind.ContainerWindow, 5, 4, cells) { Title = title, TitleIds = titleIds };

    private static DeskPage Page(int minutes, params DeskRegion[] regions) => new(At.AddMinutes(minutes), regions);

    [Fact]
    public void The_first_reading_changes_every_region()
    {
        var ledger = new DeskLedger();
        var change = ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water)), Backpack()));
        Assert.True(change.First);
        Assert.Equal(["backpack", "stash"], change.Changed.Order());
    }

    [Fact]
    public void A_newer_reading_replaces_the_regions_it_shows_and_keeps_the_others()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water)), Backpack(Cell(0, 0, 1, 1, Wallet))));
        var change = ledger.Apply(GameMode.Pve, Page(1, Stash(Cell(3, 3, 1, 2, Salewa))));
        Assert.False(change.First);
        Assert.Equal(["stash"], change.Changed);
        var page = ledger.Page(GameMode.Pve)!;
        Assert.Equal(Salewa, Assert.Single(page.Region("stash")!.Cells).ItemId);
        Assert.Equal(Wallet, Assert.Single(page.Region("backpack")!.Cells).ItemId);
        Assert.Equal(At.AddMinutes(1), page.ReadAt);
    }

    [Fact]
    public void A_reading_that_changed_nothing_changes_nothing()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water) with { FoundInRaid = true })));
        // The found-in-raid mark isn't what the fold compares: place, ids, count and condition are.
        Assert.Empty(ledger.Apply(GameMode.Pve, Page(1, Stash(Cell(0, 0, 1, 2, Water) with { FoundInRaid = false }))).Changed);
        Assert.Equal(["stash"], ledger.Apply(GameMode.Pve, Page(2, Stash(Cell(0, 0, 1, 2, Water) with { Count = 2 }))).Changed);
        Assert.Equal(["stash"], ledger.Apply(GameMode.Pve, Page(3, Stash(Cell(0, 0, 1, 2, Water) with { Count = 2, Print = new DeskPrint(30, 60) }))).Changed);
        Assert.Equal(["stash"], ledger.Apply(GameMode.Pve, Page(4, Stash(Cell(0, 0, 1, 2, Water, Salewa) with { Count = 2, Print = new DeskPrint(30, 60) }))).Changed);
    }

    [Fact]
    public void The_cells_a_window_covered_keep_their_last_reading()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water), Cell(4, 4, 2, 2, Salewa))));
        // The next screenshot: a window over the stash's lower right; the water moved, the cells under the window unread.
        var reading = Stash(Cell(1, 0, 1, 2, Water)) with { Covered = [new DeskRect(3, 3, 1, 1), new DeskRect(4, 4, 1, 1)] };
        ledger.Apply(GameMode.Pve, Page(1, reading));
        var cells = ledger.Page(GameMode.Pve)!.Region("stash")!.Cells;
        Assert.Contains(cells, c => c.ItemId == Salewa && c.I == 4);
        Assert.Contains(cells, c => c.ItemId == Water && c.I == 1);
        Assert.DoesNotContain(cells, c => c.ItemId == Water && c.I == 0);
    }

    [Fact]
    public void A_window_attaches_to_the_one_container_of_its_name()
    {
        var ledger = new DeskLedger();
        // "Zhuk" names two rigs of one size: the cell is a "?", and its window's grid attaches to it either way.
        var change = ledger.Apply(GameMode.Pve, Page(0,
            Backpack(Cell(1, 3, 4, 3, Zhuk, ZhukOther) with { Holds = DeskHolds.Contents }),
            Window("Zhuk", [Zhuk, ZhukOther], Cell(0, 0, 1, 2, Water))));
        var page = change.Page;
        var window = page.Region("window:zhuk")!;
        Assert.Equal(new DeskAnchor("backpack", 1, 3), window.AttachedTo);
        var cell = page.Region("backpack")!.Cells[0];
        Assert.False(page.Unseen(page.Region("backpack")!, cell));
        Assert.Equal(["backpack", "window:zhuk"], page.InReadingOrder().Select(r => r.Key).Where(k => k != "stash"));
    }

    [Fact]
    public void A_window_attaches_across_readings_and_narrows_a_question_cell_to_its_name()
    {
        var ledger = new DeskLedger();
        // The first screenshot shows the container (read as one of a rig or a body armour of one name)...
        ledger.Apply(GameMode.Pve, Page(0, Backpack(Cell(1, 3, 3, 3, Zhuk, Salewa) with { Holds = DeskHolds.Contents })));
        // ...the next one its window over it: the container's cell under the window keeps its reading.
        var change = ledger.Apply(GameMode.Pve, Page(1,
            Backpack() with { Covered = [new DeskRect(1, 3, 3, 3)] },
            Window("Zhuk", [Zhuk], Cell(0, 0, 1, 2, Water))));
        Assert.Equal(new DeskAnchor("backpack", 1, 3), change.Page.Region("window:zhuk")!.AttachedTo);
        Assert.Equal([Zhuk], change.Page.Region("backpack")!.Cells.Single().Ids);
        Assert.Contains("window:zhuk", change.Changed);
    }

    [Fact]
    public void Several_containers_of_one_name_leave_the_window_attached_to_none()
    {
        var ledger = new DeskLedger();
        var change = ledger.Apply(GameMode.Pve, Page(0,
            Stash(Cell(0, 0, 1, 1, Wallet) with { Holds = DeskHolds.Contents }, Cell(2, 0, 1, 1, Wallet) with { Holds = DeskHolds.Contents }),
            Backpack(Cell(0, 0, 1, 1, Wallet) with { Holds = DeskHolds.Contents }),
            Window("Wallet", [Wallet], Cell(0, 0, 1, 1, Water))));
        var window = change.Page.Region("window:wallet")!;
        Assert.Null(window.AttachedTo);
        Assert.Equal(3, window.SameName);
        Assert.Equal(["backpack", "stash"], window.SameNameIn.Order());
    }

    // Two containers of one name (build ruling, 2026-12-22): a window is another look at the page's window of its name when
    // it holds much the same items, wherever they lie; else it is a second container, and both stay.

    private const string KeyCase = "000000000000000000000210";

    // A key case's window: made-up keys numbered from "first", a row of ten after the other from cell "from" on.
    private static DeskRegion Keys(int first, int count, int from = 0, string key = "window:keys") =>
        new(key, DeskRegionKind.ContainerWindow, 11, 7, Enumerable.Range(0, count).Select(n => Cell((from + n) % 11, (from + n) / 11, 1, 1, Key(first + n))).ToList())
        {
            Title = "Keys", TitleIds = [KeyCase],
        };

    private static string Key(int n) => $"0000000000000000000009{n:00}";

    private static DeskCell Case(int i, int j) => Cell(i, j, 3, 2, KeyCase) with { Holds = DeskHolds.Contents };

    private static IReadOnlyList<string> Windows(DeskPage page) => page.Regions.Where(r => r.Kind == DeskRegionKind.ContainerWindow).Select(r => $"{r.Key} {r.Cells.Count}").Order().ToList();

    [Fact]
    public void A_second_container_of_one_name_keeps_the_first_ones_items()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Keys(0, 40)));
        // Another case of the name, of the same size: 15 keys, six of them doubles of the first one's.
        var change = ledger.Apply(GameMode.Pve, Page(1, Keys(34, 15)));
        Assert.Equal(["window:keys 40", "window:keys#2 15"], Windows(change.Page));
        Assert.Equal(["window:keys#2"], change.Changed);
        Assert.Equal("window:keys#2", Assert.Single(change.Reading!.Regions).Key);
        // Each one's next look is its own, whichever is shown.
        change = ledger.Apply(GameMode.Pve, Page(2, Keys(34, 16)));
        Assert.Equal(["window:keys 40", "window:keys#2 16"], Windows(change.Page));
        change = ledger.Apply(GameMode.Pve, Page(3, Keys(0, 39)));
        Assert.Equal(["window:keys 39", "window:keys#2 16"], Windows(change.Page));
        Assert.Equal(["window:keys"], change.Changed);
    }

    [Theory]
    [InlineData(0, 40, 0)] // unchanged
    [InlineData(0, 40, 5)] // sorted: every key in another cell
    [InlineData(6, 34, 3)] // a few taken out, then sorted
    [InlineData(0, 55, 9)] // some put in, then sorted
    [InlineData(38, 2, 0)] // all but two taken out
    [InlineData(12, 40, 2)] // twelve taken, twelve others put in
    public void Another_look_at_one_container_takes_the_place_of_the_one_before(int first, int count, int from)
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Case(0, 0), Case(4, 0)), Keys(0, 40)));
        var change = ledger.Apply(GameMode.Pve, Page(1, Stash(Case(0, 0), Case(4, 0)), Keys(first, count, from)));
        Assert.Equal([$"window:keys {count}"], Windows(change.Page));
    }

    [Fact]
    public void Half_the_items_in_their_cells_are_one_container_still()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Keys(0, 20)));
        // Ten taken out and ten others put in their cells, nothing sorted.
        var swapped = Keys(0, 20);
        swapped = swapped with { Cells = swapped.Cells.Select((c, n) => n < 10 ? c : c with { Ids = [Key(50 + n)] }).ToList() };
        Assert.Equal(["window:keys 20"], Windows(ledger.Apply(GameMode.Pve, Page(1, swapped)).Page));
    }

    [Fact]
    public void Two_windows_of_one_screenshot_are_never_one_and_each_finds_its_own()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Keys(0, 20), Keys(40, 12, key: "window:keys#2")));
        // The next screenshot has them the other way round.
        var change = ledger.Apply(GameMode.Pve, Page(1, Keys(40, 11), Keys(0, 21, key: "window:keys#2")));
        Assert.Equal(["window:keys 21", "window:keys#2 11"], Windows(change.Page));
        // Two alike to the last item, as two cases of the same ammunition are: still two.
        var twins = new DeskLedger();
        twins.Apply(GameMode.Pve, Page(0, Keys(0, 20)));
        Assert.Equal(["window:keys 20", "window:keys#2 20"], Windows(twins.Apply(GameMode.Pve, Page(1, Keys(0, 20), Keys(0, 20, key: "window:keys#2"))).Page));
    }

    [Theory]
    [InlineData(1, "window:keys 1")] // the page shows one case: what was in it was swapped
    [InlineData(2, "window:keys 2", "window:keys#2 1")] // two cases: the other one
    public void Too_few_items_to_tell_by_are_one_container_unless_the_page_shows_a_second(int cases, params string[] windows)
    {
        var ledger = new DeskLedger();
        var stash = Stash(Enumerable.Range(0, cases).Select(n => Case(n * 4, 0)).ToArray());
        ledger.Apply(GameMode.Pve, Page(0, stash, Keys(0, 2)));
        Assert.Equal(windows, Windows(ledger.Apply(GameMode.Pve, Page(1, stash, Keys(70, 1))).Page));
    }

    [Theory]
    [InlineData(1, "window:money 4")] // one case: spent from
    [InlineData(2, "window:money 4", "window:money#2 4")] // two: the other one
    public void The_same_money_in_other_amounts_is_one_case_unless_the_page_shows_a_second(int cases, params string[] windows)
    {
        DeskRegion Money(params int[] counts) => new("window:money", DeskRegionKind.ContainerWindow, 7, 7,
            counts.Select((n, at) => Cell(at, 0, 1, 1, Water) with { Count = n }).ToList()) { Title = "Money", TitleIds = [Wallet] };
        var stash = Stash(Enumerable.Range(0, cases).Select(n => Cell(n * 4, 0, 1, 1, Wallet) with { Holds = DeskHolds.Contents }).ToArray());
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, stash, Money(500, 400, 300, 200)));
        Assert.Equal(windows, Windows(ledger.Apply(GameMode.Pve, Page(1, stash, Money(90, 80, 70, 60))).Page));
        // A count the recognition didn't read is one: nothing to tell by.
        var unread = new DeskLedger();
        unread.Apply(GameMode.Pve, Page(0, stash, Money(500, 400, 300, 200)));
        Assert.Equal(["window:money 4"], Windows(unread.Apply(GameMode.Pve, Page(1, stash, Money(1, 1, 1, 200))).Page));
    }

    [Fact]
    public void A_container_has_one_window()
    {
        var ledger = new DeskLedger();
        // Two cases' windows, one case read: nothing says whose the cell is.
        var change = ledger.Apply(GameMode.Pve, Page(0, Stash(Case(4, 4)), Keys(0, 20), Keys(40, 12, key: "window:keys#2")));
        foreach (var key in new[] { "window:keys", "window:keys#2" })
        {
            Assert.Null(change.Page.Region(key)!.AttachedTo);
            Assert.Equal((1, "stash"), (change.Page.Region(key)!.SameName, Assert.Single(change.Page.Region(key)!.SameNameIn)));
        }
        // The window attached to it already keeps it, the second case's stands attached to none.
        ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Case(4, 4)), Keys(0, 20)));
        change = ledger.Apply(GameMode.Pve, Page(1, Stash(Case(4, 4)), Keys(40, 12)));
        Assert.Equal(new DeskAnchor("stash", 4, 4), change.Page.Region("window:keys")!.AttachedTo);
        Assert.Null(change.Page.Region("window:keys#2")!.AttachedTo);
        Assert.Equal(1, change.Page.Region("window:keys#2")!.SameName);
    }

    [Fact]
    public void A_window_opened_from_one_that_leaves_the_page_is_attached_to_none_or_leaves_with_it()
    {
        var bag = Window("Bag", [], Case(0, 0));
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 1, Water)), bag, Keys(0, 0)));
        Assert.Equal("window:bag", ledger.Page(GameMode.Pve)!.Region("window:keys")!.AttachedTo!.Region);
        for (var n = 1; n <= 2; n++)
            ledger.Apply(GameMode.Pve, Page(n, Stash(Cell(0, 0, 1, 1, Water))));
        // The bag, a misread heading's, leaves after three readings without it; an empty case's window unseen as long leaves
        // with it.
        Assert.Equal(["window:bag", "window:keys"], ledger.Apply(GameMode.Pve, Page(3, Stash(Cell(0, 0, 1, 1, Water)))).Dropped.Order());

        ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 1, Water)), bag, Keys(0, 20)));
        DeskChange change = null!;
        for (var n = 1; n <= 3; n++)
            change = ledger.Apply(GameMode.Pve, Page(n, Keys(0, 20)));
        // The keys, in view all along, stay and hang on nothing that is gone.
        Assert.Equal(["window:bag"], change.Dropped);
        Assert.Null(change.Page.Region("window:keys")!.AttachedTo);
    }

    // A window whose title names a container and in which items were read stays, however many readings show neither it nor
    // its container, and counts on in the part it was in (owner, 2026-12-22): here a Key case opened in a case of the stash,
    // the stash then paged on; a window of the gear likewise. The file keeps the part. One whose container was never on the
    // page counts in no total, as before.
    [Fact]
    public void A_containers_window_stays_and_counts_where_it_did_when_its_container_is_out_of_the_picture()
    {
        var items = Window("Items", [Wallet], Case(0, 0), Cell(3, 0, 1, 1, Salewa));
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents }), items, Keys(0, 20),
            Backpack(Cell(1, 3, 4, 3, Zhuk) with { Holds = DeskHolds.Contents }), Window("Zhuk", [Zhuk], Cell(0, 0, 1, 2, Water))));
        for (var n = 1; n <= 5; n++)
            Assert.Empty(ledger.Apply(GameMode.Pve, Page(n, Stash(Cell(0, 0, 1, 1, Water)), Backpack())).Dropped);
        var path = Path.Combine(_root, "desk.json");
        ledger.Save(path);
        foreach (var page in new[] { ledger.Page(GameMode.Pve)!, DeskLedger.Load(path).Page(GameMode.Pve)! })
        {
            Assert.Null(page.Region("window:items")!.AttachedTo);
            Assert.Equal("window:items", page.Region("window:keys")!.AttachedTo!.Region);
            Assert.Equal([(5, DeskPart.Stash), (5, DeskPart.Stash), (5, DeskPart.OnYou)],
                new[] { "window:items", "window:keys", "window:zhuk" }.Select(k => page.Region(k)!).Select(r => (r.Missed, page.PartOf(r))));
        }
        // Its container on the player now: it counts there.
        var moved = ledger.Apply(GameMode.Pve, Page(6, Backpack(Cell(0, 0, 2, 2, Wallet) with { Holds = DeskHolds.Contents }))).Page;
        Assert.Equal(DeskPart.OnYou, moved.PartOf(moved.Region("window:keys")!));

        var alone = new DeskLedger();
        var never = alone.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 1, Water)), Keys(0, 20))).Page;
        Assert.Equal(DeskPart.Neither, never.PartOf(never.Region("window:keys")!));
    }

    // The × at a window's head (owner, 2026-12-22): that window alone leaves the page and the file; one opened from it stays,
    // attached to none, and counts on where it did; its container's contents are unseen again. A screenshot that doesn't show
    // it open leaves it off, one that does brings it back. The page it had goes back whole (UNDO). Nothing else is ever taken.
    [Fact]
    public void A_window_taken_off_stays_off_until_a_screenshot_shows_it_open()
    {
        var items = Window("Items", [Wallet], Case(0, 0), Cell(3, 0, 1, 1, Salewa));
        var stash = Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents });
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, stash, items, Keys(0, 20)));
        ledger.Apply(GameMode.Pvp, Page(0, stash, items));
        var path = Path.Combine(_root, "desk.json");
        ledger.Save(path);

        Assert.All(new[] { "stash", "window:none" }, key => Assert.Null(ledger.Remove(GameMode.Pve, key)));
        Assert.False(ledger.Dirty);
        var had = ledger.Remove(GameMode.Pve, "window:items")!;
        Assert.True(ledger.Dirty);
        ledger.Save(path);
        foreach (var page in new[] { ledger.Page(GameMode.Pve)!, DeskLedger.Load(path).Page(GameMode.Pve)! })
        {
            Assert.Equal(["stash", "window:keys"], page.Regions.Select(r => r.Key).Order());
            var keys = page.Region("window:keys")!;
            Assert.Equal((null, 0, 20, DeskPart.Stash), (keys.AttachedTo, keys.SameName, keys.Cells.Count, page.PartOf(keys)));
            Assert.True(page.Unseen(page.Region("stash")!, page.Region("stash")!.Cells.Single()));
        }
        Assert.NotNull(ledger.Page(GameMode.Pvp)!.Region("window:items"));

        Assert.Null(ledger.Apply(GameMode.Pve, Page(1, stash)).Page.Region("window:items"));
        var back = ledger.Apply(GameMode.Pve, Page(2, stash, items));
        Assert.Contains("window:items", back.Changed);
        Assert.Equal("window:items", back.Page.Region("window:keys")!.AttachedTo!.Region);
        Assert.False(back.Page.Unseen(back.Page.Region("stash")!, back.Page.Region("stash")!.Cells.Single()));

        ledger.Remove(GameMode.Pve, "window:keys");
        ledger.Restore(GameMode.Pve, had);
        Assert.Same(had, ledger.Page(GameMode.Pve));
    }

    // A page of one window alone with that window taken off is no page: the next reading is the mode's first.
    [Fact]
    public void The_last_window_taken_off_leaves_no_page()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Keys(0, 20)));
        Assert.NotNull(ledger.Remove(GameMode.Pve, "window:keys"));
        Assert.Null(ledger.Page(GameMode.Pve));
        Assert.True(ledger.Apply(GameMode.Pve, Page(1, Stash())).First);
    }

    // A file written before 2026-12-22 doesn't say which part a window counts in: it is remembered from where the window is
    // attached in the file, for the reading that shows its container no more.
    [Fact]
    public void An_older_files_window_counts_on_where_it_was_attached()
    {
        var path = Path.Combine(_root, "desk.json");
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Case(4, 4)), Keys(0, 20)));
        ledger.Save(path);
        var text = File.ReadAllText(path);
        Assert.Contains("\"lastIn\": \"stash\"", text);
        File.WriteAllText(path, text.Replace("\"lastIn\"", "\"unknown\""));
        var old = DeskLedger.Load(path);
        var page = old.Apply(GameMode.Pve, Page(1, Stash(Cell(0, 0, 1, 1, Water)))).Page;
        Assert.Equal((0, DeskPart.Stash), (page.Region("window:keys")!.SameName, page.PartOf(page.Region("window:keys")!)));
    }

    // A screenshot's windows keep the order they lie in in the game, the one on top first (owner, 2026-12-22); where the
    // reading can't tell, a window stands before the one its container is in; the other regions keep their places.
    [Fact]
    public void A_screenshots_windows_keep_the_order_they_lie_in()
    {
        static IEnumerable<string> Order(DeskPage page) => page.Regions.Select(r => r.Key);
        var items = Window("Items", [Wallet], Case(0, 0));
        var stash = Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents });
        Assert.Equal(["window:keys", "window:items", "stash"], Order(new DeskLedger().Apply(GameMode.Pve, Page(0, items, Keys(0, 20), stash)).Page));
        // The Items case clicked to the front again: it lies over the keys.
        var ledger = new DeskLedger();
        Assert.Equal(["window:items", "window:keys", "stash"],
            Order(ledger.Apply(GameMode.Pve, Page(0, Keys(0, 20) with { Under = 1 }, items, stash)).Page));
        Assert.All(ledger.Page(GameMode.Pve)!.Regions, r => Assert.Equal(0, r.Under));
        // The windows of the screenshot before come after this one's.
        Assert.Equal(["stash", "window:keys", "window:items"], Order(ledger.Apply(GameMode.Pve, Page(1, stash, Keys(0, 20))).Page));
    }

    // An item whose foot a window hides (build ruling, 2026-12-22): its count, condition and mark weren't read, nor how tall
    // it is; the page's stands where it may be the one.
    [Fact]
    public void An_item_whose_foot_is_hidden_never_takes_a_better_reading_away()
    {
        var full = Cell(0, 0, 1, 2, Salewa) with { Print = new DeskPrint(30, 30), FoundInRaid = true };
        DeskPage After(DeskCell next)
        {
            var ledger = new DeskLedger();
            ledger.Apply(GameMode.Pve, Page(0, Stash(full, Cell(4, 0, 1, 1, Zhuk) with { Count = 60 })));
            return ledger.Apply(GameMode.Pve, Page(1, Stash(next, Cell(4, 0, 1, 1, Zhuk) with { FootHidden = true }))).Page;
        }
        // Cut to one cell, one of three: the page's magazine and its rounds stay, and the stack beside it keeps its count.
        var page = After(Cell(0, 0, 1, 1, Water, Salewa, Wallet) with { FootHidden = true });
        Assert.Equal(full, page.Region("stash")!.Cells[0]);
        Assert.Equal(60, page.Region("stash")!.Cells[1].Count);
        // Another item there, or the same one with its foot in view: as read.
        Assert.Equal([Water, Wallet], After(Cell(0, 0, 1, 1, Water, Wallet) with { FootHidden = true }).Region("stash")!.Cells[0].Ids);
        Assert.Equal(1, After(Cell(0, 0, 1, 1, Salewa)).Region("stash")!.Cells[0].H);
    }

    // The UNDO of a new page after a raid's notice (owner, 2026-10-26) puts a page back as the mode's exactly: its regions,
    // cells, picks and reading times, kept so in the file; the other mode's page as it was.
    [Fact]
    public void Restore_puts_a_page_back_exactly()
    {
        var path = Path.Combine(_root, "desk.json");
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water)), Backpack(Cell(0, 0, 1, 1, Wallet))));
        ledger.Apply(GameMode.Pve, Page(5, Stash(Cell(0, 0, 1, 2, Water), Cell(2, 0, 2, 2, Zhuk, ZhukOther))));
        Assert.True(ledger.Pick(GameMode.Pve, "stash", null, 2, 0, ZhukOther));
        ledger.Apply(GameMode.Pvp, Page(1, Stash(Cell(4, 4, 1, 1, Salewa))));
        var had = ledger.Page(GameMode.Pve)!;

        ledger.ApplyFresh(GameMode.Pve, Page(30, Stash(Cell(3, 3, 1, 2, Salewa))));
        ledger.Restore(GameMode.Pve, had);
        Assert.Same(had, ledger.Page(GameMode.Pve));
        Assert.Equal(Salewa, Assert.Single(ledger.Page(GameMode.Pvp)!.Region("stash")!.Cells).ItemId);
        ledger.Save(path);
        var back = DeskLedger.Load(path).Page(GameMode.Pve)!;
        Assert.Equal(At.AddMinutes(5), back.ReadAt);
        Assert.Equal((At, 1), (back.Region("backpack")!.ReadAt, back.Region("backpack")!.Missed));
        Assert.Equal(At.AddMinutes(5), back.Region("stash")!.ReadAt);
        Assert.Equal(ZhukOther, back.Region("stash")!.Cells.Single(c => c.I == 2).ItemId);
    }

    // Settings' CLEAR THE DESK (owner, 2026-11-01: "add a button to reset the desk"): the mode's page is forgotten, as
    // before its first reading, kept so in the file, and given back for the notice's UNDO; the other mode's stays; the next
    // reading is the mode's first. Forgetting a mode with no page changes nothing.
    [Fact]
    public void Forget_takes_the_modes_page_and_leaves_the_others()
    {
        var path = Path.Combine(_root, "desk.json");
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water)), Backpack(Cell(0, 0, 1, 1, Wallet))));
        ledger.Apply(GameMode.Pvp, Page(1, Stash(Cell(4, 4, 1, 1, Salewa))));
        ledger.Save(path);
        var had = ledger.Page(GameMode.Pve);

        Assert.Same(had, ledger.Forget(GameMode.Pve));
        Assert.True(ledger.Dirty);
        Assert.Null(ledger.Page(GameMode.Pve));
        ledger.Save(path);
        var file = DeskLedger.Load(path);
        Assert.Null(file.Page(GameMode.Pve));
        Assert.Equal(Salewa, Assert.Single(file.Page(GameMode.Pvp)!.Region("stash")!.Cells).ItemId);

        Assert.Null(ledger.Forget(GameMode.Pve));
        Assert.False(ledger.Dirty);
        var change = ledger.Apply(GameMode.Pve, Page(2, Stash(Cell(3, 3, 1, 2, Water))));
        Assert.True(change.First);
        Assert.Null(ledger.Page(GameMode.Pve)!.Region("backpack"));
    }

    // A page of no region (the desk file as the desk's CLEAR left it, 2026-10-26 to 27): the next reading is the mode's
    // first again, its regions come in, the rest stands as never read.
    [Fact]
    public void After_a_page_of_no_region_the_next_reading_is_the_modes_first()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water)), Backpack(Cell(0, 0, 1, 1, Wallet))));
        ledger.Restore(GameMode.Pve, new DeskPage(At.AddMinutes(1), []));
        var change = ledger.Apply(GameMode.Pve, Page(2, Stash(Cell(0, 0, 1, 2, Water))));
        Assert.True(change.First);
        Assert.Equal(["stash"], change.Changed);
        Assert.Null(ledger.Page(GameMode.Pve)!.Region("backpack"));
    }

    // The first reading after a raid (owner, 2026-10-26: "fresh after raid"): nothing of the page before stays, dimmed or
    // not; what the reading would have made of the page in hand comes with it, for the notice's UNDO.
    [Fact]
    public void A_fresh_page_keeps_nothing_of_the_one_before_and_gives_the_kept_one_for_undo()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water)), Backpack(Cell(0, 0, 1, 1, Wallet))));
        var (fresh, kept) = ledger.ApplyFresh(GameMode.Pve, Page(30, Stash(Cell(3, 3, 1, 2, Salewa))));
        Assert.True(fresh.First);
        Assert.Equal(["stash"], fresh.Changed);
        Assert.Equal(["stash"], fresh.Page.Regions.Select(r => r.Key));
        Assert.Same(fresh.Page, ledger.Page(GameMode.Pve));
        Assert.False(kept.First);
        Assert.Equal(["backpack", "stash"], kept.Page.Regions.Select(r => r.Key).Order());
        Assert.Equal(Salewa, Assert.Single(kept.Page.Region("stash")!.Cells).ItemId);
        Assert.Equal(At, kept.Page.Region("backpack")!.ReadAt);
    }

    [Fact]
    public void The_modes_keep_a_page_each()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 2, Water))));
        Assert.Null(ledger.Page(GameMode.Pvp));
        Assert.True(ledger.Apply(GameMode.Pvp, Page(1, Stash())).First);
        Assert.Single(ledger.Page(GameMode.Pve)!.Region("stash")!.Cells);
    }

    [Fact]
    public void The_file_keeps_the_pages_ids_and_marks_and_nothing_else()
    {
        var path = Path.Combine(_root, "desk.json");
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0,
            new DeskRegion("loadout", DeskRegionKind.Loadout, 11, 1, [Cell(1, 0, 1, 1, Zhuk, ZhukOther) with { Slot = "headwear", Print = new DeskPrint(46, 50), FoundInRaid = true }]),
            Backpack(Cell(1, 3, 4, 3, Zhuk) with { Holds = DeskHolds.Contents, FoundInRaid = true, Count = 1 }) with { Parts = [new DeskRect(0, 0, 5, 7)] },
            Window("Zhuk", [Zhuk], Cell(0, 0, 1, 2, Water) with { Count = 3 })));
        Assert.True(ledger.Dirty);
        ledger.Save(path);
        Assert.False(ledger.Dirty);
        var text = File.ReadAllText(path);
        Assert.Contains("\"version\": 1", text);
        Assert.Contains("\"pve\"", text);
        Assert.Contains("\"46/50\"", text);

        var page = DeskLedger.Load(path).Page(GameMode.Pve)!;
        Assert.Equal(At, page.ReadAt);
        var slot = page.Region("loadout")!.Cells.Single();
        Assert.Equal("headwear", slot.Slot);
        Assert.Equal(new DeskPrint(46, 50), slot.Print);
        // A slot's found-in-raid mark (read since 2026-10-28) is kept as a grid cell's is.
        Assert.True(slot.FoundInRaid);
        Assert.Equal([Zhuk, ZhukOther], slot.Ids);
        var zhuk = page.Region("backpack")!.Cells.Single();
        Assert.Equal((DeskHolds.Contents, true), (zhuk.Holds, zhuk.FoundInRaid));
        Assert.Equal([new DeskRect(0, 0, 5, 7)], page.Region("backpack")!.Parts);
        var window = page.Region("window:zhuk")!;
        Assert.Equal(("Zhuk", new DeskAnchor("backpack", 1, 3)), (window.Title, window.AttachedTo));
        Assert.Equal(3, window.Cells.Single().Count);
    }

    [Fact]
    public void A_file_that_cant_be_read_is_set_aside_and_the_pages_start_over()
    {
        var path = Path.Combine(_root, "desk.json");
        File.WriteAllText(path, "{ not json");
        string? warned = null;
        var ledger = DeskLedger.Load(path, w => warned = w);
        Assert.Null(ledger.Page(GameMode.Pve));
        Assert.NotNull(warned);
        Assert.True(File.Exists(path + ".unreadable"));
    }

    // Owner, 2026-10-25: a pick stays "until its label changes": while the item picked is still among the cell's candidates
    // in a newer reading (a grid's cell by its place, a slot by its key), whatever else the reading changed of it; until
    // then a count read differently dropped it.
    [Fact]
    public void A_pick_stays_with_its_cell_while_the_item_is_among_its_candidates()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 1, Zhuk, ZhukOther))));
        Assert.True(ledger.Pick(GameMode.Pve, "stash", null, 0, 0, ZhukOther));
        Assert.Equal(ZhukOther, ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Single().ItemId);
        Assert.False(ledger.Pick(GameMode.Pve, "stash", null, 0, 0, Water));
        // Read again with another count and a third candidate: the pick stays.
        ledger.Apply(GameMode.Pve, Page(1, Stash(Cell(0, 0, 1, 1, Zhuk, ZhukOther, Salewa) with { Count = 2 })));
        Assert.Equal(ZhukOther, ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Single().ItemId);
        // Its label changed: the item picked is no candidate any more, and the pick goes.
        ledger.Apply(GameMode.Pve, Page(2, Stash(Cell(0, 0, 1, 1, Water, Wallet))));
        Assert.Null(ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Single().Pick);
        // Another place is another cell.
        ledger.Apply(GameMode.Pve, Page(3, Stash(Cell(0, 0, 1, 1, Zhuk, ZhukOther))));
        Assert.True(ledger.Pick(GameMode.Pve, "stash", null, 0, 0, Zhuk));
        ledger.Apply(GameMode.Pve, Page(4, Stash(Cell(1, 0, 1, 1, Zhuk, ZhukOther))));
        Assert.Null(ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Single().Pick);
    }

    // Owner, 2026-10-25 (step 1c, DeskIcons): a cell its picture settled has one id and no pick; the picture's item stands,
    // whatever was picked of the cell's candidates before.
    [Fact]
    public void A_cell_its_picture_settled_keeps_its_one_id_and_takes_no_earlier_pick()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 1, Zhuk, ZhukOther))));
        Assert.True(ledger.Pick(GameMode.Pve, "stash", null, 0, 0, ZhukOther));
        // Read again, the picture settling it as the item picked: one id, no pick.
        ledger.Apply(GameMode.Pve, Page(1, Stash(Cell(0, 0, 1, 1, ZhukOther))));
        var settled = ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Single();
        Assert.Equal([ZhukOther], settled.Ids);
        Assert.Null(settled.Pick);
        // Picked again as "one of N", then settled as the other: the picture's item stands.
        ledger.Apply(GameMode.Pve, Page(2, Stash(Cell(0, 0, 1, 1, Zhuk, ZhukOther))));
        Assert.True(ledger.Pick(GameMode.Pve, "stash", null, 0, 0, ZhukOther));
        ledger.Apply(GameMode.Pve, Page(3, Stash(Cell(0, 0, 1, 1, Zhuk))));
        settled = ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Single();
        Assert.Equal(Zhuk, settled.ItemId);
        Assert.Null(settled.Pick);
    }

    [Fact]
    public void A_slots_pick_stays_while_its_item_is_among_the_slots_candidates()
    {
        var ledger = new DeskLedger();
        DeskRegion Loadout(params string[] ids) => new("loadout", DeskRegionKind.Loadout, 0, 0, [new DeskCell(1, 0, 1, 1, ids) { Slot = "headwear" }]);
        ledger.Apply(GameMode.Pve, Page(0, Loadout(Zhuk, ZhukOther)));
        Assert.True(ledger.Pick(GameMode.Pve, "loadout", "headwear", 0, 0, ZhukOther));
        // Its condition read anew, a third candidate among the slot's: the pick stays.
        var read = Loadout(ZhukOther, Zhuk, Salewa);
        ledger.Apply(GameMode.Pve, Page(1, read with { Cells = [read.Cells[0] with { Print = new DeskPrint(30, 50) }] }));
        Assert.Equal(ZhukOther, ledger.Page(GameMode.Pve)!.Region("loadout")!.Cells.Single().ItemId);
        ledger.Apply(GameMode.Pve, Page(2, Loadout(Water, Wallet)));
        Assert.Null(ledger.Page(GameMode.Pve)!.Region("loadout")!.Cells.Single().Pick);
    }

    // The owner's test of 2026-10-19: the Keys window read whole (73 keys), then after the game's SORT as one "?" across six
    // cells; that reading took the window's place and its keys left the total. A window with no cell read never replaces
    // the page's: the page's stays, unchanged, and the change says which it kept.
    [Fact]
    public void A_window_with_no_cell_read_keeps_the_pages()
    {
        var ledger = new DeskLedger();
        var keys = Enumerable.Range(0, 12).Select(n => Cell(n % 4, n / 4, 1, 1, Water)).ToArray();
        ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents }), Window("Keys", [Wallet], keys)));
        var change = ledger.Apply(GameMode.Pve, Page(1, Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents }),
            Window("Keys", [Wallet], Cell(0, 2, 4, 1)) with { Unread = 8 }));
        Assert.Equal(["window:keys"], change.Refused);
        Assert.DoesNotContain("window:keys", change.Changed);
        var window = ledger.Page(GameMode.Pve)!.Region("window:keys")!;
        Assert.Equal(12, window.Cells.Count);
        Assert.Equal(new DeskAnchor("stash", 4, 4), window.AttachedTo);
        // A first reading of a window keeps what it read, a "?" and all: there is nothing to keep instead.
        var first = new DeskLedger().Apply(GameMode.Pve, Page(0, Window("Keys", [Wallet], Cell(0, 2, 4, 1))));
        Assert.Empty(first.Refused);
        Assert.Single(first.Page.Region("window:keys")!.Cells);
    }

    // A region read with fewer than a third of the cells the page has for it, while more of it held something unread than
    // was read, is a failed reading (the lines between the items not found): the page's stays.
    [Fact]
    public void A_region_read_mostly_unread_keeps_the_pages()
    {
        var ledger = new DeskLedger();
        var full = Enumerable.Range(0, 30).Select(n => Cell(n % 10, n / 10, 1, 1, Water)).ToArray();
        ledger.Apply(GameMode.Pve, Page(0, Stash(full)));
        var change = ledger.Apply(GameMode.Pve, Page(1, Stash(Cell(0, 0, 1, 1, Water), Cell(1, 0, 1, 1, Salewa)) with { Unread = 25 }));
        Assert.Equal(["stash"], change.Refused);
        Assert.Empty(change.Changed);
        Assert.Equal(30, ledger.Page(GameMode.Pve)!.Region("stash")!.Cells.Count);
    }

    // A region the player emptied reads its empty cells as empty: few cells, nothing unread, and it replaces the page's (an
    // unloaded backpack after a raid, a stash paged to an emptier page). So does a window read whole with fewer items.
    [Fact]
    public void A_region_that_emptied_replaces_the_pages()
    {
        var ledger = new DeskLedger();
        var full = Enumerable.Range(0, 30).Select(n => Cell(n % 5, n / 5, 1, 1, Water)).ToArray();
        ledger.Apply(GameMode.Pve, Page(0, Backpack(full), Window("Keys", [Wallet], full[..12])));
        var change = ledger.Apply(GameMode.Pve, Page(1, Backpack(Cell(0, 0, 1, 1, Salewa)) with { Unread = 1 }, Window("Keys", [Wallet], Cell(0, 0, 1, 1, Water))));
        Assert.Empty(change.Refused);
        Assert.Equal(["backpack", "window:keys"], change.Changed.Order());
        Assert.Equal(Salewa, Assert.Single(ledger.Page(GameMode.Pve)!.Region("backpack")!.Cells).ItemId);
        Assert.Single(ledger.Page(GameMode.Pve)!.Region("window:keys")!.Cells);
        // A backpack taken off (a reading of its region with nothing in it) replaces it too.
        Assert.Empty(ledger.Apply(GameMode.Pve, Page(2, Backpack())).Refused);
        Assert.Empty(ledger.Page(GameMode.Pve)!.Region("backpack")!.Cells);
    }

    // A file written before the fix of 2026-10-19 kept a window's compartment found twice: its cells lay over each other and
    // counted twice. Read back, each place is taken once.
    [Fact]
    public void A_file_with_a_cell_read_twice_takes_it_once()
    {
        var path = Path.Combine(_root, "desk.json");
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, Window("Junk", [Wallet], Cell(0, 0, 2, 1, Water), Cell(2, 0, 1, 1, Salewa), Cell(0, 0, 2, 1, Water), Cell(1, 0, 1, 1, Zhuk))));
        ledger.Save(path);
        var cells = DeskLedger.Load(path).Page(GameMode.Pve)!.Region("window:junk")!.Cells;
        Assert.Equal([Water, Salewa], cells.Select(c => c.ItemId));
    }

    // ---- a region read in part (owner, 2026-10-25) ----

    private static DeskCell Slot(string key, params string[] ids) => new(0, 0, 1, 1, ids) { Slot = key };

    // The page's backpack: its slot and a grid of five by six with an item in its first and its last row.
    private static DeskRegion FullBackpack() =>
        new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6, [Slot("backpack", Zhuk), Cell(0, 0, 1, 2, Water), Cell(2, 5, 1, 1, Salewa)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
        };

    // The test set's 11-gear.png to 13-gear-keys.png (2026-10-19): the backpack read as its slot alone (its grid out of
    // view, then under the Keys window) took the place of the page's grid of five by six. A container whose grid wasn't
    // in view keeps the page's grid, size and cells; the slot read takes the slot's place.
    [Fact]
    public void A_containers_slot_read_alone_keeps_the_pages_grid()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack()));
        var lone = new DeskRegion("backpack", DeskRegionKind.Backpack, 0, 0, [Slot("backpack", Zhuk, ZhukOther) with { Print = new DeskPrint(1, 2) }]) { Partial = true };
        var change = ledger.Apply(GameMode.Pve, Page(1, lone));
        Assert.Equal(["backpack"], change.Kept);
        var backpack = change.Page.Region("backpack")!;
        Assert.Equal((5, 6), (backpack.Cols, backpack.Rows));
        Assert.Equal([new DeskRect(0, 0, 5, 6)], backpack.Parts);
        Assert.Equal(new DeskPrint(1, 2), backpack.Cells.Single(c => c.IsSlot).Print);
        Assert.Equal([Water, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));
        Assert.False(backpack.Partial);

        // Its slot under a window too (none read): the page's slot stays with its grid.
        change = ledger.Apply(GameMode.Pve, Page(2, new DeskRegion("backpack", DeskRegionKind.Backpack, 0, 0, []) { Partial = true, CoveredSlots = ["backpack"] }));
        Assert.Equal(3, change.Page.Region("backpack")!.Cells.Count);
        // A slot whose label wasn't read says nothing of the container: the page's named one stays.
        change = ledger.Apply(GameMode.Pve, Page(3, new DeskRegion("backpack", DeskRegionKind.Backpack, 0, 0, [Slot("backpack")]) { Partial = true }));
        Assert.Contains(Zhuk, change.Page.Region("backpack")!.Cells.Single(c => c.IsSlot).Ids);
    }

    // A container's region a first reading made from its heading alone (code review, 2026-10-25): no frame and no slot
    // read, its grid out of view; on the page it stood as its empty slot box, "empty" for "not read". A page without a
    // version of it doesn't take it (nor POCKETS of the kind), and draws it as never read; one with a version keeps its own.
    [Fact]
    public void A_region_made_from_its_heading_alone_stays_off_a_page_without_it()
    {
        var ledger = new DeskLedger();
        var alone = new DeskRegion("backpack", DeskRegionKind.Backpack, 0, 0, []) { Partial = true };
        var change = ledger.Apply(GameMode.Pve, Page(0, alone, new DeskRegion("pockets", DeskRegionKind.Pockets, 0, 0, []) { Partial = true },
            new DeskRegion("pouch", DeskRegionKind.Pouch, 0, 0, [Slot("pouch", Wallet)]) { Partial = true }));
        Assert.Null(change.Page.Region("backpack"));
        Assert.Null(change.Page.Region("pockets"));
        Assert.Equal(Wallet, change.Page.Region("pouch")!.Cells.Single().ItemId);
        // A slot seen empty (its frame in view, no label) is no reading in part: it stands, the grid gone with it.
        change = ledger.Apply(GameMode.Pve, Page(1, new DeskRegion("backpack", DeskRegionKind.Backpack, 0, 0, [])));
        Assert.NotNull(change.Page.Region("backpack"));

        ledger.Apply(GameMode.Pve, Page(2, FullBackpack()));
        change = ledger.Apply(GameMode.Pve, Page(3, alone));
        Assert.Equal(3, change.Page.Region("backpack")!.Cells.Count);
        Assert.Equal((5, 6), (change.Page.Region("backpack")!.Cols, change.Page.Region("backpack")!.Rows));
    }

    // Another container in the slot: the page's grid was the other one's, and goes.
    [Fact]
    public void A_slot_read_as_another_container_takes_the_pages_grid_away()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack()));
        var change = ledger.Apply(GameMode.Pve, Page(1, new DeskRegion("backpack", DeskRegionKind.Backpack, 0, 0, [Slot("backpack", Wallet)]) { Partial = true }));
        Assert.Empty(change.Kept);
        Assert.Equal(Wallet, change.Page.Region("backpack")!.Cells.Single().ItemId);
    }

    // The test set's 11-gear.png and 12-gear.png (2026-10-19): the backpack's grid ran out of view at the column's foot, four
    // rows of six in view, all of them empty. The rows in view are read as they show (the water taken out); the page keeps
    // what lies below them, and the grid stands as tall as the page had it.
    [Fact]
    public void A_grid_cut_at_the_columns_foot_keeps_the_pages_rows_below_it()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack()));
        var cut = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 4, [Slot("backpack", Zhuk), Cell(1, 1, 2, 1, Wallet)])
        {
            Parts = [new DeskRect(0, 0, 5, 4)],
            Partial = true,
        };
        var change = ledger.Apply(GameMode.Pve, Page(1, cut));
        Assert.Equal(["backpack"], change.Kept);
        var backpack = change.Page.Region("backpack")!;
        Assert.Equal((5, 6), (backpack.Cols, backpack.Rows));
        Assert.Equal([new DeskRect(0, 0, 5, 6)], backpack.Parts);
        Assert.Equal([Wallet, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));
        // A first reading of a region cut so is what it shows: nothing to keep.
        var first = new DeskLedger().Apply(GameMode.Pve, Page(0, cut));
        Assert.Empty(first.Kept);
        Assert.Equal((5, 4), (first.Page.Region("backpack")!.Cols, first.Page.Region("backpack")!.Rows));
    }

    // The owner's second test of 2026-10-25, picture 17: the Beta 2 backpack (five by five, read in the backpack's grid in 14,
    // its rows below the Beta 2 window) was taken to the stash; the backpack's four rows in view read empty, and the page
    // kept the Beta 2 in them, as it lay in part below the foot. A page's cell the rows read overlap is what the reading saw
    // there; one wholly below them stays.
    [Fact]
    public void A_pages_cell_the_rows_read_overlap_gives_way_to_them()
    {
        var ledger = new DeskLedger();
        var beta = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6, [Slot("backpack", Zhuk), Cell(0, 0, 5, 5, Wallet), Cell(2, 5, 1, 1, Salewa)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
        };
        ledger.Apply(GameMode.Pve, Page(0, beta));
        var emptied = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 4, [Slot("backpack", Zhuk)])
        {
            Parts = [new DeskRect(0, 0, 5, 4)],
            Partial = true,
        };
        var backpack = ledger.Apply(GameMode.Pve, Page(1, emptied)).Page.Region("backpack")!;
        Assert.Equal([Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));
        Assert.Equal((5, 6), (backpack.Cols, backpack.Rows));
    }

    // ---- the two ways a page's cells stay: a region read in part (Filled) and the cells a window covered ----
    // (code review, 2026-10-25: each case held by a test before the two are made one, or left two.)

    // A region read in part keeps the page's slot where the reading read none, under a window or not (its grid in view, its
    // slot scrolled away); a region read whole keeps it only where a window covered it (the next test).
    [Fact]
    public void A_region_read_in_part_keeps_the_pages_slot_where_none_was_read_under_a_window_or_not()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack()));
        var grid = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 4, [Cell(0, 0, 1, 2, Water)])
        {
            Parts = [new DeskRect(0, 0, 5, 4)],
            Partial = true,
        };
        var change = ledger.Apply(GameMode.Pve, Page(1, grid));
        Assert.Equal(["backpack"], change.Kept);
        var backpack = change.Page.Region("backpack")!;
        Assert.Equal(Zhuk, backpack.Cells.Single(c => c.IsSlot).ItemId);
        Assert.Equal([Water, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));
    }

    // A region read whole (its frames and slot in view): the page's slot stays where a window covered it, and a slot read
    // with its label unread stands as read, the page's named one gone (read in part, the page's named one stays:
    // A_containers_slot_read_alone_keeps_the_pages_grid). The page's cells nothing covered go.
    [Fact]
    public void A_region_read_whole_keeps_the_pages_slot_only_under_a_window()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack()));
        var covered = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6, [Cell(0, 0, 1, 2, Water)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
            CoveredSlots = ["backpack"],
        };
        var change = ledger.Apply(GameMode.Pve, Page(1, covered));
        Assert.Empty(change.Kept);
        var backpack = change.Page.Region("backpack")!;
        Assert.Equal(Zhuk, backpack.Cells.Single(c => c.IsSlot).ItemId);
        Assert.Equal([Water], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));

        var unread = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6, [Slot("backpack"), Cell(0, 0, 1, 2, Water)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
        };
        backpack = ledger.Apply(GameMode.Pve, Page(2, unread)).Page.Region("backpack")!;
        Assert.Empty(backpack.Cells.Single(c => c.IsSlot).Ids);
    }

    // A region read in part whose slot reads another container (owner, 2026-10-26; until then the page's cells a window
    // covered stayed): the page's grid was the other one's, so nothing of it is kept, covered or not (none kept, the size
    // as read); the new grid's cells under the window stay unread until a reading shows them.
    [Fact]
    public void A_slot_read_as_another_container_keeps_none_of_the_pages_cells_covered_or_not()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack()));
        var other = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 4, [Slot("backpack", Wallet)])
        {
            Parts = [new DeskRect(0, 0, 5, 4)],
            Covered = [new DeskRect(0, 0, 1, 1)],
            Partial = true,
        };
        var change = ledger.Apply(GameMode.Pve, Page(1, other));
        Assert.Empty(change.Kept);
        var backpack = change.Page.Region("backpack")!;
        Assert.Equal([Wallet], backpack.Cells.Select(c => c.ItemId));
        Assert.Equal((5, 4), (backpack.Cols, backpack.Rows));
        Assert.Equal([new DeskRect(0, 0, 5, 4)], backpack.Parts);
    }

    // The same, read whole (its slot and grid in view, a window over its top left; owner, 2026-10-26): the page's cells under
    // the window and a "?" cell's pick at a place the new grid reads were the other container's, and go. A slot whose label
    // wasn't read says nothing of the container: the page's cells under the window stay, its pick with its cell.
    [Fact]
    public void A_region_read_whole_whose_slot_reads_another_container_keeps_none_of_the_pages_cells_or_picks()
    {
        DeskLedger Picked()
        {
            var ledger = new DeskLedger();
            ledger.Apply(GameMode.Pve, Page(0, new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6,
                [Slot("backpack", Zhuk), Cell(0, 0, 1, 2, Water), Cell(2, 5, 1, 1, Water, Salewa)])
            {
                Parts = [new DeskRect(0, 0, 5, 6)],
            }));
            Assert.True(ledger.Pick(GameMode.Pve, "backpack", null, 2, 5, Salewa));
            return ledger;
        }
        DeskRegion Reading(DeskCell slot) => new("backpack", DeskRegionKind.Backpack, 5, 6, [slot, Cell(2, 5, 1, 1, Water, Salewa)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
            Covered = [new DeskRect(0, 0, 1, 2)],
        };

        var backpack = Picked().Apply(GameMode.Pve, Page(1, Reading(Slot("backpack", Wallet)))).Page.Region("backpack")!;
        Assert.Equal(Wallet, backpack.Cells.Single(c => c.IsSlot).ItemId);
        Assert.Null(Assert.Single(backpack.Cells, c => !c.IsSlot).Pick);

        backpack = Picked().Apply(GameMode.Pve, Page(1, Reading(Slot("backpack")))).Page.Region("backpack")!;
        Assert.Equal([Water, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));
    }

    // Step 1c (DeskIcons) on both paths: a "?" cell read again settled by its picture takes no earlier pick, and that pick
    // is gone for good (read as "one of N" once more, it has none); a page's "?" cell kept, below the column's foot or
    // under a window, keeps its own pick.
    [Fact]
    public void A_kept_cell_keeps_its_pick_and_a_settled_one_takes_none()
    {
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6,
            [Slot("backpack", Zhuk), Cell(0, 0, 1, 1, Water, Salewa), Cell(2, 5, 1, 1, Water, Salewa)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
        }));
        Assert.True(ledger.Pick(GameMode.Pve, "backpack", null, 0, 0, Salewa));
        Assert.True(ledger.Pick(GameMode.Pve, "backpack", null, 2, 5, Water));
        // Cut at the column's foot, the cell in view settled as the other item.
        var cut = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 4, [Slot("backpack", Zhuk), Cell(0, 0, 1, 1, Water)])
        {
            Parts = [new DeskRect(0, 0, 5, 4)],
            Partial = true,
        };
        var cells = ledger.Apply(GameMode.Pve, Page(1, cut)).Page.Region("backpack")!.Cells;
        var settled = cells.Single(c => !c.IsSlot && c.J == 0);
        Assert.Equal([Water], settled.Ids);
        Assert.Null(settled.Pick);
        Assert.Equal(Water, cells.Single(c => !c.IsSlot && c.J == 5).Pick);
        // Read whole, the cell below under a window and the one above "one of N" again.
        var whole = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6, [Slot("backpack", Zhuk), Cell(0, 0, 1, 1, Water, Salewa)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
            Covered = [new DeskRect(2, 5, 1, 1)],
        };
        cells = ledger.Apply(GameMode.Pve, Page(2, whole)).Page.Region("backpack")!.Cells;
        Assert.Null(cells.Single(c => !c.IsSlot && c.J == 0).Pick);
        Assert.Equal(Water, cells.Single(c => !c.IsSlot && c.J == 5).Pick);
    }

    // A page's cell the compartments read overlap, under a window there: read in part, it stays (beside
    // A_pages_cell_the_rows_read_overlap_gives_way_to_them); a cell read over it takes its place, read in part or whole.
    [Fact]
    public void A_pages_cell_the_rows_read_overlap_stays_under_a_window_unless_a_cell_is_read_over_it()
    {
        var ledger = new DeskLedger();
        var beta = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 6, [Slot("backpack", Zhuk), Cell(0, 0, 5, 5, Wallet), Cell(2, 5, 1, 1, Salewa)])
        {
            Parts = [new DeskRect(0, 0, 5, 6)],
        };
        ledger.Apply(GameMode.Pve, Page(0, beta));
        var under = new DeskRegion("backpack", DeskRegionKind.Backpack, 5, 4, [Slot("backpack", Zhuk)])
        {
            Parts = [new DeskRect(0, 0, 5, 4)],
            Covered = [new DeskRect(0, 0, 2, 2)],
            Partial = true,
        };
        var backpack = ledger.Apply(GameMode.Pve, Page(1, under)).Page.Region("backpack")!;
        Assert.Equal([Wallet, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));

        var over = under with { Cells = [Slot("backpack", Zhuk), Cell(3, 3, 1, 1, Water)] };
        backpack = ledger.Apply(GameMode.Pve, Page(2, over)).Page.Region("backpack")!;
        Assert.Equal([Water, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));

        ledger.Apply(GameMode.Pve, Page(3, beta));
        var whole = beta with { Cells = [Slot("backpack", Zhuk), Cell(3, 3, 1, 1, Water)], Covered = [new DeskRect(0, 0, 2, 2), new DeskRect(2, 5, 1, 1)] };
        backpack = ledger.Apply(GameMode.Pve, Page(4, whole)).Page.Region("backpack")!;
        Assert.Equal([Water, Salewa], backpack.Cells.Where(c => !c.IsSlot).Select(c => c.ItemId));
    }

    // ---- what leaves the page (owner, 2026-10-25) ----

    // The owner's page of 2026-10-19 kept four windows made of misread headings and the POUCH's grid, which no reading
    // would ever take away. A window attached to nothing that three readings in a row don't show leaves the page; one
    // attached to its container stays however long it goes unseen.
    [Fact]
    public void A_window_attached_to_nothing_leaves_the_page_after_three_readings_that_dont_show_it()
    {
        var ledger = new DeskLedger();
        var change = ledger.Apply(GameMode.Pve, Page(0,
            Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents }),
            Window("Keys", [Wallet], Cell(0, 0, 1, 1, Water)),
            Window("Ace cover", [], Cell(0, 0, 1, 1, Salewa))));
        Assert.Null(change.Page.Region("window:acecover")!.AttachedTo);
        for (var n = 1; n <= 2; n++)
        {
            change = ledger.Apply(GameMode.Pve, Page(n, Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents })));
            Assert.Equal(n, change.Page.Region("window:acecover")!.Missed);
            Assert.Empty(change.Dropped);
        }
        change = ledger.Apply(GameMode.Pve, Page(3, Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents })));
        Assert.Equal(["window:acecover"], change.Dropped);
        Assert.Null(change.Page.Region("window:acecover"));
        Assert.Equal(3, change.Page.Region("window:keys")!.Missed);
        Assert.NotNull(change.Page.Region("window:keys")!.AttachedTo);
        // A reading that shows a window counts from naught again.
        change = ledger.Apply(GameMode.Pve, Page(4, Window("Keys", [Wallet], Cell(0, 0, 1, 1, Water))));
        Assert.Equal(0, change.Page.Region("window:keys")!.Missed);
    }

    // A window of no cell and no title is no reading of anything: never on the page, read or loaded.
    [Fact]
    public void A_window_with_no_cell_and_no_title_is_never_kept()
    {
        var ledger = new DeskLedger();
        var nameless = new DeskRegion(DeskRegion.WindowKey(""), DeskRegionKind.ContainerWindow, 1, 2, []);
        var change = ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(0, 0, 1, 1, Water)), nameless));
        Assert.Null(change.Page.Region("window:"));
        Assert.DoesNotContain("window:", change.Changed);

        var path = Path.Combine(_root, "desk.json");
        File.WriteAllText(path, """
            { "version": 1, "modes": { "pve": { "readAt": "2026-01-01T15:40:00+01:00", "regions": [
              { "key": "stash", "kind": "stash", "cols": 10, "rows": 12, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 1, "ids": [ "000000000000000000000203" ] } ], "readAt": "2026-01-01T15:40:00+01:00" },
              { "key": "window:", "kind": "window", "cols": 1, "rows": 2, "cells": [], "readAt": "2026-01-01T15:40:00+01:00" } ] } } }
            """);
        Assert.Null(DeskLedger.Load(path).Page(GameMode.Pve)!.Region("window:"));
    }

    // The owner's second test of 2026-10-25, picture 14: a pistol's rounds "0/17" in the stash, read "Ø/17", made a window of one
    // cell of nothing. A window with no cell read whose title names no container of the catalogue is never kept, read or
    // loaded; one whose title names a container stays (its window may lie under another).
    [Fact]
    public void A_window_with_no_cell_read_whose_title_names_nothing_is_never_kept()
    {
        var ledger = new DeskLedger();
        var rounds = Window("Ø/17", [], Cell(0, 0, 1, 2));
        var covered = Window("Keys", [Wallet]);
        var change = ledger.Apply(GameMode.Pve, Page(0, Stash(Cell(4, 4, 2, 2, Wallet) with { Holds = DeskHolds.Contents }), rounds, covered));
        Assert.Null(change.Page.Region(rounds.Key));
        Assert.NotNull(change.Page.Region("window:keys"));

        var path = Path.Combine(_root, "desk.json");
        File.WriteAllText(path, """
            { "version": 1, "modes": { "pve": { "readAt": "2026-01-01T15:40:00+01:00", "regions": [
              { "key": "stash", "kind": "stash", "cols": 10, "rows": 12, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 1, "ids": [ "000000000000000000000203" ] } ], "readAt": "2026-01-01T15:40:00+01:00" },
              { "key": "window:ø17", "kind": "window", "cols": 1, "rows": 2, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 2, "ids": [] } ], "title": "Ø/17", "readAt": "2026-01-01T15:40:00+01:00" } ] } } }
            """);
        Assert.Null(DeskLedger.Load(path).Page(GameMode.Pve)!.Region("window:ø17"));
    }

    // Each region keeps when the screenshot that last showed it was taken (for its head, "BACKPACK · 15:40") and how many
    // readings have missed it since; a file written before 2026-10-25 has neither: its regions take the page's time, and
    // its windows attached to nothing, unseen for how long it can't say, don't stay.
    [Fact]
    public void Each_region_keeps_its_reading_time_and_a_file_without_one_drops_its_windows_attached_to_nothing()
    {
        var path = Path.Combine(_root, "desk.json");
        var ledger = new DeskLedger();
        ledger.Apply(GameMode.Pve, Page(0, FullBackpack(), Stash(Cell(0, 0, 1, 1, Water))));
        ledger.Apply(GameMode.Pve, Page(5, Stash(Cell(0, 0, 1, 1, Salewa))));
        var page = ledger.Page(GameMode.Pve)!;
        Assert.Equal(At, page.Region("backpack")!.ReadAt);
        Assert.Equal(At.AddMinutes(5), page.Region("stash")!.ReadAt);
        Assert.Equal(1, page.Region("backpack")!.Missed);
        ledger.Save(path);
        var text = File.ReadAllText(path);
        Assert.Contains("\"readAt\": \"2026-01-01T15:40:00+01:00\"", text);
        Assert.Contains("\"missed\": 1", text);
        var loaded = DeskLedger.Load(path).Page(GameMode.Pve)!;
        Assert.Equal((At, 1), (loaded.Region("backpack")!.ReadAt, loaded.Region("backpack")!.Missed));
        Assert.Equal(At.AddMinutes(5), loaded.Region("stash")!.ReadAt);

        // The owner's file of 2026-10-19, in short: the Keys window attached to its case in the stash, a Junk window
        // attached to its box, "*ACE COVER" and a window of no name attached to nothing.
        File.WriteAllText(path, """
            { "version": 1, "modes": { "pve": { "readAt": "2026-01-01T15:40:00+01:00", "regions": [
              { "key": "stash", "kind": "stash", "cols": 10, "rows": 12, "cells": [
                { "i": 7, "j": 9, "w": 2, "h": 1, "ids": [ "000000000000000000000204" ], "holds": "contents" },
                { "i": 4, "j": 3, "w": 2, "h": 2, "ids": [ "000000000000000000000201" ], "holds": "contents" } ] },
              { "key": "window:keys", "kind": "window", "cols": 11, "rows": 7, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 1, "ids": [ "000000000000000000000203" ] } ],
                "title": "Keys", "titleIds": [ "000000000000000000000204" ], "attachedTo": { "region": "stash", "i": 7, "j": 9 } },
              { "key": "window:junk", "kind": "window", "cols": 22, "rows": 14, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 1, "ids": [ "000000000000000000000205" ] } ],
                "title": "Junk", "titleIds": [ "000000000000000000000201" ], "attachedTo": { "region": "stash", "i": 4, "j": 3 } },
              { "key": "window:acecover", "kind": "window", "cols": 2, "rows": 2, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 1, "ids": [ "000000000000000000000205" ] } ],
                "title": "*ACE COVER" },
              { "key": "window:", "kind": "window", "cols": 3, "rows": 3, "cells": [ { "i": 0, "j": 0, "w": 1, "h": 1, "ids": [ "000000000000000000000203" ] } ] } ] } } }
            """);
        var old = DeskLedger.Load(path).Page(GameMode.Pve)!;
        Assert.Equal(["stash", "window:junk", "window:keys"], old.Regions.Select(r => r.Key).Order());
        Assert.All(old.Regions, r => Assert.Equal(At, r.ReadAt));
    }

    // A slot's "?" is picked by its key (the helmet in three colours).
    [Fact]
    public void A_slot_is_picked_by_its_key()
    {
        var ledger = new DeskLedger();
        var loadout = new DeskRegion("loadout", DeskRegionKind.Loadout, 0, 0, [new DeskCell(0, 0, 0, 0, [Zhuk, ZhukOther]) { Slot = "headwear" }]);
        ledger.Apply(GameMode.Pve, new DeskPage(DateTimeOffset.UnixEpoch, [loadout]));
        Assert.False(ledger.Pick(GameMode.Pve, "loadout", "earpiece", 0, 0, Zhuk));
        Assert.True(ledger.Pick(GameMode.Pve, "loadout", "headwear", 0, 0, Zhuk));
        Assert.Equal(Zhuk, ledger.Page(GameMode.Pve)!.Region("loadout")!.Cells.Single().ItemId);
    }
}
