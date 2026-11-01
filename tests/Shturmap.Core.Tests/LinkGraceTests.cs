using Shturmap.App.Rules;

namespace Shturmap.Core.Tests;

/// <summary>
/// The linked highlight's wait for a lost focus (docs/DESIGN.md §4, "Design system", *Motion*, and "Quest cards"; owner,
/// 2026-11-01: "When you move the mouse between the objectives, since the mouse briefly goes over through this only a few
/// pixels high "border", the highlight gets briefly interrupted, making the view seem so "flicker""): a leave into the one
/// around it or into nothing waits, a row entered lights at once and ends the wait.
/// </summary>
public class LinkGraceTests
{
    [Fact]
    public void A_leave_while_something_is_lit_waits() =>
        Assert.True(LinkGrace.Waits(entered: false, lit: true));

    [Fact]
    public void A_row_entered_lights_at_once()
    {
        // The next objective's row, across the gap: at once, whether the last one's light still waits or not.
        Assert.False(LinkGrace.Waits(entered: true, lit: true));
        Assert.False(LinkGrace.Waits(entered: true, lit: false));
    }

    [Fact]
    public void With_nothing_lit_there_is_nothing_to_keep() =>
        Assert.False(LinkGrace.Waits(entered: false, lit: false));

    [Fact]
    public void The_wait_is_the_quarter_second_the_map_always_took() =>
        Assert.Equal(TimeSpan.FromSeconds(0.25), LinkGrace.Wait);

    [Fact]
    public void A_rest_the_study_log_counts_outlasts_the_wait()
    {
        // The hover line names what is lit as the pointer leaves: had the wait been longer than a counted rest, a rest on
        // the card's body would be logged as the row left before it, once more.
        Assert.True(LinkGrace.Wait < LinkGrace.Rested);
        Assert.Equal(TimeSpan.FromSeconds(0.4), LinkGrace.Rested);
    }
}
