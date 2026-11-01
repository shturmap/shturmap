using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.Core.Tests;

// Halloween's figures answer the pointer between raids (owner, 2026-11-01; from a panel: the spider A, "Startled", the
// graveyard A, "Candle and hand", the hand cursor, held still with the tour open, a mouse-over answered every time;
// docs/DESIGN.md §4, "Halloween", *The reactions*).
public class DecoReactionsTests
{
    [Fact]
    public void The_figures_answer_between_raids_only_with_the_effects_on_outside_a_picture_the_tour_closed_and_the_desk_down()
    {
        Assert.True(DecoReactions.MayAnswer(RaidPhase.Menu, effects: true, stills: false, tour: false, desk: false));
        Assert.False(DecoReactions.MayAnswer(RaidPhase.Loading, effects: true, stills: false, tour: false, desk: false));
        Assert.False(DecoReactions.MayAnswer(RaidPhase.InRaid, effects: true, stills: false, tour: false, desk: false));
        Assert.False(DecoReactions.MayAnswer(RaidPhase.Menu, effects: false, stills: false, tour: false, desk: false));
        Assert.False(DecoReactions.MayAnswer(RaidPhase.Menu, effects: true, stills: true, tour: false, desk: false));
        // The owner's Q2: with the tour open they hold still (the sway, the candle and the fog go on there).
        Assert.False(DecoReactions.MayAnswer(RaidPhase.Menu, effects: true, stills: false, tour: true, desk: false));
        Assert.False(DecoReactions.MayAnswer(RaidPhase.Menu, effects: true, stills: false, tour: false, desk: true));
    }

    [Theory]
    [InlineData(DecoTouch.Hover, null, true)]
    [InlineData(DecoTouch.Click, null, true)]
    // You come over everything you click: a click takes over a mouse-over's reaction.
    [InlineData(DecoTouch.Click, DecoTouch.Hover, true)]
    [InlineData(DecoTouch.Hover, DecoTouch.Hover, false)]
    [InlineData(DecoTouch.Hover, DecoTouch.Click, false)]
    [InlineData(DecoTouch.Click, DecoTouch.Click, false)]
    public void One_reaction_at_a_time_but_a_click_takes_over_a_mouse_overs(DecoTouch touch, DecoTouch? running, bool starts) =>
        Assert.Equal(starts, DecoReactions.Starts(touch, running));

    [Fact]
    public void No_rest_after_a_reaction_a_pointer_passing_over_again_starts_it_again() =>
        // The owner's Q3, every time: the rule knows no time since the last one, only whether one still runs.
        Assert.True(DecoReactions.Starts(DecoTouch.Hover, running: null));

    [Theory]
    [InlineData(DecoFigure.Spider, DecoTouch.Hover, DecoReaction.Startle)]
    [InlineData(DecoFigure.Spider, DecoTouch.Click, DecoReaction.Drop)]
    [InlineData(DecoFigure.Stone, DecoTouch.Hover, DecoReaction.Wobble)]
    [InlineData(DecoFigure.Cross, DecoTouch.Hover, DecoReaction.Wobble)]
    [InlineData(DecoFigure.Stone, DecoTouch.Click, DecoReaction.Hand)]
    [InlineData(DecoFigure.Cross, DecoTouch.Click, DecoReaction.Hand)]
    [InlineData(DecoFigure.Pumpkin, DecoTouch.Hover, DecoReaction.Flare)]
    [InlineData(DecoFigure.Pumpkin, DecoTouch.Click, DecoReaction.Puff)]
    public void Each_figure_answers_each_touch_its_own_way(DecoFigure figure, DecoTouch touch, DecoReaction reaction) =>
        Assert.Equal(reaction, DecoReactions.Of(figure, touch));

