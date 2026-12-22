using Shturmap.Core.Logs;

namespace Shturmap.Session.Tests;

// The tabs at the top of the quest pane (docs/QUESTVIEW.md §15, *The tabs*; owner, 2026-12-22).
public class QuestTabsTests
{
    private static readonly KeyValuePair<string, int>[] Marks = [new("salt", 0), new("tide", 2), new("lamps", 1)];

    [Fact]
    public void Each_marked_quest_has_its_tab_in_marking_order_with_its_colour()
    {
        Assert.Equal([new QuestTab("salt", 0, false), new QuestTab("tide", 2, true), new QuestTab("lamps", 1, false)],
            QuestTabs.Of(Marks, "tide", done: false));
    }

    [Fact]
    public void A_shown_quest_without_a_mark_stands_last_and_goes_with_the_next()
    {
        Assert.Equal(new QuestTab("dock", null, true, QuestTabWord.NotMarked), QuestTabs.Of(Marks, "dock", done: false)[^1]);
        Assert.Equal(["salt", "tide", "lamps", "dock"], QuestTabs.Of(Marks, "dock", done: false).Select(t => t.QuestId));
        Assert.Equal(["salt", "tide", "lamps"], QuestTabs.Of(Marks, "salt", done: false).Select(t => t.QuestId));
        Assert.Equal([new QuestTab("dock", null, true, QuestTabWord.NotMarked)], QuestTabs.Of([], "dock", done: false));
    }

    [Fact]
    public void A_finished_quest_says_done()
    {
        Assert.Equal(QuestTabWord.Done, QuestTabs.Of(Marks, "dock", done: true)[^1].Word);
        Assert.All(QuestTabs.Of(Marks, "salt", done: true), t => Assert.Equal(QuestTabWord.None, t.Word));
    }

    [Fact]
    public void The_quest_view_has_no_tabs_and_nothing_shown_no_tab_of_its_own()
    {
        Assert.Empty(QuestTabs.Of(Marks, "salt", done: false, quests: true));
        Assert.All(QuestTabs.Of(Marks, null, done: false), t => Assert.False(t.Shown));
        Assert.Empty(QuestTabs.Of([], null, done: false));
    }

    [Fact]
    public void In_a_raid_next_comes_first_and_is_the_one_shown_while_the_pane_follows()
    {
        var following = QuestTabs.InRaid(Marks, new RaidPaneView(true, "lamps", false, "lamps", false, false), done: false);
        Assert.Equal(new QuestTab("lamps", 1, true, Next: true), following[0]);
        Assert.Equal(["salt", "tide", "lamps"], following.Skip(1).Select(t => t.QuestId));
        Assert.All(following.Skip(1), t => Assert.False(t.Shown));

        // Held on a quest without a mark: Next still names the quest it leads to, the held one stands last.
        var held = QuestTabs.InRaid(Marks, new RaidPaneView(true, "dock", true, "lamps", false, false), done: false);
        Assert.Equal((new QuestTab("lamps", 1, false, Next: true), new QuestTab("dock", null, true, QuestTabWord.NotMarked)), (held[0], held[^1]));
    }

    [Fact]
    public void Next_with_nothing_left_says_so_but_not_while_it_waits_for_a_position()
    {
        Assert.Equal(new QuestTab("", null, false, QuestTabWord.NoPlace, Next: true), QuestTabs.InRaid(Marks, new RaidPaneView(true, "salt", true, null, false, false), done: false)[0]);
        Assert.Equal(new QuestTab("", null, true, Next: true), QuestTabs.InRaid(Marks, new RaidPaneView(true, null, false, null, true, false), done: false)[0]);
    }

    [Fact]
    public void With_nothing_left_to_go_to_the_marked_quest_shown_has_its_tab_shown()
    {
        var tabs = QuestTabs.InRaid(Marks, new RaidPaneView(true, "salt", false, null, false, false), done: false);
        Assert.Equal((false, QuestTabWord.NoPlace), (tabs[0].Shown, tabs[0].Word));
        Assert.Equal("salt", Assert.Single(tabs, t => t.Shown).QuestId);
        // Nothing marked either: Next's tab alone.
        Assert.True(Assert.Single(QuestTabs.InRaid([], new RaidPaneView(true, null, false, null, false, false), done: false)).Shown);
    }

    [Fact]
    public void Previous_and_next_go_through_the_tabs_as_they_stand_and_round_at_the_ends()
    {
        var tabs = QuestTabs.InRaid(Marks, new RaidPaneView(true, "lamps", false, "lamps", false, false), done: false);
        Assert.Equal("salt", QuestTabs.Step(tabs, forward: true)?.QuestId);
        Assert.Equal((false, "lamps"), (QuestTabs.Step(tabs, forward: false)!.Next, QuestTabs.Step(tabs, forward: false)!.QuestId));
        var last = QuestTabs.InRaid(Marks, new RaidPaneView(true, "lamps", true, "salt", false, false), done: false);
        Assert.True(QuestTabs.Step(last, forward: true)?.Next);
        Assert.Null(QuestTabs.Step(QuestTabs.InRaid([], new RaidPaneView(true, "dock", false, "dock", false, false), done: false), forward: true));
        Assert.Null(QuestTabs.Step([], forward: true));
    }

    [Fact]
    public void Marks_keep_the_order_they_were_made_in_through_unmarking_and_a_restart()
    {
        var settings = new Dictionary<string, string>();
        QuestPicks Picks() => new(key => settings.GetValueOrDefault(key), (key, value) => settings[key] = value);
        var picks = Picks();
        foreach (var quest in new[] { "zeta", "alpha", "mid" })
            picks.Toggle(GameMode.Pve, "customs", quest);
        Assert.Equal(["zeta", "alpha", "mid"], picks.Slots(GameMode.Pve, "customs").Keys);
        // Unmarked, its place is given up; marked again it comes last, in the first free colour.
        picks.Toggle(GameMode.Pve, "customs", "zeta");
        picks.Toggle(GameMode.Pve, "customs", "beta");
        picks.Toggle(GameMode.Pve, "customs", "zeta");
        Assert.Equal(["alpha", "mid", "beta", "zeta"], picks.Slots(GameMode.Pve, "customs").Keys);
        Assert.Equal(["alpha", "mid", "beta", "zeta"], Picks().Slots(GameMode.Pve, "customs").Keys);
        Assert.Equal(0, Picks().Slots(GameMode.Pve, "customs")["beta"]);
    }
}
