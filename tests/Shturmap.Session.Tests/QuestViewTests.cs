using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The quest view's list, search and details out of a raid (docs/QUESTVIEW.md §3, §4, §7): groups, states from the logs
// alone, filters, the search with its unlocks, view memory and the details' lines. Every name is made up.
public class QuestViewTests
{
    private const string Bosun = "t-bosun", Vera = "t-vera";
    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0);

    private static ApiTask Quest(string id, string name, string trader, int level, bool kappa = false, bool lightkeeper = false,
        List<ApiTaskRequirement>? needs = null, string text = "Find the thing", string? map = null, string? item = null, string? reward = null,
        string? faction = null, List<ApiTraderRequirement>? gates = null) =>
        new(id, name, null, trader, null, level, kappa, lightkeeper, null, null, faction, false, needs,
            [new ApiObjective("o-" + id, "findItem", text, false, map is null ? null : [map], null, null, 1, null, item is null ? null : [item], null, null, null, false)],
            null, TraderRequirements: gates, FinishRewards: reward is null ? null : new ApiTaskRewards([new ApiRewardItem(reward, 1)]));

    // Catalogue order: q1 … q7. Bosun's quests at levels 5, 3 and 3 (a tie), Vera's at 2, 8, 4 and 1. Open Tide gives the
    // Kappa container and needs Cold Storage and Glass Archive: Kappa's 1.0 set. Paper Ground carries tarkov.dev's Kappa
    // mark, which counts nowhere.
    private static GameData Data() => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = new Dictionary<string, ApiMap> { ["m-harbour"] = new("m-harbour", "Grey Harbour", "grey-harbour", "harbour", null, null, 40, null, null, null, null, null) },
        Tasks = new[]
        {
            Quest("q1", "Cold Storage", Bosun, 5, kappa: true, map: "m-harbour"),
            Quest("q2", "Dry Archive", Bosun, 3, needs: [new("q1", ["complete"])], item: "i-pump"),
            Quest("q3", "Glass Archive", Bosun, 3, kappa: true),
            Quest("q4", "Iron Lung", Vera, 2, needs: [new("q3", ["active", "complete"]), new("q-gone", ["complete"])]),
            Quest("q5", "Night Shift", Vera, 8, needs: [new("q4", ["complete"])]),
            Quest("q6", "Open Tide", Vera, 4, needs: [new("q1", ["complete"]), new("q3", ["complete"])], reward: QuestList.KappaContainer),
            Quest("q7", "Paper Ground", Vera, 1, kappa: true),
        }.ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Bosun] = new(Bosun, "Bosun", null, null), [Vera] = new(Vera, "Vera", null, null) },
        ItemNames = new Dictionary<string, string> { ["i-pump"] = "Water pump", ["i-ammo"] = "AR-3 AP rounds", ["i-ammo2"] = "AR-3 HP rounds" },
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
    };

    // AR-3 AP rounds for sale at Vera from loyalty 3 after Iron Lung, twice in the file and once more from loyalty 4; AR-3
    // HP rounds bartered at Bosun after Cold Storage; an offer whose quest isn't in the data.
    private static ItemSources Sources() => new()
    {
        Items = new Dictionary<string, ApiItem>
        {
            ["i-ammo"] = new("i-ammo", [], 1, 100, [new(Vera, 90, "RUB", 90, 3, "q4"), new(Vera, 95, "RUB", 95, 3, "q4"), new(Vera, 80, "RUB", 80, 4, "q4")]),
            ["i-pump"] = new("i-pump", [], 1, 100, [new(Bosun, 90, "RUB", 90, 2, "q-unknown")]),
        },
        Barters = new List<ApiBarter> { new(Bosun, 2, "q1", [new("i-pump", 1)], new("i-ammo2", 60)) }.ToLookup(b => b.OfferedItem!.Item),
        Crafts = Array.Empty<ApiCraft>().ToLookup(c => ""),
        Stations = new Dictionary<string, string>(),
    };

    // q2 and q6 active, q3 failed, q4 completed in the log; q1 completed because q2 needs it; q5 and q7 never seen.
    private static Dictionary<string, QuestStatus> States() => new()
    {
        ["q2"] = new("q2", QuestState.Active, ObservationSource.Log, Day),
        ["q6"] = new("q6", QuestState.Active, ObservationSource.Log, Day),
        ["q3"] = new("q3", QuestState.Failed, ObservationSource.Log, Day),
        ["q4"] = new("q4", QuestState.Completed, ObservationSource.Log, Day),
        ["q1"] = new("q1", QuestState.Completed, null, null, "Dry Archive"),
    };

    private static QuestListView List(QuestFilter? filter = null) => QuestList.Build(Data(), Sources(), States(), filter ?? QuestFilter.None);

    private static string Rows(QuestGroup group) => string.Join(" ", group.Rows.Select(r => r.QuestId));

    [Fact]
    public void Active_comes_first_then_each_trader_in_the_strips_order_by_level_with_its_whole_count()
    {
        var view = List();

        Assert.Equal(["active", "trader:t-bosun", "trader:t-vera"], view.Groups.Select(g => g.Id));
        // Active across traders by level; a trader's rows by level, a tie in the catalogue's order.
        Assert.Equal("q2 q6", Rows(view.Groups[0]));
        Assert.Equal("q2 q3 q1", Rows(view.Groups[1]));
        Assert.Equal("q7 q4 q6 q5", Rows(view.Groups[2]));
        Assert.Equal("Active", view.Groups[0].Head);
        Assert.Equal("Bosun · 1 of 3 done", view.Groups[1].Head);
        Assert.Equal("Vera · 1 of 4 done", view.Groups[2].Head);
    }

    [Fact]
    public void States_come_from_the_logs_alone()
    {
        var rows = List().Groups.Skip(1).SelectMany(g => g.Rows).ToDictionary(r => r.QuestId, r => r.Mark);

        Assert.Equal(QuestMark.Done, rows["q1"]);
        Assert.Equal(QuestMark.Active, rows["q2"]);
        Assert.Equal(QuestMark.Failed, rows["q3"]);
        Assert.Equal(QuestMark.Done, rows["q4"]);
        // Never seen, its quest needs met by what the logs show: Could start (q5 needs q4, which is done; q7 needs none).
        Assert.Equal(QuestMark.CouldStart, rows["q5"]);
        Assert.Equal(QuestMark.CouldStart, rows["q7"]);
    }

    [Fact]
    public void Chips_combine_with_or_and_with_the_trader_and_the_search_with_and()
    {
        var none = new HashSet<QuestChip>();

        var done = List(QuestFilter.None.WithChip(QuestChip.Done));
        Assert.Equal("q1 q4", string.Join(" ", done.Matching.Order()));
        Assert.DoesNotContain(done.Groups, g => g.Id == "active");

        var activeOrKappa = List(QuestFilter.None.WithChip(QuestChip.Active).WithChip(QuestChip.Kappa));
        Assert.Equal("q1 q2 q3 q6", string.Join(" ", activeOrKappa.Matching.Order()));

        var vera = List(new QuestFilter(new HashSet<QuestChip> { QuestChip.Active, QuestChip.Kappa }, Vera, ""));
        Assert.Equal(["active", "trader:t-vera"], vera.Groups.Select(g => g.Id));
        Assert.Equal("q6", string.Join(" ", vera.Matching));

        // A failed quest is in no state chip.
        Assert.DoesNotContain("q3", List(new QuestFilter(new HashSet<QuestChip> { QuestChip.Active, QuestChip.Done }, null, "")).Matching);
        // The trader filter lets go when the same portrait is clicked again.
        Assert.Null(new QuestFilter(none, Vera, "").WithTrader(Vera).Trader);
        Assert.Equal(Bosun, new QuestFilter(none, Vera, "").WithTrader(Bosun).Trader);
    }

    [Fact]
    public void A_group_left_empty_shows_no_heading()
    {
        var view = List(new QuestFilter(new HashSet<QuestChip>(), Bosun, ""));

        Assert.Equal(["active", "trader:t-bosun"], view.Groups.Select(g => g.Id));
        Assert.Equal("q2", Rows(view.Groups[0]));
    }

    [Theory]
    [InlineData("archive", "q2 q3")]
    [InlineData("ARCHIVE glass", "q3")]
    [InlineData("bosun archive", "q2 q3")]
    [InlineData("  water   dry ", "q2")] // the objective's item and the name, in any order
    [InlineData("grey harb", "q1")] // the objective's map
    [InlineData("vera find", "q4 q5 q6 q7")] // the trader and the objective's text
    [InlineData("hp rounds", "q1")] // what its completion unlocks
    [InlineData("zzzz", "")]
    public void The_search_finds_every_piece_somewhere_in_a_quest(string text, string expected)
    {
        var view = List(QuestFilter.None with { Search = text });

        Assert.Equal(expected, string.Join(" ", view.Matching.Order()));
    }

    [Fact]
    public void The_search_says_how_many_quests_and_unlocks_match_and_lists_the_unlocks_once()
    {
        var view = List(QuestFilter.None with { Search = " ar-3 " });

        // AP rounds at loyalty 3 once (the same sale twice in the file), at loyalty 4 again; HP rounds bartered.
        Assert.Equal(["AR-3 AP rounds:3:False", "AR-3 AP rounds:4:False", "AR-3 HP rounds:2:True"],
            view.Unlocks.Select(u => $"{u.ItemName}:{u.Loyalty}:{u.Barter}"));
        Assert.Equal("Vera · loyalty 3 · after Iron Lung", view.Unlocks[0].Line);
        Assert.Equal("2 quests and 3 unlocks match \"ar-3\"", view.SearchLine);
        Assert.Null(view.SingleUnlock);

        Assert.Equal("0 quests and 1 unlock match \"barter\"", List(QuestFilter.None with { Search = "barter" }).SearchLine);
        Assert.Equal("0 quests and 0 unlocks match \"zzzz\"", List(QuestFilter.None with { Search = "zzzz" }).SearchLine);
        Assert.Null(List().SearchLine);
        Assert.Empty(List().Unlocks);
    }

    [Fact]
    public void One_unlock_with_a_word_of_three_characters_chooses_its_quest()
    {
        var one = List(QuestFilter.None with { Search = "hp rounds" });
        Assert.Equal("q1", one.SingleUnlock?.QuestId);
        Assert.Equal("q1", QuestList.ChooseAfterSearch(one, "q7"));

        // No word of three characters: nothing is chosen for the unlock.
        Assert.Null(List(QuestFilter.None with { Search = "hp" }).SingleUnlock);
    }

    [Fact]
    public void The_search_keeps_a_chosen_quest_that_matches_else_takes_the_first_match_else_keeps_it()
    {
        var archive = List(QuestFilter.None with { Search = "archive" });
        Assert.Equal("q3", QuestList.ChooseAfterSearch(archive, "q3"));
        Assert.Equal("q2", QuestList.ChooseAfterSearch(archive, "q7"));

        var none = List(QuestFilter.None with { Search = "zzzz" });
        Assert.Equal("q7", QuestList.ChooseAfterSearch(none, "q7"));
    }

    [Fact]
    public void A_goal_counts_its_marked_quests_and_none_shows_without_marks()
    {
        var view = List();

        // Kappa by the game's 1.0 rule: Open Tide, which gives the container, and what it needs, q1 (done by inference)
        // and q3 (failed); not Paper Ground, whatever tarkov.dev marks.
        Assert.Equal(new QuestGoal(1, 3), view.Kappa);
        Assert.Equal("q6", view.KappaGoal);
        Assert.False(view.Groups.SelectMany(g => g.Rows).First(r => r.QuestId == "q7").Kappa);
        Assert.Equal(2, view.Kappa!.Left);
        // tarkov.dev marks no quest for Lightkeeper: no row.
        Assert.Null(view.Lightkeeper);
    }

    [Fact]
    public void View_memory_keeps_what_the_data_still_has()
    {
        var data = Data();

        Assert.Equal("q5", QuestList.Reconcile("q5", data));
        // Nothing is pinned for the player (§15): a quest the data lost, or none, leaves none chosen.
        Assert.Null(QuestList.Reconcile("q-gone", data));
        Assert.Null(QuestList.Reconcile(null, data));
        Assert.Null(QuestList.Reconcile("q5", null));
        Assert.Null(QuestList.ReconcileFilter(new QuestFilter(new HashSet<QuestChip>(), "t-gone", ""), data).Trader);
        Assert.Equal(Vera, QuestList.ReconcileFilter(new QuestFilter(new HashSet<QuestChip>(), Vera, ""), data).Trader);
    }

    [Fact]
    public void A_click_pins_the_quest_unpins_it_again_and_another_replaces_it()
    {
        // One pin for Plan and Quests (§15): the same value whichever view the click came from.
        string? pinned = null;

        pinned = QuestPin.Click(pinned, "q1");
        Assert.Equal("q1", pinned);
        pinned = QuestPin.Click(pinned, "q4");
        Assert.Equal("q4", pinned);
        pinned = QuestPin.Click(pinned, "q4");
        Assert.Null(pinned);
    }

    [Fact]
    public void A_quest_has_links_where_it_needs_a_known_quest_or_one_needs_it()
    {
        var data = Data();

        // Cold Storage needs nothing and opens Dry Archive and Open Tide; Night Shift needs Iron Lung and opens nothing.
        Assert.True(QuestPin.HasLinks(data, "q1"));
        Assert.True(QuestPin.HasLinks(data, "q5"));
        // Paper Ground stands alone.
        Assert.False(QuestPin.HasLinks(data, "q7"));
        Assert.False(QuestPin.HasLinks(data, "q-gone"));
        // A need the data lacks is no link: it has no tile in the web.
        var lone = new GameData
        {
            Mode = data.Mode, Language = data.Language, Maps = data.Maps, Traders = data.Traders, ItemNames = data.ItemNames,
            MapDefinitions = [], CheckedAt = data.CheckedAt,
            Tasks = new Dictionary<string, ApiTask> { ["q8"] = Quest("q8", "Salt Road", Vera, 3, needs: [new("q-missing", ["complete"])]) },
        };
        Assert.False(QuestPin.HasLinks(lone, "q8"));
    }

    [Theory]
    // pinned, pictures open, a branching answer, a map chosen, links → the middle (§15, the first that holds).
    [InlineData("q1", true, true, true, true, QuestMiddle.Pictures)]
    [InlineData("q1", false, true, true, true, QuestMiddle.Graph)]
    [InlineData(null, false, true, false, false, QuestMiddle.Graph)]
    [InlineData("q1", false, false, true, true, QuestMiddle.Map)]
    [InlineData(null, false, false, true, false, QuestMiddle.Map)]
    [InlineData(null, false, false, false, false, QuestMiddle.Empty)]
    [InlineData("q1", false, false, false, true, QuestMiddle.Web)]
    [InlineData("q7", false, false, false, false, QuestMiddle.Widened)]
    public void The_middle_shows_the_first_that_holds(string? pinned, bool pictures, bool branches, bool map, bool links, QuestMiddle middle) =>
        Assert.Equal(middle, QuestPin.Middle(pinned, pictures, branches, map, links));

    [Theory]
    // Opened in Plan under q1 (a step's quest shown in the pane, q2): they stay while Plan is up and q1 pinned (§16,
    // *Closing*).
    [InlineData(PicturesPlace.Plan, "q1", true)]
    // Another quest pinned, or unpinned.
    [InlineData(PicturesPlace.Plan, "q3", false)]
    [InlineData(PicturesPlace.Plan, null, false)]
    // Another view: Quests, the desk (null), a raid loading.
    [InlineData(PicturesPlace.Quests, "q1", false)]
    [InlineData(null, "q1", false)]
    [InlineData(PicturesPlace.Raid, "q1", false)]
    public void Pictures_close_when_the_view_or_the_quest_they_opened_under_changes(PicturesPlace? now, string? under, bool stay) =>
        Assert.Equal(stay, QuestPin.PicturesStay(new PicturesOpen("q2", PicturesPlace.Plan, "q1"), now, under));

    [Fact]
    public void In_a_raid_pictures_close_when_the_rails_quest_changes_or_the_raid_ends()
    {
        var open = new PicturesOpen("q2", PicturesPlace.Raid, "q2");

        Assert.True(QuestPin.PicturesStay(open, PicturesPlace.Raid, "q2"));
        // Nearest moved on, a pin or Unpin: the rail shows another quest.
        Assert.False(QuestPin.PicturesStay(open, PicturesPlace.Raid, "q4"));
        // The raid over: Plan again.
        Assert.False(QuestPin.PicturesStay(open, PicturesPlace.Plan, null));
    }

    [Fact]
    public void A_straight_answer_keeps_the_web_with_links_and_widens_the_details_without()
    {
        var data = Data();

        // A straight answer is no branching graph: the quest's links decide (§15).
        Assert.Equal(QuestMiddle.Web, QuestPin.Middle("q5", false, false, false, QuestPin.HasLinks(data, "q5")));
        Assert.Equal(QuestMiddle.Widened, QuestPin.Middle("q7", false, false, false, QuestPin.HasLinks(data, "q7")));
    }

    [Fact]
    public void A_cards_link_clears_only_the_filters_that_would_hide_its_quest()
    {
        var data = Data();
        var filter = new QuestFilter(new HashSet<QuestChip> { QuestChip.Kappa }, Vera, "open");

        // Open Tide is Vera's, for Kappa, and matches "open": everything stays.
        Assert.Equal(filter, QuestList.Reveal(filter, "q6", data, Sources(), States()));
        // Cold Storage is Bosun's and for Kappa: the trader and the search go, the chip stays.
        var cold = QuestList.Reveal(filter, "q1", data, Sources(), States());
        Assert.Equal([QuestChip.Kappa], cold.Chips);
        Assert.Null(cold.Trader);
        Assert.Equal("", cold.Search);
        // Paper Ground is Vera's, not for Kappa: the chip and the search go.
        var paper = QuestList.Reveal(filter, "q7", data, Sources(), States());
        Assert.Empty(paper.Chips);
        Assert.Equal(Vera, paper.Trader);
    }

    [Fact]
    public void The_details_state_line_says_where_the_state_came_from()
    {
        var states = States();

        Assert.Equal("Active · from the game log, 1 Jan", QuestList.StateLine(states["q2"]));
        Assert.Equal("Done · from the game log, 1 Jan", QuestList.StateLine(states["q4"]));
        Assert.Equal("Done · because Dry Archive needs it", QuestList.StateLine(states["q1"]));
        Assert.Equal("Failed · from the game log, 1 Jan", QuestList.StateLine(states["q3"]));
        Assert.Equal("Not seen yet", QuestList.StateLine(null));
        Assert.Equal("Could start · start it at Vera", QuestList.StateLine(Data(), states, Data().Tasks["q5"]));
    }

    [Fact]
    public void The_details_name_what_a_quest_needs_and_opens()
    {
        var details = QuestList.Details(Data(), Sources(), States(), "q4")!;

        // Its needs in the data's order: one that also takes the quest started, said in words; one the data lacks, by id.
        Assert.Equal(["Glass Archive: Started or Completed", "q-gone"], details.Needs.Select(n => n.Text));
        Assert.Equal([true, false], details.Needs.Select(n => n.Known));
        Assert.Equal(QuestMark.Failed, details.Needs[0].Mark);
        Assert.Equal("Level 2", details.NeedsLevel);
        Assert.Equal(["Night Shift"], details.Opens.Select(o => o.Text));
        Assert.Equal(["for sale at Vera, loyalty 3", "for sale at Vera, loyalty 4"], details.TraderUnlocks.Select(u => u.Offer));
        Assert.Equal("Done · from the game log, 1 Jan", details.State);

        var cold = QuestList.Details(Data(), Sources(), States(), "q1")!;
        Assert.Empty(cold.Needs);
        Assert.Equal(["barter at Bosun, loyalty 2"], cold.TraderUnlocks.Select(u => u.Offer));
        Assert.Equal("", QuestList.Details(Data(), Sources(), States(), "q7")!.NeedsLevel);
        Assert.Null(QuestList.Details(Data(), Sources(), States(), "q-gone"));
    }

    // Quest lines stay together (§3, owner, 2026-12-18): a quest without a level sorts at the level of what it needs.
    private static QuestListView Lines(params ApiTask[] tasks)
    {
        var data = Data();
        return QuestList.Build(new GameData
        {
            Mode = data.Mode, Language = data.Language, Maps = data.Maps, Tasks = tasks.ToDictionary(t => t.Id), Traders = data.Traders,
            ItemNames = data.ItemNames, MapDefinitions = data.MapDefinitions, CheckedAt = data.CheckedAt,
        }, null, new Dictionary<string, QuestStatus>(), QuestFilter.None);
    }

    private static List<ApiTaskRequirement> Needs(string id) => [new(id, ["complete"])];

    [Fact]
    public void A_line_without_levels_follows_the_levelled_quest_it_starts_from()
    {
        var view = Lines(Quest("l3", "Third", Bosun, 0, needs: Needs("l2")), Quest("l2", "Second", Bosun, 0, needs: Needs("l1")),
            Quest("l1", "First", Bosun, 6), Quest("x", "Other", Bosun, 4), Quest("y", "Loose", Bosun, 0));

        Assert.Equal("y x l1 l2 l3", Rows(view.Groups.Single()));
        // The row still shows the data's level.
        Assert.Equal(0, view.Groups.Single().Rows.Single(r => r.QuestId == "l3").Level);
    }

    [Fact]
    public void A_quest_needed_from_another_traders_group_gives_its_level()
    {
        var view = Lines(Quest("b1", "Their Start", Bosun, 7), Quest("v1", "After Theirs", Vera, 0, needs: Needs("b1")), Quest("v2", "Mine", Vera, 5));

        Assert.Equal("v2 v1", Rows(view.Groups.Single(g => g.Id == "trader:t-vera")));
    }

    [Fact]
    public void A_cycle_of_needs_ends_and_keeps_the_catalogues_order()
    {
        var view = Lines(Quest("c1", "Round", Bosun, 0, needs: Needs("c2")),
            Quest("c2", "About", Bosun, 0, needs: [new("c1", ["complete"]), new("c4", ["complete"])]),
            Quest("c3", "Plain", Bosun, 2), Quest("c4", "Elsewhere", Vera, 3));

        Assert.Equal("c3 c1 c2", Rows(view.Groups.Single(g => g.Id == "trader:t-bosun")));
    }

    [Fact]
    public void At_one_level_a_quest_comes_after_its_needs_and_other_ties_keep_the_catalogues_order()
    {
        var view = Lines(Quest("t1", "Later", Bosun, 4, needs: Needs("t2")), Quest("t2", "Sooner", Bosun, 4), Quest("t3", "Aside", Bosun, 4));

        Assert.Equal("t2 t1 t3", Rows(view.Groups.Single()));
    }
    [Fact]
    public void Could_start_has_its_chip_and_its_row_names_the_gates_the_view_cant_check()
    {
        var view = List(QuestFilter.None.WithChip(QuestChip.CouldStart));

        Assert.Equal("q5 q7", string.Join(" ", view.Matching.Order()));
        var night = view.Groups.SelectMany(g => g.Rows).First(r => r.QuestId == "q5");
        Assert.Equal(["Could start · needs level 8"], night.Notes);
        Assert.Equal(["Could start"], view.Groups.SelectMany(g => g.Rows).First(r => r.QuestId == "q7").Notes);
    }

    [Fact]
    public void A_need_the_logs_dont_show_met_leaves_a_quest_not_seen_yet()
    {
        var data = Data();
        var states = States();
        states.Remove("q4");

        // Night Shift needs Iron Lung done, which the logs no longer show.
        Assert.Equal(QuestMark.NotSeen, QuestList.Build(data, Sources(), states, QuestFilter.None).Groups.SelectMany(g => g.Rows).First(r => r.QuestId == "q5").Mark);
        Assert.Equal("Not seen yet · needs Iron Lung", QuestList.StateLine(data, states, data.Tasks["q5"]));
        Assert.Equal("Not seen yet", QuestList.StateWord(QuestMark.NotSeen));
    }

    [Fact]
    public void A_map_holds_the_quests_active_or_that_could_start_with_an_objective_there()
    {
        var maps = QuestList.Maps(Data());
        Assert.Equal(["Grey Harbour"], maps.Select(m => m.Name));

        // Cold Storage is done: with Grey Harbour chosen nothing is left; Paper Ground could start, and once it has an
        // objective there it shows with its count.
        var view = List(QuestFilter.None.WithMap(maps[0].Key));
        Assert.Empty(view.Matching);
        Assert.True(view.Empty);

        var data = Data();
        var paper = data.Tasks["q7"] with
        {
            Objectives = [.. data.Tasks["q7"].Objectives!, new ApiObjective("o-x", "visit", "Look around", false, ["m-harbour"], null, null, 1, null, null, null, null, null, false)],
        };
        var tasks = data.Tasks.Values.Select(t => t.Id == "q7" ? paper : t).ToDictionary(t => t.Id);
        var onMap = QuestList.Build(new GameData
        {
            Mode = data.Mode, Language = data.Language, Maps = data.Maps, Tasks = tasks, Traders = data.Traders, ItemNames = data.ItemNames,
            MapDefinitions = data.MapDefinitions, CheckedAt = data.CheckedAt,
        }, Sources(), States(), QuestFilter.None.WithMap(maps[0].Key));
        Assert.Equal(["q7"], onMap.Matching);
        Assert.Equal(["Could start", "1 objective on this map"], onMap.Groups.Single(g => g.Id == "trader:t-vera").Rows.Single().Notes);
        Assert.Equal("1 quest active or could start with objectives on Grey Harbour", onMap.MapLine);
        Assert.True(onMap.MapNote);
        Assert.False(onMap.Empty);

        // Clear filters lifts the trader, the map and the chips; the search stays.
        var filter = new QuestFilter(new HashSet<QuestChip> { QuestChip.Active }, Vera, "tide", maps[0].Key);
        Assert.True(filter.Filtered);
        Assert.Equal(QuestFilter.None with { Search = "tide" }, filter.Cleared());
        Assert.NotEqual(filter, filter with { Map = null });
    }

    [Fact]
    public void Nothing_matching_says_so_only_where_a_filter_or_a_search_is_set()
    {
        Assert.True(List(QuestFilter.None with { Search = "zzzz" }).Empty);
        Assert.False(List().Empty);
        Assert.Equal("7 quests · 2 traders", QuestList.Catalogue(Data()));
    }

    // Two quests with one name (§3, owner, 2026-12-18).
    private static GameData Twins(params ApiTask[] tasks)
    {
        var data = Data();
        return new GameData
        {
            Mode = data.Mode, Language = data.Language, Maps = data.Maps, Tasks = tasks.ToDictionary(t => t.Id), Traders = data.Traders,
            ItemNames = data.ItemNames, MapDefinitions = data.MapDefinitions, CheckedAt = data.CheckedAt,
        };
    }

    private static Dictionary<string, string> Names(GameData data) =>
        QuestList.Build(data, null, new Dictionary<string, QuestStatus>(), QuestFilter.None).Groups.Skip(0).SelectMany(g => g.Rows)
            .DistinctBy(r => r.QuestId).ToDictionary(r => r.QuestId, r => r.Name);

    [Fact]
    public void Two_quests_with_one_name_are_told_apart_by_trader_faction_or_what_they_follow()
    {
        var names = Names(Twins(
            Quest("x1", "Salt Run", Bosun, 1), Quest("x2", "Salt Run", Vera, 1),
            Quest("y1", "Night Cloth", Vera, 1, faction: "BEAR"), Quest("y2", "Night Cloth", Vera, 1, faction: "USEC"),
            Quest("p1", "Pier", Vera, 1), Quest("p2", "Dock", Vera, 1),
            Quest("z1", "Toll Gate", Vera, 1, needs: [new("p1", ["complete"])]), Quest("z2", "Toll Gate", Vera, 1, needs: [new("p2", ["complete"])])));

        Assert.Equal("Salt Run · Bosun", names["x1"]);
        Assert.Equal("Salt Run · Vera", names["x2"]);
        Assert.Equal("Night Cloth · BEAR only", names["y1"]);
        Assert.Equal("Night Cloth · USEC only", names["y2"]);
        Assert.Equal("Toll Gate · after Pier", names["z1"]);
        Assert.Equal("Toll Gate · after Dock", names["z2"]);
        Assert.Equal("Pier", names["p1"]);
    }

    [Fact]
    public void Twins_after_twins_name_their_maps_or_the_next_level()
    {
        // Both after one Pier: the maps tell them apart.
        var maps = Names(Twins(Quest("p1", "Pier", Vera, 1),
            Quest("m1", "Ferry Ride", Vera, 1, needs: [new("p1", ["complete"])], map: "m-harbour"), Quest("m2", "Ferry Ride", Vera, 1, needs: [new("p1", ["complete"])])));
        Assert.Equal("Ferry Ride · after Pier · Grey Harbour", maps["m1"]);
        Assert.Equal("Ferry Ride · after Pier", maps["m2"]);

        // After two Battery Rooms, one after Pier, one after Dock: the next level.
        var deep = Names(Twins(Quest("p1", "Pier", Vera, 1), Quest("p2", "Dock", Vera, 1),
            Quest("b1", "Battery Room", Vera, 1, needs: [new("p1", ["complete"])]), Quest("b2", "Battery Room", Vera, 1, needs: [new("p2", ["complete"])]),
            Quest("f1", "Free Hand", Vera, 1, needs: [new("b1", ["complete"])]), Quest("f2", "Free Hand", Vera, 1, needs: [new("b2", ["complete"])])));
        Assert.Equal("Free Hand · after Battery Room after Pier", deep["f1"]);
        Assert.Equal("Free Hand · after Battery Room after Dock", deep["f2"]);
        Assert.Equal("Battery Room · after Pier", deep["b1"]);
    }

    [Fact]
    public void The_details_say_what_a_quest_still_needs_and_its_gates()
    {
        var data = Twins(Quest("g1", "Gatehouse", Vera, 30, gates: [new(Vera, "level", ">=", 3), new(Bosun, "reputation", "<", 0)]));
        var details = QuestList.Details(data, null, new Dictionary<string, QuestStatus>(), "g1")!;

        Assert.Equal("Level 30 · Vera loyalty 3 · Bosun standing below 0", details.NeedsLevel);
        Assert.Equal("Vera · from level 30 · loyalty 3", details.Facts);
        Assert.Equal("Could start · start it at Vera", details.State);
        Assert.Equal(QuestMark.CouldStart, details.Mark);
    }
}
