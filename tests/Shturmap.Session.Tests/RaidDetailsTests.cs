namespace Shturmap.Session.Tests;

// What NEXT names in a raid, with its 15 m and 15 % margin, and which quest the raid's pane shows (docs/QUESTVIEW.md §8):
// following or held, opened and closed, before the first position, a transit and the raid's end. Every id is made up.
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
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 120)], None)?.Quest);

        // 20 m nearer is less than 15 % of 100: kept.
        Assert.Equal("q-a", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 86)], None)?.Quest);
        // 15 % of 100 is 15 m: exactly that much nearer changes it.
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 85)], None)?.Quest);
        // Close by, 15 m is the floor: 10 m nearer keeps it.
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 20), At("q-b", "o2", 30)], None)?.Quest);
    }

    [Fact]
    public void The_first_choice_breaks_a_tie_by_the_raid_cards_order_then_the_objectives()
    {
        var details = new RaidDetails();
        Assert.Equal("q-b", details.Decide([At("q-a", "o1", 50, questOrder: 2), At("q-b", "o2", 50, questOrder: 1)], None)?.Quest);
        Assert.Equal(("q-b", "o2"), details.Next);
    }

    // The margin holds within a quest too: its objective beside the player doesn't flicker with its next one.
    [Fact]
    public void The_margin_holds_between_two_objectives_of_one_quest()
    {
        var details = new RaidDetails();
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 120)], None));
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 90)], None));
        Assert.Equal(("q-a", "o2"), details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 85)], None));
    }

    [Fact]
    public void An_objective_that_leaves_is_replaced_at_once()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 110)], None);
        // o1 ticked, its quest finished or its place gone: the nearest left at once, without the margin.
        Assert.Equal(("q-b", "o2"), details.Decide([At("q-a", "o3", 112), At("q-b", "o2", 110)], None));
        // Nothing with a place left; a place that comes back is taken at once.
        Assert.Null(details.Decide([], None));
        Assert.Equal(("q-a", "o3"), details.Decide([At("q-a", "o3", 112)], None));
    }

    [Fact]
    public void A_marked_quest_far_off_comes_before_an_unmarked_one_beside_the_player()
    {
        var details = new RaidDetails();
        Assert.Equal(("q-m", "o1"), details.Decide([At("q-a", "o2", 20), At("q-m", "o1", 900)], Marked("q-m")));
        // Among the marked quests the nearest, with the margin.
        Assert.Equal(("q-m", "o1"), details.Decide([At("q-a", "o2", 20), At("q-m", "o1", 100), At("q-n", "o3", 90)], Marked("q-m", "q-n")));
        Assert.Equal(("q-n", "o3"), details.Decide([At("q-a", "o2", 20), At("q-m", "o1", 100), At("q-n", "o3", 80)], Marked("q-m", "q-n")));
    }

    [Fact]
    public void Where_no_marked_quest_has_a_place_here_the_nearest_of_all_is_next()
    {
        var details = new RaidDetails();
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 40), At("q-b", "o2", 60)], Marked("q-elsewhere")));
    }

    [Fact]
    public void Marks_that_begin_or_cease_to_decide_change_it_without_the_margin()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-a", "o2", 95), At("q-b", "o3", 98)], None);
        details.Decide([At("q-a", "o1", 90), At("q-a", "o2", 95), At("q-b", "o3", 98)], None);
        Assert.Equal(("q-a", "o2"), details.Next);
        // Marks begin: the nearest marked objective, though the one shown is marked too and within the margin.
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 90), At("q-a", "o2", 95), At("q-b", "o3", 98)], Marked("q-a")));
        // Another mark while marks decide is no beginning: the margin holds.
        Assert.Equal(("q-a", "o1"), details.Decide([At("q-a", "o1", 90), At("q-b", "o3", 80)], Marked("q-a", "q-b")));
        // The last mark goes: the nearest of all at once.
        Assert.Equal(("q-b", "o3"), details.Decide([At("q-a", "o1", 90), At("q-b", "o3", 80)], None));
    }

    private static readonly RaidPaneFacts Running = new(Running: true, Located: true, HasPlace: true, MarkedHere: null, Marked: null);

    [Fact]
    public void Every_raid_starts_following_what_is_next()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 300)], None);
        Assert.Equal(new RaidPaneView(true, "q-a", false, "q-a", false, false), details.View(Running));
        // NEXT names another quest: the pane goes with it.
        details.Decide([At("q-a", "o1", 300), At("q-b", "o2", 100)], None);
        Assert.Equal("q-b", details.View(Running).Quest);
    }

    [Fact]
    public void A_click_holds_its_quest_until_next_or_the_raids_end()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100), At("q-b", "o2", 300)], None);
        details.Show("q-b");
        details.Decide([At("q-a", "o1", 10), At("q-b", "o2", 300)], None);
        Assert.Equal(new RaidPaneView(true, "q-b", true, "q-a", false, false), details.View(Running));
        details.Follow();
        Assert.Equal(new RaidPaneView(true, "q-a", false, "q-a", false, false), details.View(Running));
        details.Show("q-b");
        details.End();
        Assert.Null(details.Held);
        Assert.Null(details.Next);
    }

    // Finished in the log, or ticked to its end: it leaves NEXT and the marks, not the pane.
    [Fact]
    public void A_held_quest_with_nothing_left_stays()
    {
        var details = new RaidDetails();
        details.Show("q-a");
        details.Decide([], None);
        Assert.Equal(new RaidPaneView(true, "q-a", true, null, false, false), details.View(Running with { HasPlace = false }));
    }

    [Fact]
    public void Closed_it_stays_closed_through_every_event_until_the_player_shows_a_quest_or_opens_it()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100)], None);
        details.Close();
        Assert.Equal(new RaidPaneView(false, "q-a", false, "q-a", false, true), details.View(Running));
        details.Decide([At("q-b", "o2", 5)], Marked("q-b"));
        details.Transit();
        details.Decide([At("q-c", "o3", 5)], None);
        Assert.False(details.View(Running).Up);
        details.Open(Running);
        Assert.Equal((true, "q-c", false), (details.View(Running).Up, details.View(Running).Quest, details.View(Running).Held));

        // What was held comes back held.
        details.Show("q-b");
        details.Close();
        details.Open(Running);
        Assert.Equal((true, "q-b", true), (details.View(Running).Up, details.View(Running).Quest, details.View(Running).Held));
        details.Close();
        details.Show("q-a");
        Assert.True(details.View(Running).Up);
    }

    [Fact]
    public void Following_with_nothing_left_it_closes_and_comes_back_by_itself()
    {
        var details = new RaidDetails();
        details.Decide([], None);
        var over = Running with { HasPlace = false };
        Assert.Equal(new RaidPaneView(false, null, false, null, false, false), details.View(over));
        // With a marked quest the button stands there and shows that one.
        Assert.True(details.View(over with { Marked = "q-m" }).Offered);
        details.Decide([At("q-a", "o1", 40)], None);
        Assert.True(details.View(Running).Up);
        details.Decide([], None);
        details.Open(over with { Marked = "q-m" });
        Assert.Equal((true, "q-m", true), (details.View(over).Up, details.View(over).Quest, details.View(over).Held));
    }

    [Fact]
    public void While_a_raid_loads_and_for_a_scav_there_is_no_pane()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100)], None);
        details.Show("q-a");
        var view = details.View(Running with { Running = false, Marked = "q-m" });
        Assert.False(view.Up);
        Assert.False(view.Offered);
        // What was held is there again with the next map.
        Assert.Equal("q-a", details.View(Running).Quest);
    }

    [Fact]
    public void Before_a_position_the_first_marked_quest_with_work_here_shows_without_being_held()
    {
        var details = new RaidDetails();
        details.Decide([], Marked("q-m"));
        var before = Running with { Located = false, MarkedHere = "q-m", Marked = "q-elsewhere" };
        Assert.Equal(new RaidPaneView(true, "q-m", false, "q-m", true, false), details.View(before));
        // The first position hands over to NEXT.
        details.Decide([At("q-n", "o1", 10), At("q-m", "o2", 90)], Marked("q-m", "q-n"));
        Assert.Equal(("q-n", false), (details.View(Running).Quest, details.View(Running).Held));
    }

    [Fact]
    public void Before_a_position_with_none_marked_it_stands_open_without_a_quest()
    {
        var details = new RaidDetails();
        Assert.Equal(new RaidPaneView(true, null, false, null, true, false), details.View(Running with { Located = false }));
        // On a map where no active quest has an open place it doesn't open.
        Assert.False(details.View(Running with { Located = false, HasPlace = false }).Up);
        // A click holds at once.
        details.Show("q-a");
        Assert.Equal(new RaidPaneView(true, "q-a", true, null, true, false), details.View(Running with { Located = false }));
    }

    [Fact]
    public void A_transit_keeps_what_is_held_and_chooses_next_afresh()
    {
        var details = new RaidDetails();
        details.Decide([At("q-a", "o1", 100)], None);
        details.Show("q-a");
        details.Transit();
        Assert.Equal("q-a", details.Held);
        Assert.Null(details.Next);
        details.End();
        Assert.False(details.Closed);
    }

    [Fact]
    public void A_held_quest_keeps_its_last_details_when_the_catalogue_drops_it()
    {
        var raid = new RaidDetails();
        Assert.Equal("fresh", raid.DetailsOf("q1", "fresh"));
        Assert.Null(raid.DetailsOf("q1", (string?)null)); // not held: nothing kept
        raid.Show("q1");
        Assert.Equal("held", raid.DetailsOf("q1", "held"));
        Assert.Equal("held", raid.DetailsOf("q1", (string?)null)); // dropped from the catalogue: the last accepted
        Assert.Null(raid.DetailsOf("q2", (string?)null));
        raid.Follow();
        raid.Show("q1");
        Assert.Null(raid.DetailsOf("q1", (string?)null));
    }
}
