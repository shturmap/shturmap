namespace Shturmap.Session.Tests;

// Which quest the raid's details show (docs/QUESTVIEW.md §8): Nearest with its 15 m and 15 % margin, the pin, opening and
// closing, a transit and the raid's end, and the quest strip's tabs. Every id is made up.
public class RaidDetailsTests
{
    private static RaidCandidate At(string quest, string objective, double distance, int questOrder = 0, int objectiveOrder = 0) =>
        new(quest, objective, distance, questOrder, objectiveOrder);

    [Fact]
    public void Nearest_keeps_the_shown_objective_until_another_is_closer_by_15_m_and_15_percent()
    {
        var details = new RaidDetails();
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 120)], true));

        // 20 m nearer is less than 15 % of 100: kept.
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 86)], true));
        // 15 % of 100 is 15 m: exactly that much nearer changes it.
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 85)], true));
        // Close by, 15 m is the floor: 10 m nearer keeps it.
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 20), At("q-b", "o2", 30)], true));
    }

    [Fact]
    public void The_first_choice_breaks_a_tie_by_the_raid_cards_order_then_the_objectives()
    {
        var details = new RaidDetails();
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 50, questOrder: 2), At("q-b", "o2", 50, questOrder: 1)], true));
        Assert.Equal(("q-b", "o2"), details.Incumbent);
    }

    [Fact]
    public void A_shown_objective_that_leaves_is_replaced_at_once_and_another_of_its_quest_keeps_the_quest()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 110)], true);
        // o1 ticked: the nearest remaining at once, without the margin.
        Assert.Equal("q-b", details.Decide([At("q-a", "o3", 112), At("q-b", "o2", 110)], true));

        var same = new RaidDetails();
        same.Decide([At("q-a", "o1", 100), At("q-b", "o2", 200)], true);
        Assert.Equal("q-a", same.Decide([At("q-a", "o1", 100), At("q-a", "o3", 40), At("q-b", "o2", 50)], true));
        Assert.Equal(("q-a", "o3"), same.Incumbent);
    }

    [Fact]
    public void Before_a_fix_no_quest_is_shown_and_the_details_open_with_the_first_map_objective()
    {
        var details = new RaidDetails();
        Assert.Null(details.Decide([], false));
        Assert.False(details.Open);
        Assert.Null(details.Decide([], true));
        Assert.True(details.Open);
    }

    [Fact]
    public void A_pin_opens_the_pane_and_leaves_the_rail_in_nearest_until_unpin()
    {
        var details = new RaidDetails();
        Assert.Null(details.Pinned); // no pin: no pane
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 300)], true));
        details.Pin("q-b");
        Assert.Equal("q-b", details.Pinned);
        // The rail keeps deciding Nearest, the pinned quest or not.
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 10), At("q-b", "o2", 300)], true));
        Assert.Equal(("q-a", "o1"), details.Incumbent);

        // Closing the rail keeps the pin; Quest details reopens the rail on Nearest.
        details.Close();
        Assert.False(details.Open);
        Assert.Equal("q-b", details.Pinned);
        details.Reopen();
        Assert.True(details.Open);

        // Unpin closes the pane only: the rail's quest stays as it was.
        details.Unpin();
        Assert.Null(details.Pinned);
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 99)], true));
    }

    [Fact]
    public void A_pin_neither_opens_nor_reopens_the_rail()
    {
        var details = new RaidDetails();
        details.Pin("q-a");
        Assert.False(details.Open);
        details.Decide([At("q-b", "o1", 50)], true);
        details.Close();
        details.Pin("q-c");
        Assert.True(details.Closed);
        Assert.Equal("q-c", details.Pinned);
    }

    [Fact]
    public void A_transit_keeps_the_pin_and_the_closing_and_the_raids_end_starts_afresh()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100)], true);
        details.Pin("q-a");
        details.Close();
        details.Transit();
        Assert.Equal("q-a", details.Pinned);
        Assert.True(details.Closed);
        Assert.Null(details.Incumbent);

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
