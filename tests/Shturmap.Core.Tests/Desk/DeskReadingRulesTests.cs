using Shturmap.App.Rules;
using Shturmap.Core.Desk;
using Shturmap.Core.Logs;

namespace Shturmap.Core.Tests.Desk;

// The stash desk while a screenshot is read (owner, 2026-11-04, decision page: D1 C + D; Rules.DeskReadingRules), on the
// made-up desk's readings staged as the developer script's "desk read" stages them.
public class DeskReadingRulesTests
{
    private static readonly DateTimeOffset At = DateTimeOffset.UnixEpoch;

    private static IReadOnlyList<string> Keys(DeskView view) => view.Sheet.Regions.Select(r => r.Region.Key).ToList();

    [Fact]
    public void Over_no_page_each_region_comes_in_as_it_is_read_and_at_the_end_none_again_but_the_totals_count_up()
    {
        var regions = DeskExample.Shown(1);
        Assert.True(regions >= 5);
        var cameIn = new HashSet<string>(StringComparer.Ordinal);
        // The outline: nothing comes in, every region reading, the head line its own words (no READING at its right end).
        var outline = DeskExample.Underway(1, null, 0, GameMode.Pve, 1, null, At);
        Assert.Empty(DeskReadingRules.Entering(Keys(outline), outline, newReading: true, endsReading: false, cameIn));
        Assert.Equal(regions, outline.Underway!.Reading.Count);
        Assert.False(outline.Underway.HadPage);
        Assert.False(DeskReadingRules.ReadingAtRight(outline, reading: true));
        // Every frame a cell of no item.
        Assert.All(outline.Sheet.Regions.SelectMany(r => r.Cells), c => Assert.Empty(c.Cell.Ids));

        for (var read = 1; read <= regions; read++)
        {
            var view = DeskExample.Underway(1, null, read, GameMode.Pve, 1, null, At);
            var entering = DeskReadingRules.Entering(Keys(view), view, newReading: false, endsReading: false, cameIn);
            // The one region just read, and only it.
            Assert.Single(entering);
            Assert.DoesNotContain(entering.Single(), view.Underway!.Reading);
            cameIn.UnionWith(entering);
        }

        // The page in hand at the end: a first reading, every region "changed", none of them comes in again.
        var done = DeskExample.View(1, GameMode.Pve, 1, null, At);
        Assert.Empty(DeskReadingRules.Entering(Keys(done), done, newReading: false, endsReading: true, cameIn));
        // Not at a reading's end, the page's rule as ever: a first reading's every region.
        Assert.Equal(Keys(done).Count, DeskReadingRules.Entering(Keys(done), done, newReading: true, endsReading: false, new HashSet<string>()).Count);
    }

    [Fact]
    public void Over_a_page_the_head_line_says_reading_at_its_right_and_an_unchanged_region_moves_nothing()
    {
        var before = DeskExample.View(1, GameMode.Pve, 1, null, At);
        // From the moment the file is seen, before the layout pass knows what it shows.
        Assert.True(DeskReadingRules.ReadingAtRight(before, reading: true));
        Assert.False(DeskReadingRules.ReadingAtRight(before, reading: false));

        // Reading 3 is reading 2's screenshot again: the backpack, unchanged.
        var page2 = DeskExample.View(2, GameMode.Pve, 2, null, At).Sheet.Page;
        var outline = DeskExample.Underway(3, page2, 0, GameMode.Pve, 3, null, At);
        Assert.True(outline.Underway!.HadPage);
        Assert.Equal(["backpack"], outline.Underway.Reading);
        Assert.True(DeskReadingRules.ReadingAtRight(outline, reading: true));
        // The page's items stand; no frame added where an item is.
        Assert.Equal(page2.Region("backpack")!.Cells.Count, outline.Sheet.Page.Region("backpack")!.Cells.Count);

        var read = DeskExample.Underway(3, page2, 1, GameMode.Pve, 3, null, At);
        Assert.Empty(read.Underway!.Reading);
        Assert.Empty(DeskReadingRules.Entering(Keys(read), read, newReading: false, endsReading: false, new HashSet<string>()));
    }