    [Theory]
    [InlineData(DecoReaction.Startle, 3.25)] // the flinch's 0.3 s and about 3 s of wider sway, back to the usual one
    [InlineData(DecoReaction.Drop, 3.05)] // down in 0.35 s, two bounces, a moment, the climb over 2 s
    [InlineData(DecoReaction.Wobble, 0.6)]
    [InlineData(DecoReaction.Hand, 1.6)]
    [InlineData(DecoReaction.Flare, 1.4)]
    [InlineData(DecoReaction.Puff, 2.6)]
    public void Each_reaction_runs_its_panels_length(DecoReaction reaction, double seconds) =>
        Assert.Equal(seconds, DecoReactions.Length(reaction).TotalSeconds, 6);

    [Fact]
    public void The_spider_flinches_8_up_and_sways_8_either_way_wider_than_its_usual_5()
    {
        Assert.Equal(8, DecoReactions.FlinchUp);
        Assert.Equal(0.3, DecoReactions.FlinchFor.TotalSeconds, 6);
        Assert.Equal(8, DecoReactions.WideSway);
        Assert.True(DecoReactions.WideSway > HalloweenDeco.SwayAngle);
    }

    [Fact]
    public void The_click_drops_the_spider_as_far_as_its_trip_down_bounces_twice_and_climbs_back_in_2_s()
    {
        Assert.Equal(58, DecoReactions.DropBy);
        Assert.Equal(0.35, DecoReactions.DropIn.TotalSeconds, 6);
        Assert.Equal(2, DecoReactions.Bounces.Count);
        var last = DecoReactions.DropIn.TotalSeconds;
        foreach (var (up, top, down) in DecoReactions.Bounces)
        {
            Assert.True(up > 0 && up < DecoReactions.DropBy);
            Assert.True(last < top && top < down);
            last = down;
        }
        Assert.True(last <= DecoReactions.ClimbFrom.TotalSeconds);
        Assert.Equal(2, DecoReactions.ClimbIn.TotalSeconds, 6);
        // The trip's timer starts anew after the click's climb, and only after it.
        Assert.True(DecoReactions.TimesTheNextTrip(DecoReaction.Drop));
        Assert.All(Enum.GetValues<DecoReaction>().Where(r => r != DecoReaction.Drop), r => Assert.False(DecoReactions.TimesTheNextTrip(r)));
    }

    [Fact]
    public void The_graveyard_answers_with_its_two_crosses_and_two_tombstones_on_the_left_a_tombstone_a_cross_and_the_pumpkin_on_the_right()
    {
        var left = DecoReactions.Graves.Where(f => f.LeftPart).Select(f => f.Figure).ToList();
        var right = DecoReactions.Graves.Where(f => !f.LeftPart).Select(f => f.Figure).ToList();
        Assert.Equal([DecoFigure.Cross, DecoFigure.Stone, DecoFigure.Stone, DecoFigure.Cross], left);
        Assert.Equal([DecoFigure.Pumpkin, DecoFigure.Stone, DecoFigure.Cross], right);
        // From left to right, the left part's before the right part's, which starts 330 DIP in.
        Assert.Equal(DecoReactions.Graves.OrderBy(f => f.FootX), DecoReactions.Graves);
        Assert.All(DecoReactions.Graves.Where(f => !f.LeftPart), f => Assert.True(f.FootX >= HalloweenDeco.GraveyardWhole - HalloweenDeco.GraveyardPart));
        Assert.All(DecoReactions.Graves.Where(f => f.LeftPart), f => Assert.True(f.FootX < HalloweenDeco.GraveyardWhole - HalloweenDeco.GraveyardPart));
        Assert.DoesNotContain(DecoReactions.Graves, f => f.Figure == DecoFigure.Spider);
    }

