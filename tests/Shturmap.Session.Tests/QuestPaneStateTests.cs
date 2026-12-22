namespace Shturmap.Session.Tests;

// The quest pane (docs/QUESTVIEW.md §8, §15): open until the player closes it, one choice for Plan, Quests and raids, kept over a
// restart; and which quest it shows out of a raid. Every id is made up.
public class QuestPaneStateTests
{
    [Fact]
    public void The_first_start_has_the_pane_open_and_nothing_chosen()
    {
        var pane = new QuestPaneState();
        Assert.True(pane.Open);
        Assert.Null(pane.Chosen);
        // Nothing marked: it stays open with nothing to show.
        Assert.False(pane.Offer([]));
        Assert.Equal((true, (string?)null), (pane.Open, pane.Chosen));
    }

    [Fact]
    public void In_Plan_it_shows_the_first_marked_quest_and_keeps_it()
    {
        var pane = new QuestPaneState();
        Assert.True(pane.Offer(["salt", "lamps"]));
        Assert.Equal("salt", pane.Chosen);
        // Its mark taken off, or another map's marks: it stays.
        Assert.False(pane.Offer(["lamps"]));
        Assert.Equal("salt", pane.Chosen);
    }

    [Fact]
    public void Closed_it_stays_closed_until_the_player_opens_it()
    {
        var pane = new QuestPaneState();
        pane.Choose("dock");
        pane.Close();
        Assert.Equal((false, (string?)null), (pane.Open, pane.Chosen));
        // Each snapshot looks the chosen quest up again and offers the marks.
        pane.Choose(null);
        Assert.False(pane.Offer(["salt"]));
        Assert.False(pane.Open);
        pane.Reopen(_ => true);
        Assert.Equal((true, "dock"), (pane.Open, pane.Chosen));
    }

    // A start of the app on the same settings.
    private static QuestPaneState Start(Dictionary<string, string> settings) =>
        new(key => settings.GetValueOrDefault(key), (key, value) => settings[key] = value);

    private static RaidPaneFacts Raid(QuestPaneState pane, bool scav = false, bool located = false) =>
        new(Running: !scav, pane.Open, located, MarkedHere: null, Marked: "salt");

    [Fact]
    public void Closed_or_opened_it_is_so_after_a_restart()
    {
        var settings = new Dictionary<string, string>();
        var pane = Start(settings);
        Assert.True(pane.Open);
        // Nothing is stored until the player decides.
        Assert.Empty(settings);
        pane.Choose("dock");
        pane.Close();
        pane = Start(settings);
        Assert.Equal((false, (string?)null), (pane.Open, pane.Chosen));
        Assert.False(pane.Offer(["salt"]));
        pane.Reopen(_ => true);
        Assert.True(Start(settings).Open);
        // Showing a quest counts as opening it.
        pane.Close();
        pane.Choose("dock");
        Assert.True(Start(settings).Open);
    }

    [Fact]
    public void Closed_in_Plan_it_is_closed_while_a_raid_loads_and_in_it()
    {
        var pane = Start(new());
        var raid = new RaidDetails();
        Assert.Equal((true, "salt"), (raid.View(Raid(pane)).Up, raid.View(Raid(pane)).Quest));
        pane.Close();
        foreach (var located in new[] { false, true })
            Assert.Equal((false, true), (raid.View(Raid(pane, located: located)).Up, raid.View(Raid(pane, located: located)).Offered));
        raid.End();
        Assert.False(raid.View(Raid(pane)).Up);
    }

    [Fact]
    public void Opened_in_a_raid_it_is_open_in_Plan_with_the_quest_shown_before()
    {
        var settings = new Dictionary<string, string>();
        var pane = Start(settings);
        pane.Choose("dock");
        pane.Close();
        var raid = new RaidDetails();
        raid.Show("lamps");
        pane.Reopen(_ => true);
        Assert.Equal((true, "lamps"), (raid.View(Raid(pane, located: true)).Up, raid.View(Raid(pane, located: true)).Quest));
        raid.End();
        Assert.Equal((true, "dock"), (pane.Open, pane.Chosen));
        Assert.True(Start(settings).Open);
    }

    [Fact]
    public void A_Scavs_raid_between_changes_nothing()
    {
        foreach (var close in new[] { false, true })
        {
            var settings = new Dictionary<string, string>();
            var pane = Start(settings);
            pane.Choose("dock");
            if (close)
                pane.Close();
            var raid = new RaidDetails();
            Assert.Equal((false, false), (raid.View(Raid(pane, scav: true)).Up, raid.View(Raid(pane, scav: true)).Offered));
            raid.End();
            Assert.Equal((!close, close ? null : "dock"), (pane.Open, pane.Chosen));
            Assert.Equal(!close, raid.View(Raid(pane)).Up);
            Assert.Equal(!close, Start(settings).Open);
        }
    }

    [Fact]
    public void A_quest_shown_opens_a_closed_pane()
    {
        var pane = new QuestPaneState();
        pane.Close();
        pane.Choose("lamps");
        Assert.Equal((true, "lamps"), (pane.Open, pane.Chosen));
    }

    [Fact]
    public void Opened_with_nothing_shown_before_it_is_empty_and_in_Plan_takes_the_first_mark()
    {
        var pane = new QuestPaneState();
        pane.Close();
        pane.Reopen(_ => true);
        Assert.Equal((true, (string?)null), (pane.Open, pane.Chosen));
        Assert.True(pane.Offer(["salt"]));
        Assert.Equal("salt", pane.Chosen);
    }

    [Fact]
    public void Closed_while_empty_it_still_remembers_the_quest_before()
    {
        var pane = new QuestPaneState();
        pane.Choose("dock");
        pane.Close();
        pane.Reopen(_ => false);
        Assert.Equal((true, (string?)null), (pane.Open, pane.Chosen));
        pane.Close();
        pane.Reopen(_ => true);
        Assert.Equal("dock", pane.Chosen);
    }

    [Fact]
    public void Another_mode_or_a_quest_the_data_dropped_leaves_the_pane_open_or_closed_as_it_was()
    {
        var pane = new QuestPaneState();
        pane.Choose("dock");
        pane.Choose(null);
        Assert.True(pane.Open);
        pane.Choose("dock");
        pane.Forget();
        Assert.Equal((true, (string?)null), (pane.Open, pane.Chosen));
        pane.Choose("dock");
        pane.Close();
        pane.Forget();
        Assert.False(pane.Open);
        pane.Reopen(_ => true);
        Assert.Null(pane.Chosen);
    }
}
