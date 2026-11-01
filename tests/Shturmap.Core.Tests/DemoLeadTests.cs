using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>
/// When the website demo begins (docs/DESIGN.md §8, the website's hero clip; the re-recording of 2026-11-01 opened on the
/// end of the extract list's roll call, its cue across the map and the floor picker away): once the roll call its first
/// screenshot brought is over, with a margin before the clip's first frame. Made-up times through the rule, not a
/// recording.
/// </summary>
public class DemoLeadTests
{
    private static TimeSpan S(double seconds) => TimeSpan.FromSeconds(seconds);

    // As the roll call's are today: the first icon off at 1.6 s, one every 0.4 s, 1.5 s in flight, the title 1.5 s after
    // the last landing and its 0.6 s fade, a lit extract's ring 2.1 s from its landing.
    private static readonly DemoLead.RollCallTimes Times = new(S(1.6), S(0.4), S(1.5), S(1.5), S(0.6), S(2.1));

    [Fact]
    public void A_roll_call_of_six_runs_from_its_cue_to_its_last_ring()
    {
        // The last of six off at 1.6 + 5 × 0.4 = 3.6 s, landed at 5.1 s; the title fades out from 6.6 s to 7.2 s, as the
        // last ring ends.
        Assert.Equal(S(7.2), DemoLead.RollCallRun(6, Times));
    }

    [Fact]
    public void The_demo_begins_after_the_roll_call_of_six_with_the_margin_before_the_clips_first_frame()
    {
        var run = DemoLead.RollCallRun(6, Times);
        var lead = DemoLead.Lead(6, Times);
        Assert.True(lead >= run + DemoLead.Margin);
        // The clip's first frame lies before the demo's first step: it, too, keeps the margin after the roll call's end.
        Assert.True(lead - DemoLead.ClipLeadIn >= run + DemoLead.Margin);
        Assert.Equal(S(8.8), lead);
    }

    [Fact]
    public void The_margin_is_about_a_second()
    {
        Assert.InRange(DemoLead.Margin, S(0.8), S(1.5));
        Assert.Equal(S(0.6), DemoLead.ClipLeadIn);
    }

    [Fact]
    public void The_fixed_six_seconds_it_had_fell_inside_the_roll_call_of_six() =>
        Assert.True(S(6) < DemoLead.RollCallRun(6, Times));

    [Fact]
    public void Each_of_the_roll_calls_times_moves_its_end()
    {
        var run = DemoLead.RollCallRun(6, Times);
        Assert.Equal(run + S(0.5), DemoLead.RollCallRun(6, Times with { FirstLiftOff = S(2.1) }));
        Assert.Equal(run + S(0.5), DemoLead.RollCallRun(6, Times with { Turn = S(0.5) }));
        Assert.Equal(run + S(0.5), DemoLead.RollCallRun(6, Times with { Flight = S(2.0) }));
        Assert.Equal(run + S(0.5), DemoLead.RollCallRun(6, Times with { TitleStays = S(2.0) }));
        Assert.Equal(run + S(0.4), DemoLead.RollCallRun(6, Times with { FadeOut = S(1.0) }));
    }

    [Fact]
    public void A_ring_that_outlasts_the_cue_sets_the_end()
    {
        // The last landing at 5.1 s; a ring of 3 s ends after the cue's fade (5.1 + 2.1).
        Assert.Equal(S(8.1), DemoLead.RollCallRun(6, Times with { Ring = S(3) }));
        // One shorter than the cue's hold and fade changes nothing.
        Assert.Equal(S(7.2), DemoLead.RollCallRun(6, Times with { Ring = S(1.1) }));
    }

    [Fact]
    public void More_rows_run_longer()
    {
        Assert.Equal(S(5.2), DemoLead.RollCallRun(1, Times));
        Assert.True(DemoLead.RollCallRun(12, Times) > DemoLead.RollCallRun(6, Times));
        Assert.Equal(DemoLead.RollCallRun(6, Times) + S(2.4), DemoLead.RollCallRun(12, Times));
    }

    [Fact]
    public void Without_rows_there_is_no_roll_call_to_wait_for()
    {
        Assert.Equal(TimeSpan.Zero, DemoLead.RollCallRun(0, Times));
        Assert.Equal(DemoLead.Margin + DemoLead.ClipLeadIn, DemoLead.Lead(0, Times));
    }

    [Fact]
    public void Without_a_list_called_it_begins_no_sooner_than_it_did()
    {
        // A PC with no text recognition for the game's language reads no list: the demo begins after the wait, as it began
        // after 6 s until 2026-11-01, and never waits longer than the script's recording allows.
        Assert.Equal(S(6), DemoLead.ListWait);
    }
}