    [Fact]
    public void Each_figure_answers_on_itself()
    {
        foreach (var figure in DecoReactions.Graves)
        {
            var top = figure.Boxes.Count > 0 ? figure.Boxes.Min(b => b.Top) : figure.FootY;
            Assert.Same(figure, DecoReactions.At(figure.FootX, (top + figure.FootY) / 2, GraveyardFit.Whole));
        }
        // A tombstone's rounded top, a cross's arm and the pumpkin's stem, each with its small margin.
        Assert.Equal(DecoFigure.Stone, DecoReactions.At(134, 69, GraveyardFit.Whole)?.Figure);
        Assert.Equal(DecoFigure.Cross, DecoReactions.At(59, 72, GraveyardFit.Whole)?.Figure);
        Assert.Equal(DecoFigure.Pumpkin, DecoReactions.At(360, 86, GraveyardFit.Whole)?.Figure);
        Assert.True(DecoReactions.SpiderHit.Holds(0, 2.2, 0));
        Assert.True(DecoReactions.SpiderHit.Holds(12, 2.2, 0)); // its legs
        Assert.True(DecoReactions.SpiderHit.Holds(0, -6, 0)); // its head
    }

    // Only the figures: the map under the web, the thread, the mound, the glow, the fog and the tree keeps its hovers and
    // clicks (the panel's rule 2), and the left part's figures are gone with it.
    [Theory]
    [InlineData(300, 104)] // the mound between the crosses and the pumpkin
    [InlineData(420, 104)] // the right part's mound
    [InlineData(40, 106)] // the mound's left end
    [InlineData(650, 105)] // its right end
    [InlineData(625, 40)] // the bare tree's trunk
    [InlineData(612, 22)] // a branch
    [InlineData(376, 94.5)] // the pumpkin's glow, right of it
    [InlineData(360, 79)] // the glow, above its stem
    [InlineData(134, 60)] // the map just above a tombstone
    [InlineData(100, 20)] // the map above the graveyard
    [InlineData(500, 50)]
    public void Nothing_else_of_the_graveyard_answers(double x, double y) =>
        Assert.Null(DecoReactions.At(x, y, GraveyardFit.Whole));

    [Fact]
    public void The_fog_answers_nothing_in_front_of_the_stones_feet()
    {
        var (from, to) = HalloweenDeco.FogLane(GraveyardFit.Whole)!.Value;
        for (var x = from; x <= to; x += 2)
            Assert.Null(DecoReactions.At(x, 107, GraveyardFit.Whole));
    }

    [Fact]
    public void The_thread_above_the_spider_answers_nothing()
    {
        // In the spider's own place the thread runs straight up from its head's top (-6.8).
        Assert.False(DecoReactions.SpiderHit.Holds(0, -12, 0));
        Assert.False(DecoReactions.SpiderHit.Holds(0, -40, 0));
        Assert.Equal(26, 2 * DecoReactions.SpiderHit.Radius);
        Assert.Equal(22, 2 * DecoReactions.PumpkinHit.Radius);
    }

    [Fact]
    public void The_left_parts_figures_stand_with_the_whole_graveyard_alone()
    {
        Assert.Null(DecoReactions.At(134, 88, GraveyardFit.Part));
        Assert.Equal(DecoFigure.Stone, DecoReactions.At(134, 88, GraveyardFit.Whole)?.Figure);
        Assert.Equal(DecoFigure.Stone, DecoReactions.At(463, 90, GraveyardFit.Part)?.Figure);
        Assert.All(DecoReactions.Graves, f => Assert.False(DecoReactions.Stands(f, GraveyardFit.None)));
        Assert.Null(DecoReactions.At(463, 90, GraveyardFit.None));
    }

    // Nothing new covers the map beyond what the graveyard covers: every figure, its margin and its hand stay in the
    // graveyard's own place, 690 by 110.
    [Fact]
    public void Every_figure_its_margin_and_its_hand_stay_inside_the_graveyard()
    {
        foreach (var figure in DecoReactions.Graves)
        {
            foreach (var box in figure.Boxes)
                Assert.True(box.Left - figure.Margin >= 0 && box.Right + figure.Margin <= HalloweenDeco.GraveyardWhole
                    && box.Top - figure.Margin >= 0 && box.Bottom + figure.Margin <= 110);
            foreach (var round in figure.Rounds)
                Assert.True(round.X - round.Radius - figure.Margin >= 0 && round.Y + round.Radius + figure.Margin <= 110 && round.Y - round.Radius - figure.Margin >= 0);
            Assert.True(figure.FootY - DecoReactions.HandHeight >= 0);
        }
    }
}
