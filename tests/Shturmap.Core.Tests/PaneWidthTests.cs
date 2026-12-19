using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

// The pinned quest's pane width (docs/QUESTVIEW.md §15, *The splitter*): 440 at first, 360 to min(720, room − 400).
public class PaneWidthTests
{
    [Theory]
    // Room right of the rail at window widths 1100, 1600 and 1920 (the rail 384 DIP).
    [InlineData(716, 360, 360)]
    [InlineData(1216, 440, 720)]
    [InlineData(1536, 440, 720)]
    public void The_most_leaves_the_middle_400_and_never_goes_under_the_least(double room, double first, double most)
    {
        Assert.Equal(first, PaneWidth.In(PaneWidth.First, room));
        Assert.Equal(most, PaneWidth.MostIn(room));
    }

    [Fact]
    public void A_kept_width_is_clamped_to_the_room_and_left_as_it_was()
    {
        var kept = 700.0;

        Assert.Equal(360, PaneWidth.In(kept, 716));
        Assert.Equal(700, PaneWidth.In(kept, 1216));
        Assert.Equal(720, PaneWidth.In(900, 1536));
        Assert.Equal(360, PaneWidth.In(200, 1536));
        // The clamp is applied, never stored: the kept width reads back as it was written.
        Assert.Equal(700, PaneWidth.Parse(PaneWidth.Format(kept)));
    }

    [Theory]
    [InlineData(null, 440)]
    [InlineData("", 440)]
    [InlineData("abc", 440)]
    [InlineData("-5", 440)]
    [InlineData("NaN", 440)]
    [InlineData("512", 512)]
    public void The_setting_reads_back_or_falls_back_to_the_first_width(string? text, double width) => Assert.Equal(width, PaneWidth.Parse(text));

    [Fact]
    public void Keys_step_by_16_and_reach_the_ends()
    {
        Assert.Equal(456, PaneWidth.ByKey(440, 1216, 0x25));
        Assert.Equal(424, PaneWidth.ByKey(440, 1216, 0x27));
        Assert.Equal(360, PaneWidth.ByKey(370, 1216, 0x27));
        Assert.Equal(720, PaneWidth.ByKey(716, 1216, 0x25));
        Assert.Equal(360, PaneWidth.ByKey(500, 1216, 0x24));
        Assert.Equal(720, PaneWidth.ByKey(500, 1216, 0x23));
        Assert.Null(PaneWidth.ByKey(500, 1216, 0x41));
    }

    [Fact]
    public void Dragging_right_narrows_the_pane_at_the_right()
    {
        Assert.Equal(400, PaneWidth.Dragged(440, 40, 1216));
        Assert.Equal(520, PaneWidth.Dragged(440, -80, 1216));
        Assert.Equal(720, PaneWidth.Dragged(440, -600, 1216));
        Assert.Equal(360, PaneWidth.Dragged(440, 600, 1216));
    }
}
