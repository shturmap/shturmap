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
}
