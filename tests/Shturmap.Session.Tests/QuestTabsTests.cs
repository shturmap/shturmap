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
    public void Quest_details_opens_the_quest_shown_last_else_the_first_marked()
    {
        Assert.Equal("dock", QuestTabs.ToOpen("dock", Marks));
        Assert.Equal("salt", QuestTabs.ToOpen(null, Marks));
        Assert.Null(QuestTabs.ToOpen(null, []));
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
