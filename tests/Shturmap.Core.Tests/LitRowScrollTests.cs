using Shturmap.App.Rules;
using static Shturmap.App.Rules.LitRowScroll;

namespace Shturmap.Core.Tests;

/// <summary>
/// A list scrolls just as far as it must to show the row the pointer on the map lights (docs/DESIGN.md §4, "Quest cards";
/// owner, 2026-11-01: "Sometimes when there are too many tasks to fit on the screen (like the 'is this a reference') it
/// should scroll to the corresponding entry that corresponds to position that is currently a mouse-over"): a row in view
/// moves nothing, one above comes to the top and one below to the foot with a margin, a row taller than the view shows its
/// top, a line brings its block's head along where both fit, and of several lit rows the nearest wins.
/// </summary>
public class LitRowScrollTests
{
    // Is This a Reference?'s card at the smallest window: 505 DIP tall at most (CardPlace.MaxHeight), its 27 objectives
    // some 2,000 DIP of content, so about 1,500 to scroll; a row is some 70 DIP.
    private const double View = 505;
    private const double Scrollable = 1500;

    private static Row Line(double top, double bottom) => new(new Span(top, bottom));

    [Theory]
    [InlineData(0, 100, 170)]
    [InlineData(0, 435, 505)]
    [InlineData(600, 600, 670)]
    [InlineData(600, 1035, 1105)]
    public void A_row_in_view_moves_nothing(double offset, double top, double bottom) =>
        Assert.Null(Offset(offset, View, Scrollable, [Line(top, bottom)]));

    [Fact]
    public void A_row_below_the_view_comes_to_its_foot_with_the_margin()
    {
        // The 20th objective's row, far below an unscrolled card.
        var to = Offset(0, View, Scrollable, [Line(1400, 1470)]);
        Assert.Equal(1470 + Margin - View, to);
        // Half in view at the foot: up just as far.
        Assert.Equal(560 + Margin - View, Offset(0, View, Scrollable, [Line(480, 560)]));
    }

    [Fact]
    public void A_row_above_the_view_comes_to_its_top_with_the_margin()
    {
        Assert.Equal(160 - Margin, Offset(900, View, Scrollable, [Line(160, 230)]));
        // Half in view at the top.
        Assert.Equal(860 - Margin, Offset(900, View, Scrollable, [Line(860, 930)]));
    }

    [Fact]
    public void Never_past_either_end()
    {
        // The first row: to the very top, not 12 above it.
        Assert.Equal(0, Offset(400, View, Scrollable, [Line(4, 74)]));
        // The last row: to the very end.
        Assert.Equal(Scrollable, Offset(0, View, Scrollable, [Line(1940, 2005)]));
    }

    [Fact]
    public void A_row_taller_than_the_view_shows_its_top_and_one_filling_it_stays()
    {
        Assert.Equal(1000 - Margin, Offset(0, View, Scrollable, [Line(1000, 1600)]));
        Assert.Equal(1000 - Margin, Offset(1400, View, Scrollable, [Line(1000, 1600)]));
        Assert.Null(Offset(1050, View, Scrollable, [Line(1000, 1600)]));
    }

    [Fact]
    public void A_list_that_doesnt_scroll_or_has_no_lit_row_stays()
    {
        Assert.Null(Offset(0, View, 0, [Line(1400, 1470)]));
        Assert.Null(Offset(0, 0, Scrollable, [Line(1400, 1470)]));
        Assert.Null(Offset(300, View, Scrollable, []));
    }

    // The raid card at the smallest window: a quest's block from 900, its name's line 30 DIP, the objective's line pointed
    // at from 1010 to 1050.
    [Fact]
    public void A_line_brings_its_blocks_head_along_where_both_fit()
    {
        var row = new Row(new Span(1010, 1050), new Span(900, 1200));
        // From above: the line at the foot, the block's head in view above it.
        Assert.Equal(1050 + Margin - View, Offset(0, View, Scrollable, [row]));
        // From below: the block's head at the top, not the line.
        Assert.Equal(900 - Margin, Offset(1300, View, Scrollable, [row]));
        // The line in view and the head not: nothing moves.
        Assert.Null(Offset(950, View, Scrollable, [row]));
        // Too far apart for both: the line alone.
        var far = new Row(new Span(1600, 1640), new Span(900, 1700));
        Assert.Equal(1640 + Margin - View, Offset(0, View, Scrollable, [far]));
        Assert.Equal(1600 - Margin, Offset(1700, View, 3000, [far]));
    }

    [Fact]
    public void Of_several_lit_rows_the_nearest_is_shown_and_one_in_view_keeps_the_list_still()
    {
        // A key's two BRING rows, one far above the view and one just below it: the one below.
        Assert.Equal(870 + Margin - View, Offset(300, View, Scrollable, [Line(100, 150), Line(820, 870)]));
        // Just above and far below: the one above.
        Assert.Equal(250 - Margin, Offset(300, View, Scrollable, [Line(250, 290), Line(1400, 1450)]));
        Assert.Null(Offset(300, View, Scrollable, [Line(100, 150), Line(500, 560)]));
    }
}
