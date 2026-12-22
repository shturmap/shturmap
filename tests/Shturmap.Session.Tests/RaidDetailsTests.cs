namespace Shturmap.Session.Tests;

// Which quest the raid's details show (docs/QUESTVIEW.md §8): Nearest with its 15 m and 15 % margin, the pin, opening and
// closing, a transit and the raid's end, and the quest strip's tabs. Every id is made up.
public class RaidDetailsTests
{
    private static RaidCandidate At(string quest, string objective, double distance, int questOrder = 0, int objectiveOrder = 0) =>
        new(quest, objective, distance, questOrder, objectiveOrder);

    private static readonly IReadOnlySet<string> None = new HashSet<string>();

    private static IReadOnlySet<string> Marked(params string[] quests) => quests.ToHashSet(StringComparer.Ordinal);

    [Fact]
    public void Nearest_keeps_the_shown_objective_until_another_is_closer_by_15_m_and_15_percent()
    {
        var details = new RaidDetails();
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 120)], None, true)?.Quest);

        // 20 m nearer is less than 15 % of 100: kept.
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 86)], None, true)?.Quest);
        // 15 % of 100 is 15 m: exactly that much nearer changes it.
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 85)], None, true)?.Quest);
        // Close by, 15 m is the floor: 10 m nearer keeps it.
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 20), At("q-b", "o2", 30)], None, true)?.Quest);
    }

    [Fact]
    public void The_first_choice_breaks_a_tie_by_the_raid_cards_order_then_the_objectives()
    {
        var details = new RaidDetails();
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 50, questOrder: 2), At("q-b", "o2", 50, questOrder: 1)], None, true)?.Quest);
        Assert.Equal(("q-b", "o2"), details.Next);
    }

    // The margin holds within a quest too: its objective beside the player doesn't flicker with its next one.
    [Fact]
    public void The_margin_holds_between_two_objectives_of_one_quest()
    {
        var details = new RaidDetails();
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 120)], None, true));
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 90)], None, true));
        Assert.Equal(("q-a", "o2"), details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 85)], None, true));
    }

    [Fact]
    public void An_objective_that_leaves_is_replaced_at_once()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 110)], None, true);
        // o1 ticked, its quest finished or its place gone: the nearest left at once, without the margin.
        Assert.Equal(("q-b", "o2"), details.Decide([At("q-a", "o3", 112), At("q-b", "o2", 110)], None, true));
        // Nothing with a place left; a place that comes back is taken at once.
        Assert.Null(details.Decide([], None, true));
        Assert.Equal(("q-a", "o3"), details.Decide([At("q-a", "o3", 112)], None, true));
    }

    [Fact]
    public void A_marked_quest_far_off_comes_before_an_unmarked_one_beside_the_player()
    {
        var details = new RaidDetails();
        Assert.Equal(("q-m", "o1"), details.Decide([At("q-a", "o2", 20), At("q-m", "o1", 900)], Marked("q-m"), true));
        // Among the marked quests the nearest, with the margin.
        Assert.Equal(("q-m", "o1"), details.Decide([At("q-a", "o2", 20), At("q-m", "o1", 100), At("q-n", "o3", 90)], Marked("q-m", "q-n"), true));
        Assert.Equal(("q-n", "o3"), details.Decide([At("q-a", "o2", 20), At("q-m", "o1", 100), At("q-n", "o3", 80)], Marked("q-m", "q-n"), true));
    }

    [Fact]
    public void Where_no_marked_quest_has_a_place_here_the_nearest_of_all_is_next()
    {
        var details = new RaidDetails();
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 40), At("q-b", "o2", 60)], Marked("q-elsewhere"), true));
    }

    [Fact]
    public void Marks_that_begin_or_cease_to_decide_change_it_without_the_margin()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 95), At("q-b", "o3", 98)], None, true);
        details.Decide([At("q-a", "o1", 90), At("q-a", "o2", 95), At("q-b", "o3", 98)], None, true);
        Assert.Equal(("q-a", "o2"), details.Next);
        // Marks begin: the nearest marked objective, though the one shown is marked too and within the margin.
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 90), At("q-a", "o2", 95), At("q-b", "o3", 98)], Marked("q-a"), true));
        // Another mark while marks decide is no beginning: the margin holds.
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 90), At("q-b", "o3", 80)], Marked("q-a", "q-b"), true));
        // The last mark goes: the nearest of all at once.
        Assert.Equal(("q-b", "o3"), details.Decide([At("q-a", "o1", 90), At("q-b", "o3", 80)], None, true));
    }

    [Fact]
    public void Before_a_fix_no_quest_is_shown_and_the_details_open_with_the_first_map_objective()
    {
        var details = new RaidDetails();
        Assert.Null(details.Decide([], None, false)?.Quest);
        Assert.False(details.Open);
        Assert.Null(details.Decide([], None, true)?.Quest);
        Assert.True(details.Open);
    }

    [Fact]
    public void A_pin_opens_the_pane_and_leaves_the_rail_in_nearest_until_unpin()
    {
        var details = new RaidDetails();
        Assert.Null(details.Pinned); // no pin: no pane
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 300)], None, true)?.Quest);
        details.Pin("q-b");
        Assert.Equal("q-b", details.Pinned);
        // The rail keeps deciding Nearest, the pinned quest or not.
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 10), At("q-b", "o2", 300)], None, true)?.Quest);
        Assert.Equal(("q-a", "o1"), details.Next);

        // Closing the rail keeps the pin; Quest details reopens the rail on Nearest.
        details.Close();
        Assert.False(details.Open);
        Assert.Equal("q-b", details.Pinned);
        details.Reopen();
        Assert.True(details.Open);

        // Unpin closes the pane only: the rail's quest stays as it was.
        details.Unpin();
        Assert.Null(details.Pinned);
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 99)], None, true)?.Quest);
    }

    [Fact]
    public void A_pin_neither_opens_nor_reopens_the_rail()
    {
        var details = new RaidDetails();
        details.Pin("q-a");
        Assert.False(details.Open);
        details.Decide([At("q-b", "o1", 50)], None, true);
        details.Close();
        details.Pin("q-c");
        Assert.True(details.Closed);
        Assert.Equal("q-c", details.Pinned);
    }

    [Fact]
    public void A_transit_keeps_the_pin_and_the_closing_and_the_raids_end_starts_afresh()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100)], None, true);
        details.Pin("q-a");
        details.Close();
        details.Transit();
        Assert.Equal("q-a", details.Pinned);
        Assert.True(details.Closed);
        Assert.Null(details.Next);

        details.End();
        Assert.Null(details.Pinned);
        Assert.False(details.Closed);
        Assert.False(details.Open);
    }

    [Fact]
    public void The_strip_holds_the_shown_quest_after_and_the_picks_once_each()
    {
        var picks = new List<(string, int)> { ("q-p1", 0), ("q-p2", 1), ("q-done", 2) };
        var complete = new HashSet<string> { "q-done" };

        // Shown unpicked, After the next other quest in NEXT's order, then the picks; a complete pick has no tab.
        var tabs = RaidDetails.Strip("q-s", null, picks, complete, ["q-s", "q-p2", "q-p1"]);
        Assert.Equal(["q-s:Shown:", "q-p2:After:1", "q-p1:Picked:0"], tabs.Select(t => $"{t.QuestId}:{t.Label}:{t.PickSlot}"));

        // Pinned wins over Shown; a picked shown quest stands once.
        var pinned = RaidDetails.Strip("q-p1", "q-p1", picks, complete, ["q-p1", "q-x"]);
        Assert.Equal(["q-p1:Pinned:0", "q-x:After:", "q-p2:Picked:1"], pinned.Select(t => $"{t.QuestId}:{t.Label}:{t.PickSlot}"));

        // No position yet: no shown quest, no After.
        Assert.Equal(["q-p1", "q-p2"], RaidDetails.Strip(null, null, picks, complete, []).Select(t => t.QuestId));
    }

    [Fact]
    public void A_pin_keeps_its_last_details_when_the_catalogue_drops_its_quest()
    {
        var raid = new RaidDetails();
        Assert.Equal("fresh", raid.DetailsOf("q1", "fresh"));
        Assert.Null(raid.DetailsOf("q1", (string?)null)); // not pinned: nothing kept
        raid.Pin("q1");
        Assert.Equal("pinned", raid.DetailsOf("q1", "pinned"));
        Assert.Equal("pinned", raid.DetailsOf("q1", (string?)null)); // dropped from the catalogue: the last accepted
        Assert.Null(raid.DetailsOf("q2", (string?)null));
        raid.Unpin();
        Assert.Null(raid.DetailsOf("q1", (string?)null));
        raid.Pin("q1");
        raid.DetailsOf("q1", "again");
        raid.End();
        Assert.Null(raid.DetailsOf("q1", (string?)null));
    }
}
