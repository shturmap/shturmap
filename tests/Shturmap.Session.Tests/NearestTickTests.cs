namespace Shturmap.Session.Tests;

// The shortcut that ticks the nearest objective (docs/QUESTVIEW.md §17): tick, undo within its window, and what changed in
// between. The ids are made up; the clock is the test's.
public class NearestTickTests
{
    private sealed class Clock : TimeProvider
    {
        private long _now;

        public void Pass(double seconds) => _now += TimeSpan.FromSeconds(seconds).Ticks;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp() => _now;
    }

    private readonly Clock _clock = new();
    private readonly HashSet<string> _ticks = [];
    private readonly NearestTick _keys;

    public NearestTickTests() => _keys = new NearestTick(_clock);

    // A press, done as the app does it.
    private string Press(string? next)
    {
        if (_keys.Press(next, _ticks.Contains) is not { } act)
            return "nothing";
        Assert.True(act.Undo ? _ticks.Remove(act.ObjectiveId) : _ticks.Add(act.ObjectiveId));
        return (act.Undo ? "undo " : "tick ") + act.ObjectiveId;
    }

    [Fact]
    public void A_press_ticks_what_next_names_and_again_in_time_takes_it_off()
    {
        Assert.Equal("tick a", Press("a"));
        _clock.Pass(5);
        // NEXT has moved on to b: the press still means a.
        Assert.Equal("undo a", Press("b"));
        Assert.Empty(_ticks);
    }

    [Fact]
    public void Too_late_to_undo_it_ticks_the_one_now_nearest()
    {
        Assert.Equal("tick a", Press("a"));
        _clock.Pass(5.1);
        Assert.Equal("tick b", Press("b"));
        Assert.Equal(["a", "b"], _ticks.Order());
        // The undo is the last tick's, not the first one's.
        Assert.Equal("undo b", Press("c"));
    }

    [Fact]
    public void Repeated_presses_tick_undo_and_tick_again()
    {
        Assert.Equal(["tick a", "undo a", "tick a", "undo a"], Enumerable.Range(0, 4).Select(_ => Press("a")));
    }

    [Fact]
    public void A_tick_gone_in_between_is_not_undone_and_nothing_else_is_ticked()
    {
        Assert.Equal("tick a", Press("a"));
        // The log completed a's quest, which takes its ticks.
        _ticks.Clear();
        Assert.Equal("nothing", Press("b"));
        Assert.Equal("tick b", Press("b"));
    }

    [Fact]
    public void A_raid_that_ended_leaves_nothing_to_undo()
    {
        Assert.Equal("tick a", Press("a"));
        _keys.End();
        Assert.Equal("nothing", Press(null));
        Assert.Equal("tick b", Press("b"));
    }

    [Fact]
    public void Without_next_or_with_it_ticked_already_nothing_happens()
    {
        Assert.Equal("nothing", Press(null));
        _ticks.Add("a");
        Assert.Equal("nothing", Press("a"));
        // The last one left, ticked: NEXT names nothing, the undo still works.
        _clock.Pass(60);
        Assert.Equal("tick b", Press("b"));
        Assert.Equal("undo b", Press(null));
    }
}
