using Shturmap.Core.Desk;

namespace Shturmap.Core.Tests.Desk;

// The page while a screenshot is read (owner, 2026-11-04, decision page: D1 C + D): the page in hand, the regions read so
// far merged in as the reading's end will merge them, the screenshot's item frames standing as cells of no item where
// nothing is read yet.
public class DeskUnderwayTests
{
    private const string Water = "water", Gpu = "gpu";
    private static readonly DateTimeOffset Before = new(2026, 1, 1, 14, 2, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Before.AddMinutes(7);

    private static DeskRegion Backpack(DateTimeOffset at, params DeskCell[] cells) =>
        new("backpack", DeskRegionKind.Backpack, 5, 4, cells) { Parts = [new DeskRect(0, 0, 5, 4)], ReadAt = at };

    private static DeskRegion Rig(DateTimeOffset at, params DeskCell[] cells) =>
        new("rig", DeskRegionKind.Rig, 4, 2, cells) { Parts = [new DeskRect(0, 0, 2, 2), new DeskRect(2, 0, 2, 2)], ReadAt = at };

    private static DeskCell Frame(int i, int j, int w = 1, int h = 1) => new(i, j, w, h, []);

    [Fact]
    public void Over_no_page_the_outline_stands_alone_every_region_reading_and_a_read_region_comes_in_whole()
    {
        var outline = new DeskPage(Now, [Rig(default, Frame(0, 0, 1, 2)), Backpack(default, Frame(0, 0, 1, 2), Frame(4, 0))]);

        var (page, reading, changed) = DeskUnderway.Compose(null, outline, []);
        Assert.Equal(["backpack", "rig"], reading.Order());
        Assert.Empty(changed);
        Assert.Equal(3, page.Regions.Sum(r => r.Cells.Count));
        Assert.All(page.Regions.SelectMany(r => r.Cells), c => Assert.Empty(c.Ids));

        // The rig read: its cells the reading's, no longer reading, changed (so its cells come in); the backpack's frames stay.
        var rig = Rig(default, new DeskCell(0, 0, 1, 2, [Water]));
        (page, reading, changed) = DeskUnderway.Compose(null, outline, [rig]);
        Assert.Equal(["backpack"], reading);
        Assert.Equal(["rig"], changed);
        Assert.Equal([Water], page.Region("rig")!.Cells.Single().Ids);
        Assert.Equal(2, page.Region("backpack")!.Cells.Count(c => c.Ids.Count == 0));
        // No region steps back while the page is read: the page's time is the reading's own, every region of it.
        Assert.All(page.Regions, r => Assert.Equal(Now, r.ReadAt == default ? Now : r.ReadAt));
    }

    [Fact]
    public void Over_a_page_an_item_new_to_it_stands_as_its_outline_the_rest_as_it_was_and_an_unchanged_region_moves_nothing()
    {
        var before = new DeskPage(Before, [Rig(Before, new DeskCell(0, 0, 1, 2, [Water])), Backpack(Before, new DeskCell(0, 0, 1, 2, [Water]))]);
        // The screenshot shows the backpack with a GPU more at 4,0 (2 by 1) and the rig as it was.
        var outline = new DeskPage(Now, [Rig(default, Frame(0, 0, 1, 2)), Backpack(default, Frame(0, 0, 1, 2), Frame(3, 0, 2, 1))]);

        var (page, reading, changed) = DeskUnderway.Compose(before, outline, []);
        Assert.Equal(["backpack", "rig"], reading.Order());
        var backpack = page.Region("backpack")!;
        Assert.Equal([Water], backpack.Cells.Single(c => c.I == 0).Ids);
        Assert.Empty(backpack.Cells.Single(c => c.I == 3).Ids);
        // Where the page has an item, its frame adds nothing.
        Assert.Single(page.Region("rig")!.Cells);
        // The page's time stays the one before the reading: nothing steps back yet.
        Assert.Equal(Before, page.ReadAt);

        // The rig read, unchanged: its word goes, nothing comes in.
        (page, reading, changed) = DeskUnderway.Compose(before, outline, [Rig(default, new DeskCell(0, 0, 1, 2, [Water]))]);
        Assert.Equal(["backpack"], reading);
        Assert.Empty(changed);
        Assert.Equal(Before, page.ReadAt);

        // The backpack read with the GPU: changed, its frame gone into the item.
        (page, reading, changed) = DeskUnderway.Compose(before, outline,
            [Rig(default, new DeskCell(0, 0, 1, 2, [Water])), Backpack(default, new DeskCell(0, 0, 1, 2, [Water]), new DeskCell(3, 0, 2, 1, [Gpu]))]);
        Assert.Empty(reading);
        Assert.Equal(["backpack"], changed);
        Assert.Equal([Gpu], page.Region("backpack")!.Cells.Single(c => c.I == 3).Ids);
    }

    // A second container of one name (build ruling, 2026-12-22): once it is read, it comes in beside the first, whose items
    // stay.
    [Fact]
    public void A_second_container_of_one_name_comes_in_beside_the_first()
    {
        DeskRegion Keys(DateTimeOffset at, string item) => new("window:keys", DeskRegionKind.ContainerWindow, 4, 2,
            Enumerable.Range(0, 4).Select(n => new DeskCell(n, 0, 1, 1, item.Length == 0 ? [] : [$"{item}{n}"])).ToList()) { Title = "Keys", TitleIds = ["case"], ReadAt = at };
        var before = new DeskPage(Before, [Keys(Before, "red")]);
        var (page, reading, changed) = DeskUnderway.Compose(before, new DeskPage(Now, [Keys(default, "")]), [Keys(default, "blue")]);
        Assert.Empty(reading);
        Assert.Equal(["window:keys#2"], changed);
        Assert.Equal("red0", page.Region("window:keys")!.Cells[0].ItemId);
        Assert.Equal("blue0", page.Region("window:keys#2")!.Cells[0].ItemId);
    }

    [Fact]
    public void Another_container_in_a_regions_place_stands_as_its_own_outline()
    {
        var before = new DeskPage(Before, [Backpack(Before, new DeskCell(0, 0, 1, 2, [Water]))]);
        var other = new DeskRegion("backpack", DeskRegionKind.Backpack, 3, 3, [Frame(0, 0), Frame(1, 1, 2, 2)]) { Parts = [new DeskRect(0, 0, 3, 3)] };
        var (page, _, _) = DeskUnderway.Compose(before, new DeskPage(Now, [other]), []);
        var backpack = page.Region("backpack")!;
        Assert.Equal((3, 3), (backpack.Cols, backpack.Rows));
        Assert.Equal(2, backpack.Cells.Count);
        Assert.All(backpack.Cells, c => Assert.Empty(c.Ids));
    }
}