    // Release UI QA pass of 0.8.0, 2026-11-04: the same screenshot read again over the page (D) ended with every region
    // "changed" and the mode's first, as reading 1 over no page is, so the whole page went out and came back in over some
    // 3 s. At the end of a reading over a page, only what it changed over that page comes in, and only where it didn't
    // come in while it was read.
    [Fact]
    public void At_the_end_of_a_reading_over_a_page_what_it_left_unchanged_moves_nothing()
    {
        var page1 = DeskExample.View(1, GameMode.Pve, 1, null, At);
        var regions = DeskExample.Shown(1);

        // D: reading 1's screenshot again. While it is read nothing comes in; at its end nothing either.
        var cameIn = new HashSet<string>(StringComparer.Ordinal);
        for (var read = 0; read <= regions; read++)
        {
            var view = DeskExample.Underway(1, page1.Sheet.Page, read, GameMode.Pve, 2, null, At);
            Assert.Empty(view.Changed);
            cameIn.UnionWith(DeskReadingRules.Entering(Keys(view), view, newReading: read == 0, endsReading: false, cameIn));
        }
        Assert.Empty(cameIn);
        var again = DeskExample.Taken(DeskExample.View(1, GameMode.Pve, 2, null, At), 1, page1.Sheet.Page);
        Assert.False(again.First);
        Assert.Empty(again.Changed);
        Assert.Empty(DeskReadingRules.Entering(Keys(again), again, newReading: false, endsReading: true, cameIn));
        // Not even as a new reading the window hadn't seen under way.
        Assert.Empty(DeskReadingRules.Entering(Keys(again), again, newReading: true, endsReading: false, new HashSet<string>()));

        // Reading 2's screenshot over it: the backpack, a LEDX more, comes in as it is read and not again at the end.
        cameIn.Clear();
        var shown2 = DeskExample.Shown(2);
        for (var read = 0; read <= shown2; read++)
        {
            var view = DeskExample.Underway(2, page1.Sheet.Page, read, GameMode.Pve, 3, null, At);
            cameIn.UnionWith(DeskReadingRules.Entering(Keys(view), view, newReading: read == 0, endsReading: false, cameIn));
        }
        Assert.Equal(["backpack"], cameIn);
        var changed = DeskExample.Taken(DeskExample.View(2, GameMode.Pve, 3, null, At), 2, page1.Sheet.Page);
        Assert.False(changed.First);
        Assert.Equal(["backpack"], changed.Changed);
        Assert.Empty(DeskReadingRules.Entering(Keys(changed), changed, newReading: false, endsReading: true, cameIn));

        // C, over no page: the page as reading 1 brings it, every region the mode's first (they came in as they were read).
        var first = DeskExample.View(1, GameMode.Pve, 1, null, At);
        var taken = DeskExample.Taken(first, 1, null);
        Assert.Same(first, taken);
        Assert.True(taken.First);
    }

    [Fact]
    public void The_sweep_crosses_the_page_left_to_right_then_rests_past_its_edge()
    {
        const double width = 1600;
        Assert.True(DeskReadingRules.SweepAt(0, width) < 0);
        var mid = DeskReadingRules.SweepAt(1.0, width);
        Assert.InRange(mid, 0, width);
        Assert.True(DeskReadingRules.SweepAt(1.5, width) > mid);
        // Crossing a 1600-DIP page takes a couple of seconds: slow enough to read as a shimmer, not a flicker.
        var run = (width + 320) / DeskReadingRules.SweepSpeed;
        Assert.InRange(run, 2.0, 4.0);
        Assert.True(DeskReadingRules.SweepAt(run + 0.1, width) > width);
        // Then again from the left.
        Assert.True(DeskReadingRules.SweepAt(run + DeskReadingRules.SweepRest.TotalSeconds + 0.01, width) < 0);
        Assert.InRange(DeskReadingRules.SweepAlpha, 1, 25);
    }

