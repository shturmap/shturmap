using Shturmap.App.Rules;
using Shturmap.Core.Raid;

namespace Shturmap.Core.Tests;

public class HalloweenDecoTests
{
    [Fact]
    public void Things_move_only_between_raids_with_the_effects_on_and_not_in_a_picture()
    {
        Assert.True(HalloweenDeco.MayMove(RaidPhase.Menu, effects: true, stills: false));
        Assert.False(HalloweenDeco.MayMove(RaidPhase.Loading, effects: true, stills: false));
        Assert.False(HalloweenDeco.MayMove(RaidPhase.InRaid, effects: true, stills: false));
        Assert.False(HalloweenDeco.MayMove(RaidPhase.Menu, effects: false, stills: false));
        Assert.False(HalloweenDeco.MayMove(RaidPhase.Menu, effects: true, stills: true));
    }

    [Theory]
    [InlineData(0, 20)]
    [InlineData(0.5, 30)]
    [InlineData(0.999999, 40)]
    public void The_ghost_comes_once_every_20_to_40_minutes(double dice, int minutes) =>
        Assert.Equal(minutes, HalloweenDeco.GhostAfter(dice).TotalMinutes, 2);

    [Theory]
    [InlineData(0, 45)]
    [InlineData(0.5, 82.5)]
    [InlineData(0.999999, 120)]
    public void The_spider_goes_down_once_every_45_to_120_seconds(double dice, double seconds) =>
        Assert.Equal(seconds, HalloweenDeco.SpiderAfter(dice).TotalSeconds, 2);

    [Fact]
    public void The_fog_drifts_along_the_whole_mound_or_its_right_part_and_not_where_the_graveyard_is_gone()
    {
        Assert.Equal((40, 650), HalloweenDeco.FogLane(GraveyardFit.Whole));
        // On the right part's own mound, which starts 330 DIP in.
        var part = HalloweenDeco.FogLane(GraveyardFit.Part)!.Value;
        Assert.True(part.From >= HalloweenDeco.GraveyardWhole - HalloweenDeco.GraveyardPart);
        Assert.Equal(650, part.To);
        Assert.Null(HalloweenDeco.FogLane(GraveyardFit.None));
    }

    [Theory]
    [InlineData(610, 100.0 / 610)] // the whole mound: the wisp is wholly on it before it shows fully
    [InlineData(280, 100.0 / 280)] // the right part
    [InlineData(150, 0.45)] // a short lane still shows it a moment
    [InlineData(0, 0.45)]
    public void The_fog_fades_in_and_out_over_a_half_width_of_its_pass_at_most_45_percent(double lane, double fade) =>
        Assert.Equal(fade, HalloweenDeco.FogFade(lane), 6);

    [Fact]
    public void A_ghost_due_during_a_raid_waits_for_the_raids_end_and_its_cue()
    {
        var justOver = TimeSpan.FromSeconds(5);
        var after = HalloweenDeco.GhostAfterRaid;
        Assert.False(HalloweenDeco.GhostComes(mayMove: false, TimeSpan.FromHours(1)));
        Assert.False(HalloweenDeco.GhostComes(mayMove: true, justOver));
        Assert.True(HalloweenDeco.GhostComes(mayMove: true, after));
    }

    [Theory]
    [InlineData(821, 480)] // the panel's window
    [InlineData(860, 480)] // 1600×900
    [InlineData(520, 380)] // the smallest window: above the scale bar, the wiki link and the credit
    public void The_ghost_looks_out_about_480_down_and_higher_above_the_maps_foot(double height, double at) =>
        Assert.Equal(at, HalloweenDeco.GhostAt(height));

    [Theory]
    [InlineData(476, 94)] // a tall window: where the panel drew it
    [InlineData(216, 94)] // just enough for the tape's lower side above the floor list
    [InlineData(136, 54)] // a low window with six floors: nearer the corner
    public void The_tape_stands_94_from_the_corner_or_nearer_where_the_map_buttons_come_up(double controlsTop, double inset) =>
        Assert.Equal(inset, HalloweenDeco.TapeInset(controlsTop, width: 1200));

    [Fact]
    public void The_tape_goes_where_its_words_would_not_read() =>
        Assert.Null(HalloweenDeco.TapeInset(100, width: 1200));

    [Theory]
    [InlineData(500)] // the smallest window, 900×560: Lighthouse has no floor list, and its names lie in the corner
    [InlineData(639)]
    public void The_tape_goes_at_the_smallest_window_floor_list_or_none(double width) =>
        Assert.Null(HalloweenDeco.TapeInset(286, width));

    [Fact]
    public void The_tape_stays_at_a_larger_window() =>
        Assert.Equal(94, HalloweenDeco.TapeInset(286, width: 640));

    [Theory]
    [InlineData(RaidPhase.Menu, true)]
    [InlineData(RaidPhase.Loading, false)] // the raid's map is up and being read
    [InlineData(RaidPhase.InRaid, false)]
    public void The_tape_and_the_graveyard_stand_on_the_map_between_raids_only(RaidPhase phase, bool stand) =>
        Assert.Equal(stand, HalloweenDeco.StandOnTheMap(phase));

    [Theory]
    [InlineData(800, GraveyardFit.Whole)]
    [InlineData(690, GraveyardFit.Whole)]
    [InlineData(689, GraveyardFit.Part)]
    [InlineData(360, GraveyardFit.Part)]
    [InlineData(359, GraveyardFit.None)]
    [InlineData(-40, GraveyardFit.None)]
    public void The_graveyard_steps_back_then_hides_in_a_small_window(double room, GraveyardFit fit) =>
        Assert.Equal(fit, HalloweenDeco.Graveyard(room));

    [Fact]
    public void The_lantern_goes_before_the_lights_words()
    {
        const double lantern = 48;
        // Room for all the bar says and the lantern: it stands.
        Assert.True(StatusBarFit.Lantern(shown: true, room: 1248, needed: 1200, lantern));
        // Room for all the bar says, not for the lantern: it goes, and the words stay.
        Assert.False(StatusBarFit.Lantern(shown: true, room: 1247, needed: 1200, lantern));
        Assert.True(StatusBarFit.Words(shown: true, room: 1247, needed: 1200));
    }

    [Fact]
    public void The_lantern_comes_back_only_with_room_to_spare()
    {
        const double lantern = 48;
        Assert.False(StatusBarFit.Lantern(shown: false, room: 1248, needed: 1200, lantern));
        Assert.True(StatusBarFit.Lantern(shown: false, room: 1248 + StatusBarFit.Slack, needed: 1200, lantern));
    }
}