    // UI QA pass of the reading feedback, 2026-11-04: an outline stood pixel for pixel as an empty slot. Its own look goes to
    // the cells of no item in the regions being read, and to no other cell.
    [Fact]
    public void An_outline_is_a_cell_of_no_item_in_a_region_being_read_and_looks_its_own()
    {
        // C: every frame of a region being read.
        var outline = DeskExample.Underway(1, null, 0, GameMode.Pve, 1, null, At);
        var reading = outline.Sheet.Regions.Where(r => outline.Underway!.Reading.Contains(r.Region.Key)).ToList();
        Assert.NotEmpty(reading);
        Assert.All(reading.SelectMany(r => r.Cells.Select(c => (r.Region, c))), x => Assert.True(DeskReadingRules.IsOutline(outline, x.Region, x.c)));

        // The page in hand: none.
        var page1 = DeskExample.View(1, GameMode.Pve, 1, null, At);
        Assert.All(page1.Sheet.Regions.SelectMany(r => r.Cells.Select(c => (r.Region, c))), x => Assert.False(DeskReadingRules.IsOutline(page1, x.Region, x.c)));

        // D: reading 2's screenshot over the page, its backpack with a LEDX more: the LEDX's new frame at 3,4 and the page's
        // frame read as nothing at 3,3 (the cells of no item, as the sweep takes them), never an item of the page.
        var d = DeskExample.Underway(2, page1.Sheet.Page, 0, GameMode.Pve, 2, null, At);
        var backpack = d.Sheet.Regions.Single(r => r.Region.Key == "backpack");
        var outlines = backpack.Cells.Where(c => DeskReadingRules.IsOutline(d, backpack.Region, c)).Select(c => (c.Cell.I, c.Cell.J)).Order().ToList();
        Assert.Equal([(3, 3), (3, 4)], outlines);
        Assert.All(backpack.Cells.Where(c => c.Cell.Ids.Count > 0), c => Assert.False(DeskReadingRules.IsOutline(d, backpack.Region, c)));
        // Another region, not being read: none.
        var stash = d.Sheet.Regions.First(r => !d.Underway!.Reading.Contains(r.Region.Key));
        Assert.All(stash.Cells, c => Assert.False(DeskReadingRules.IsOutline(d, stash.Region, c)));

        // Its look: the design system's tokens, neither the empty slot's (Cell in LineStrong), dashed nor amber.
        Assert.Equal("RaisedBrush", DeskReadingRules.OutlineFill);
        Assert.Equal("MutedBrush", DeskReadingRules.OutlineFrame);
    }

    // UI QA pass of the reading feedback, 2026-11-04: at 0.5 s the notice flashed (the desk's outline came 798 ms in and took
    // it about 0.3 s later; at the CLI's 550 ms it would have stood 50 ms).
    [Fact]
    public void The_reading_notice_waits_past_the_slowest_outline_and_once_up_stands_long_enough_to_read()
    {
        Assert.True(DeskReadingRules.NoticeAfter >= TimeSpan.FromMilliseconds(2 * 700));
        Assert.True(DeskReadingRules.NoticeStands >= TimeSpan.FromSeconds(1.5));
        Assert.Equal(DeskReadingRules.NoticeStands, DeskReadingRules.NoticeLeft(TimeSpan.Zero));
        Assert.Equal(DeskReadingRules.NoticeStands - TimeSpan.FromMilliseconds(300), DeskReadingRules.NoticeLeft(TimeSpan.FromMilliseconds(300)));
        Assert.Equal(TimeSpan.Zero, DeskReadingRules.NoticeLeft(DeskReadingRules.NoticeStands));
        Assert.Equal(TimeSpan.Zero, DeskReadingRules.NoticeLeft(TimeSpan.FromSeconds(10)));
    }
}
