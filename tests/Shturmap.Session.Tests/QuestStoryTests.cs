using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The quest view's Story group (docs/QUESTVIEW.md §3, §6, §7): story chapters and their steps belong to no trader, a step is
// named by its chapter, and a story quest the logs haven't shown says so in place of a state. Every name and id is made up.
public class QuestStoryTests
{
    private const string Bosun = "t-bosun", Vera = "t-vera", Ghost = "t-ghost";
    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0);

    private static ApiTask Quest(string id, string name, string? trader, int level, List<ApiTaskRequirement>? needs = null, ApiStory? story = null) =>
        new(id, name, null, trader, null, level, false, false, null, null, null, false, needs,
            [new ApiObjective("o-" + id, "findItem", "Find the thing", false, null, null, null, 1, null, null, null, null, null, false)],
            null, story);

    // Bosun's Cold Storage and Vera's Lamp Room, which needs the chapter's second step done. The chapter Long Road lists
    // its steps second, then first; the first names Bosun, the second a trader the data doesn't know. A loose step names no
    // chapter the data has.
    private static GameData Data(bool story = true, params ApiTask[] replace) => Data([], story, replace);

    private static GameData Data(ApiMap[] maps, params ApiTask[] replace) => Data(maps, true, replace);

    private static GameData Data(ApiMap[] maps, bool story, ApiTask[] replace) => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = maps.ToDictionary(m => m.Id),
        Tasks = new[]
        {
            Quest("q1", "Cold Storage", Bosun, 5),
            Quest("q2", "Lamp Room", Vera, 3, needs: [new("s2", ["complete"])]),
            Quest("s1", "", Bosun, 0, story: new ApiStory("ch", null)),
            Quest("ch", "Long Road", null, 0, story: new ApiStory(null, ["s2", "s1"])),
            Quest("s2", "", Ghost, 0, needs: [new("s1", ["complete"])], story: new ApiStory("ch", null)),
            Quest("s3", "Loose End", null, 0, story: new ApiStory("ch-gone", null)),
        }.Where(t => story || t.Story is null).Select(t => replace.FirstOrDefault(r => r.Id == t.Id) ?? t).ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Bosun] = new(Bosun, "Bosun", null, null), [Vera] = new(Vera, "Vera", null, null) },
        ItemNames = new Dictionary<string, string> { ["i-bolt"] = "Bolts", ["i-nut"] = "Nuts", ["i-tape"] = "Duct tape", ["i-wire"] = "Wires" },
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
    };

    // The logs show the first step active and Cold Storage done.
    private static Dictionary<string, QuestStatus> States() => new()
    {
        ["s1"] = new("s1", QuestState.Active, ObservationSource.Log, Day),
        ["q1"] = new("q1", QuestState.Completed, ObservationSource.Log, Day),
    };

    private static QuestListView List(QuestFilter? filter = null, params string[] open) =>
        QuestList.Build(Data(), null, States(), filter ?? QuestFilter.None, open.ToHashSet());

    [Fact]
    public void Play_order_puts_an_external_root_after_the_main_chain_everywhere()
    {
        var data = Data();
        var tasks = Assert.IsType<Dictionary<string, ApiTask>>(data.Tasks);
        tasks["ch"] = tasks["ch"] with { Story = new ApiStory(null, ["side", "s2", "s1"]) };
        tasks["side"] = Quest("side", "", null, 0, needs: [new("hidden-tour", ["complete"])], story: new ApiStory("ch", null));
        var rows = QuestList.Build(data, null, States(), QuestFilter.None, new HashSet<string> { "ch" })
            .Groups.Single(g => g.Id == "story").Rows;
        Assert.Equal(["ch", "s1", "s2", "side", "s3"], rows.Select(r => r.QuestId));
        Assert.Equal("Long Road · part 1", QuestList.NameOf(data, "s1"));
        Assert.Equal("Long Road · part 3", QuestCards.Build(data, States(), "side")!.Name);
        Assert.Equal(["s1", "s2", "side"], QuestList.Details(data, null, States(), "ch")!.Parts.Select(p => p.Link.QuestId));
        Assert.Equal(["s1", "s2", "side"], GameSession.StoryCandidates(data).Single().Parts.Select(p => p.Id));
    }

    [Fact]
    public void A_story_objective_without_a_map_says_so_and_does_not_change_trader_objectives()
    {
        var data = Data();
        Assert.Equal("Map: not in the data · see the wiki", Assert.Single(QuestCards.Build(data, States(), "s1")!.Objectives).Where);
        Assert.Equal("any map", Assert.Single(QuestCards.Build(data, States(), "q1")!.Objectives).Where);
        // One the wiki was read for: any map will do. Only for what works anywhere; a place to visit has one.
        ApiTask Read(string type) => data.Tasks["s1"] with { Objectives = [data.Tasks["s1"].Objectives![0] with { Type = type, NoMap = NoMapReason.Anywhere }] };
        Assert.Equal("any map", Assert.Single(QuestCards.Build(Data(true, Read("findItem")), States(), "s1")!.Objectives).Where);
        Assert.Equal("Map: not in the data \u00b7 see the wiki", Assert.Single(QuestCards.Build(Data(true, Read("visit")), States(), "s1")!.Objectives).Where);
        var hidden = data.Tasks["s1"] with { Objectives = [] };
        data = Data(true, hidden);
        Assert.Equal("Map: not in the data · see the wiki", QuestList.Details(data, null, States(), "s1")!.Card.MapNote);
        Assert.Equal("Map: not in the data · see the wiki", Assert.Single(QuestList.Details(data, null, States(), "ch")!.Parts, p => p.Link.QuestId == "s1").MapNote);
    }

    // A part only the wiki tells of says so, in its details, its card and its chapter; it is nobody's need until the player's
    // screenshot shows it.
    [Fact]
    public void A_part_from_the_wiki_says_so_and_keeps_nothing_until_it_is_read()
    {
        var first = Data().Tasks["s1"].Objectives![0];
        var part = Data().Tasks["s2"] with
        {
            Story = new ApiStory("ch", null, "Test licence"),
            Objectives =
            [
                first with { Id = "talk", Type = "condition", Condition = "Talk", Description = null, ConditionFacts = new ApiConditionFacts(Bosun, null, false, []) },
                first with { Id = "all", Type = "condition", Condition = "Told", Description = null },
                first with { Id = "give", Type = "giveItem", Description = null, Items = ["i-tape"] },
            ],
        };
        var data = Data(true, part);
        var details = QuestList.Details(data, null, States(), "s2")!;
        Assert.Equal("From the wiki \u00b7 Test licence", details.Card.FromWiki);
        Assert.Equal([("Talk to Bosun", ""), ("Hand over Duct tape", "")], details.Card.Objectives.Select(o => (o.Text, o.Where)));
        Assert.Equal("", QuestList.Details(data, null, States(), "s1")!.Card.FromWiki);
        Assert.Equal([("s1", ""), ("s2", "From the wiki \u00b7 Test licence")], QuestList.Details(data, null, States(), "ch")!.Parts.Select(p => (p.Link.QuestId, p.FromWiki)));

        // Its one need is done, so a part of the game's own would keep the tape as next.
        var states = States();
        states["s1"] = new("s1", QuestState.Completed, ObservationSource.Log, Day);
        Assert.Equal(QuestMark.Story, details.Mark);
        Assert.Empty(DeskData.Keep(data, states, null).NeedsOf("i-tape"));
        Assert.NotEmpty(DeskData.Keep(Data(true, part with { Story = new ApiStory("ch", null) }), states, null).NeedsOf("i-tape"));
        states["s2"] = new("s2", QuestState.Active, ObservationSource.StoryScreenshot, Day);
        Assert.Equal(Shturmap.Core.Desk.DeskKeepLevel.Now, Assert.Single(DeskData.Keep(data, states, null).NeedsOf("i-tape")).Level);
    }

    // A thing not found on a map says how it is got; what is done nowhere on a map says nothing; a gap stays a gap.
    [Theory]
    [InlineData("findItem", null, "made", "Made in the hideout")]
    [InlineData("findItem", null, "given", "From a trader")]
    [InlineData("findItem", null, "story", "Given in the story")]
    [InlineData("findItem", null, "unpacked", "Unpacked from another item")]
    [InlineData("findItem", null, "unknown", "Map: not in the data \u00b7 see the wiki")]
    [InlineData("findItem", null, "a later file's", "Map: not in the data \u00b7 see the wiki")]
    [InlineData("condition", "CompletableItem", "made", "Made in the hideout")]
    [InlineData("condition", "CompletableItem", null, "Map: not in the data \u00b7 see the wiki")]
    [InlineData("condition", "TraderLoyalty", null, "")]
    [InlineData("condition", "GlobalVariableValue", null, "")]
    [InlineData("condition", "Quest", null, "")]
    [InlineData("giveItem", null, null, "")]
    public void A_story_objective_without_a_map_says_how_its_thing_is_got_or_nothing(string type, string? condition, string? reason, string where)
    {
        var data = Data();
        var first = data.Tasks["s1"].Objectives![0];
        // Named by the game, so that one the game keeps to itself stands as a row too.
        var part = data.Tasks["s1"] with { Objectives = [first with { Type = type, Condition = condition, NoMap = reason, Description = "Made-up words" }] };
        var details = QuestList.Details(Data(true, part), null, States(), "s1")!;
        Assert.Equal((where, ""), (Assert.Single(details.Card.Objectives).Where, details.Card.MapNote));
        Assert.Equal(where, Assert.Single(Assert.Single(QuestList.Details(Data(true, part), null, States(), "ch")!.Parts, p => p.Link.QuestId == "s1").Objectives).Where);
    }

    [Fact]
    public void A_condition_that_belongs_to_a_map_keeps_it()
    {
        ApiMap[] maps = [new("m-yard", "Test Yard", "test-yard", "test_yard", null, null, null, null, null, null, null, null)];
        var survive = new ApiObjective("o-s1", "condition", "Survive the made-up raid", false, ["m-yard"], null, null, null, null, null, null, null, null, false, Condition: "Quest");
        var data = Data(maps, Data().Tasks["s1"] with { Objectives = [survive] });
        Assert.Equal("Test Yard", Assert.Single(QuestCards.Build(data, States(), "s1")!.Objectives).Where);
    }

    // A part whose one objective is a note to get is work on the note's map like any pick-up: planned there, marked there,
    // drawn as a pick-up. Without a map it is no map's; a part that waits for another stays a waiting row.
    [Fact]
    public void A_note_to_get_on_a_map_is_that_map_s_work()
    {
        var rig = SessionRig.Data(GameMode.Pve);
        var note = new ApiObjective("o-s1", "condition", null, false, [], null, [new ApiPossibleLocation("map-customs", [new ApiPosition(1, 0, 2)])], null, null,
            ["i-tape"], null, null, null, false, Condition: "CompletableItem");
        GameData With(ApiObjective objective) => new()
        {
            Mode = GameMode.Pve, Language = "en", Maps = rig.Maps, MapDefinitions = rig.MapDefinitions, Traders = rig.Traders, CheckedAt = rig.CheckedAt,
            Tasks = new Dictionary<string, ApiTask> { ["s1"] = Data().Tasks["s1"] with { Objectives = [objective] } },
        };
        IReadOnlyList<MapPlanView> Plan(ApiObjective objective) => Planning.Suggest(With(objective), ["s1"]);

        foreach (var placed in new[] { note, note with { Maps = ["map-customs"], PossibleLocations = null } })
        {
            var plan = Assert.Single(Plan(placed));
            Assert.Equal(("customs", ObjectiveKind.Pickup), (plan.NormalizedName, Assert.Single(plan.Finish).Kind));
            Assert.True(Planning.CanMark(Plan(placed), [], "customs", "s1"));
            Assert.False(Planning.CanMark(Plan(placed), [], "woods", "s1"));
            Assert.Equal(ObjectiveKind.Pickup, Assert.Single(QuestCards.Build(With(placed), States(), "s1")!.Objectives).Kind);
        }
        var marks = Shturmap.Map.MapContentBuilder.Build(With(note), "map-customs", ["s1"], new HashSet<string>()).Markers;
        Assert.Equal(ObjectiveKind.Pickup, Assert.Single(marks, m => m.Group == "s1").Objective);

        Assert.Empty(Plan(note with { PossibleLocations = null }));
        var waits = Planning.PlanFor(With(note), ["s1"], "customs", waiting: new Dictionary<string, int> { ["s1"] = 2 })!;
        Assert.Empty(waits.Finish.Concat(waits.Progress));
        Assert.True(Assert.Single(waits.Waiting).Waiting);
    }

    // In a raid the details list every objective of the part shown, those got nowhere on a map too, and say of none that
    // it is anywhere or for after the raid unless it is.
    [Fact]
    public void In_a_raid_no_objective_of_a_part_is_left_out_for_want_of_a_map()
    {
        var first = Data().Tasks["s1"].Objectives![0];
        ApiObjective O(string id, string type, string? reason = null, string? condition = null, string? map = null) =>
            first with { Id = id, Type = type, NoMap = reason, Condition = condition, Maps = map is null ? [] : [map], Description = "Made-up " + id };
        (ApiObjective Objective, RaidInstead Instead)[] all =
        [
            (O("made", "findItem", "made"), RaidInstead.Nothing), (O("given", "findItem", "given"), RaidInstead.Nothing),
            (O("unknown", "findItem", "unknown"), RaidInstead.Nothing), (O("any", "findItem", "anywhere"), RaidInstead.Anywhere),
            (O("note", "condition", condition: "CompletableItem", map: "m-yard"), RaidInstead.OnThisMap),
            (O("far note", "condition", condition: "CompletableItem", map: "m-pier"), RaidInstead.OtherMaps),
            (O("loyalty", "condition", condition: "TraderLoyalty"), RaidInstead.AfterRaid), (O("pay", "giveItem"), RaidInstead.AfterRaid),
        ];
        var part = Data().Tasks["s1"] with { Objectives = all.Select(a => a.Objective).ToList() };
        var rows = QuestCards.Build(Data(true, part), States(), "s1")!.Objectives;
        Assert.Equal(all.Select(a => a.Objective.Id), rows.Select(r => r.ObjectiveId));
        Assert.Equal(all.Select(a => a.Instead), rows.Zip(all, (r, a) => RaidDetails.Instead(part, a.Objective, r.Kind, false, "m-yard")));
        // A trader quest's objective without a map can be done anywhere, as before.
        Assert.Equal(RaidInstead.Anywhere, RaidDetails.Instead(part with { Story = null }, all[0].Objective, rows[0].Kind, false, "m-yard"));
    }

    // "Anywhere" says that the spot doesn't matter; what has its spot on this map says so (owner, 2026-12-22).
    [Theory]
    [InlineData("shoot", "m-yard", RaidInstead.Anywhere)]
    [InlineData("shoot", null, RaidInstead.Anywhere)]
    [InlineData("shoot", "m-pier", RaidInstead.OtherMaps)]
    [InlineData("extract", "m-yard", RaidInstead.Anywhere)]
    [InlineData("experience", null, RaidInstead.Anywhere)]
    [InlineData("findItem", null, RaidInstead.Anywhere)]
    [InlineData("findItem", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("findItem", "m-pier", RaidInstead.OtherMaps)]
    [InlineData("visit", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("visit", "m-pier", RaidInstead.OtherMaps)]
    [InlineData("visit", null, RaidInstead.Nothing)]
    [InlineData("findQuestItem", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("plantItem", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("plantQuestItem", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("mark", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("useItem", "m-yard", RaidInstead.OnThisMap)]
    [InlineData("giveItem", "m-yard", RaidInstead.AfterRaid)]
    public void An_objective_without_a_place_says_anywhere_only_where_the_spot_does_not_matter(string type, string? map, RaidInstead instead)
    {
        var trader = Data().Tasks["s1"] with { Story = null };
        var objective = trader.Objectives![0] with { Type = type, Maps = map is null ? [] : [map] };
        Assert.Equal(instead, RaidDetails.Instead(trader, objective, objective.Kind, here: map == "m-yard", "m-yard"));
        Assert.Equal(instead, RaidDetails.Instead(trader, objective, objective.Kind, here: false, "m-yard"));
    }

    // A part unfolded before any screenshot of its chapter gave the game's words: what to do, which item and on which map,
    // from the facts alone.
    [Fact]
    public void A_story_find_says_what_to_find_and_where_without_the_games_words()
    {
        var find = new ApiObjective("o-s1", "findItem", null, false, ["m-yard"], null, null, 1, null, ["i-bolt"], null, null, null, false);
        var data = Data([new ApiMap("m-yard", "Test Yard", "test-yard", "test_yard", null, null, null, null, null, null, null, null)],
            Data().Tasks["s1"] with { Objectives = [find] });
        var row = Assert.Single(QuestCards.Build(data, States(), "s1")!.Objectives);
        Assert.Equal(("Find Bolts", "Test Yard", "i-bolt"), (row.Text, row.Where, row.ItemId));
    }

    [Fact]
    public void Story_stands_after_active_and_before_the_traders_each_chapter_heading_its_steps_in_its_order()
    {
        var view = List(null, "ch");

        Assert.Equal(["active", "story", "trader:t-bosun", "trader:t-vera"], view.Groups.Select(g => g.Id));
        var story = view.Groups[1];
        Assert.Equal("Story · 1 not read yet", story.Head);
        Assert.Equal("To update a chapter, open it in the game's story screen and take a screenshot.", story.Note);
        Assert.Equal(["ch", "s1", "s2", "s3"], story.Rows.Select(r => r.QuestId));
        Assert.Equal(["Long Road", "Long Road · part 1", "Long Road · part 2", "Loose End"], story.Rows.Select(r => r.Name));
        Assert.All(story.Rows, r => { Assert.True(r.Story); Assert.Null(r.TraderId); Assert.Equal("Story", r.TraderName); });
        Assert.Equal([null, "ch", "ch", null], story.Rows.Select(r => r.Chapter));
    }

    [Fact]
    public void A_chapter_is_folded_to_one_row_with_its_step_count_and_its_line_once()
    {
        var folded = List().Groups[1].Rows;
        Assert.Equal(["ch", "s3"], folded.Select(r => r.QuestId));
        Assert.Equal(2, folded[0].Steps);
        Assert.False(folded[0].Open);
        Assert.Equal(["2 steps", "Not read yet"], folded[0].Notes);

        // Open: its steps under it without the words again.
        var open = List(null, "ch").Groups[1].Rows.ToDictionary(r => r.QuestId);
        Assert.True(open["ch"].Open);
        Assert.Empty(open["s2"].Notes);
        Assert.Equal(QuestMark.Story, open["s2"].Mark);
        // A narrowing search opens the chapters that hold a match; the chapter stands as their head.
        Assert.Equal(["ch", "s2"], List(QuestFilter.None with { Search = "part 2" }).Groups.Single(g => g.Id == "story").Rows.Select(r => r.QuestId));
        // A step chosen from anywhere opens its chapter: the view asks for it.
        Assert.Equal("ch", QuestList.ChapterOf(Data(), "s1"));
        Assert.Null(QuestList.ChapterOf(Data(), "s3"));
    }

    [Fact]
    public void A_story_steps_need_the_data_lacks_is_an_earlier_story_step_never_an_id()
    {
        var data = Data(true, Data().Tasks["s1"] with { TaskRequirements = [new("s-gone", ["complete"])] },
            Data().Tasks["q1"] with { TaskRequirements = [new("q-gone", ["complete"])] });

        var need = Assert.Single(QuestList.Details(data, null, States(), "s1")!.Needs);
        Assert.Equal("an earlier story step", need.Text);
        Assert.False(need.Known);
        // A trader quest's still names its id (§5).
        Assert.Equal("q-gone", Assert.Single(QuestList.Details(data, null, States(), "q1")!.Needs).Text);
    }

    [Fact]
    public void Story_steps_belong_to_no_trader_whatever_trader_they_name()
    {
        var view = List();

        // Bosun's group and count hold his own quest alone; the trader the data doesn't know gets no group.
        Assert.Equal(["q1"], view.Groups.Single(g => g.Id == "trader:t-bosun").Rows.Select(r => r.QuestId));
        Assert.Equal("Bosun · 1 of 1 done", view.Groups.Single(g => g.Id == "trader:t-bosun").Head);
        Assert.DoesNotContain(view.Groups, g => g.Id == "trader:t-ghost");
        // The active step stands in Active as a story quest.
        Assert.True(Assert.Single(view.Groups[0].Rows).Story);
        // Every quest counts, but a trader only story steps name is none.
        Assert.Equal("6 quests · 2 traders", QuestList.Catalogue(Data()));
    }

    [Fact]
    public void A_story_quest_the_logs_havent_shown_says_it_is_not_read_yet_in_place_of_a_state_and_one_they_show_keeps_it()
    {
        var rows = List(null, "ch").Groups[1].Rows.ToDictionary(r => r.QuestId);

        Assert.Equal(QuestMark.Story, rows["ch"].Mark);
        Assert.Equal(QuestMark.Story, rows["s2"].Mark);
        Assert.Equal(["Not read yet"], rows["s3"].Notes);
        Assert.Equal(QuestMark.Active, rows["s1"].Mark);
        Assert.Empty(rows["s1"].Notes);
        Assert.Equal("Not read yet", QuestList.StateWord(QuestMark.Story));
        // In no state chip.
        Assert.Empty(List(QuestFilter.None.WithChip(QuestChip.CouldStart)).Matching);
    }

    [Fact]
    public void The_story_button_shares_the_traders_slot_and_shows_only_the_story_group()
    {
        var story = QuestFilter.None.WithTrader(QuestFilter.Story);
        Assert.Equal(["story"], List(story).Groups.Select(g => g.Id));
        Assert.Null(story.WithTrader(QuestFilter.Story).Trader);
        Assert.Equal(Bosun, story.WithTrader(Bosun).Trader);
        Assert.DoesNotContain(List(QuestFilter.None.WithTrader(Bosun)).Groups, g => g.Id == "story");
        // It stays while the data holds story quests, and lets go when it holds none.
        Assert.Equal(QuestFilter.Story, QuestList.ReconcileFilter(story, Data()).Trader);
        Assert.Null(QuestList.ReconcileFilter(story, Data(story: false)).Trader);
        Assert.True(QuestList.HasStory(Data()));
        Assert.False(QuestList.HasStory(Data(story: false)));
        Assert.DoesNotContain(QuestList.Build(Data(story: false), null, States(), QuestFilter.None).Groups, g => g.Id == "story");
        // A card's link to a story step lifts a portrait's filter that would hide it.
        Assert.Null(QuestList.Reveal(QuestFilter.None.WithTrader(Bosun), "s2", Data(), null, States()).Trader);
        Assert.Equal("story", QuestList.GroupOf(Data().Tasks["s1"]));
    }

    [Fact]
    public void Plan_takes_an_active_story_step_by_its_shown_name_and_for_no_trader()
    {
        ApiTask Visit(string id, string name, string? trader, ApiStory? story = null) =>
            new(id, name, null, trader, null, null, false, false, null, null, null, false, null,
                [new ApiObjective(id + "-visit", "visit", null, false, ["map-customs"], null, null, null, null, null, null, null, null, false)], null, story);
        var rig = SessionRig.Data(GameMode.Pve);
        var data = new GameData
        {
            Mode = rig.Mode,
            Language = "en",
            Maps = rig.Maps,
            Tasks = new[] { Visit("ch", "Long Road", null, new ApiStory(null, ["s1"])), Visit("s1", "", Bosun, new ApiStory("ch", null)), Visit("q1", "Cold Storage", Bosun) }
                .ToDictionary(t => t.Id),
            Traders = rig.Traders,
            MapDefinitions = rig.MapDefinitions,
            CheckedAt = rig.CheckedAt,
        };

        var rows = Planning.Suggest(data, ["s1", "q1"]).Single().Finish.ToDictionary(q => q.QuestId);
        Assert.Equal("Long Road · part 1", rows["s1"].Name);
        Assert.Null(rows["s1"].TraderId);
        Assert.Equal(Bosun, rows["q1"].TraderId);
    }

    [Fact]
    public void The_search_finds_a_step_by_the_name_it_shows()
    {
        var view = List(QuestFilter.None with { Search = "part 2" });

        Assert.Equal(["s2"], view.Matching);
    }

    [Fact]
    public void A_chapters_details_say_story_in_the_traders_place_and_not_read_yet()
    {
        var details = QuestList.Details(Data(), null, States(), "ch")!;

        Assert.True(details.Story);
        Assert.Equal("Story", details.Facts);
        Assert.Equal("Not read yet", details.State);
        Assert.Equal(QuestMark.Story, details.Mark);
        Assert.Equal("Long Road · part 2", QuestList.Details(Data(), null, States(), "s2")!.Name);
        Assert.Equal("Long Road · part 2", QuestCards.Build(Data(), States(), "s2")!.Name);
    }

    [Fact]
    public void A_story_step_a_trader_quest_needs_stands_in_its_answer_as_story()
    {
        var states = States();
        states["s1"] = new("s1", QuestState.Completed, ObservationSource.Log, Day);
        var answer = QuestAnswers.Build(Data(), states, QuestAsk.Needs("q2"))!;

        var step = answer.Groups.SelectMany(g => g.Rows).Single(r => r.QuestId == "s2");
        Assert.Equal("Long Road · part 2", step.Row.Name);
        Assert.Equal("Story · No level · Not read yet", step.Meta);
        // Its need met, it gets no estimate of whether it could start.
        Assert.Null(step.Gates);
    }

    // A story step's objectives as the corrections file gives them: types, items, counts and a condition's facts, no words.
    private static ApiObjective Bare(string id, string type, string? kind = null, List<string>? items = null, int? count = null,
        bool fir = false, List<string>? maps = null, ApiConditionFacts? facts = null) =>
        new(id, type, null, false, maps, null, null, count, null, items, null, null, null, fir, Condition: kind, ConditionFacts: facts);

    [Fact]
    public void A_story_steps_objectives_are_worded_from_their_facts_and_the_game_s_own_conditions_left_out()
    {
        var s1 = Quest("s1", "", Bosun, 0, story: new ApiStory("ch", null)) with
        {
            Objectives =
            [
                Bare("o1", "findItem", items: ["i-pump"], count: 2, fir: true),
                Bare("o2", "condition", "Quest", facts: new("s2", null, false, ["completed"])),
                Bare("o3", "condition", "GlobalVariableValue"),
                Bare("o4", "condition", "TraderLoyalty", facts: new(Bosun, 2, false, [])),
                Bare("o5", "condition", "TraderStanding", facts: new(Bosun, 0, true, [])),
                Bare("o6", "condition", "Skill", facts: new("StressResistance", 10, false, [])),
                Bare("o7", "condition", "Quest", facts: new("s-gone", null, false, ["started"])),
                Bare("o8", "extract", count: 3, maps: ["m-harbour"]),
                // A find whose hand-over folds into it reads as the hand-over; money as its amount.
                Bare("o10", "findItem", items: ["i-cable"], count: 2, fir: true),
                Bare("o11", "giveItem", items: ["i-cable"], count: 2, fir: true),
                Bare("o12", "findItem", items: ["5696686a4bdc2da3298b456a"], count: 2000),
                Bare("o13", "giveItem", items: ["5696686a4bdc2da3298b456a"], count: 2000),
            ],
        };
        var s2 = Quest("s2", "", Ghost, 0, needs: [new("s1", ["complete"])], story: new ApiStory("ch", null)) with
        {
            Objectives = [Bare("o9", "condition", "GlobalVariableValue")],
        };
        var data = Data(true, s1, s2);

        var step = QuestList.Details(data, null, States(), "s1")!;
        Assert.Equal(["Find Unknown item ×2 in raid", "Complete Long Road · part 2", "Reach loyalty level 2 with Bosun",
            "Raise your standing with Bosun above 0", "Raise Stress Resistance to level 10", "Start an earlier story step",
            "Survive and extract 3 times", "Hand over Unknown item ×2, found in raid", "Hand over 2,000 Unknown item"],
            step.Card.Objectives.Select(o => o.Text));
        Assert.Equal(2, step.Card.Objectives[^2].HandoverCount);
        Assert.Equal("", step.Unseen);
        // Every condition of the second step is the game's own: one line in place of its rows.
        var hidden = QuestList.Details(data, null, States(), "s2")!;
        Assert.Empty(hidden.Card.Objectives);
        Assert.Equal("Its conditions are tracked by the game out of sight", hidden.Unseen);

        // The chapter lists its parts in its order, each with its objectives or that line.
        var chapter = QuestList.Details(data, null, States(), "ch")!;
        Assert.Equal(["Long Road · part 1", "Long Road · part 2"], chapter.Parts.Select(p => p.Link.Text));
        Assert.Equal(["s1", "s2"], chapter.Parts.Select(p => p.Link.QuestId));
        Assert.Equal(QuestMark.Active, chapter.Parts[0].Link.Mark);
        Assert.Equal("Its conditions are tracked by the game out of sight", chapter.Parts[1].Unseen);
        Assert.Equal(9, chapter.Parts[0].Objectives.Count);
        Assert.Empty(QuestList.Details(data, null, States(), "q1")!.Parts);
    }
    [Fact]
    public void A_hand_over_or_find_of_more_than_three_alternatives_reads_its_count_and_keeps_the_items_behind_a_list()
    {
        List<string> four = ["i-bolt", "i-nut", "i-tape", "i-wire"];
        var s1 = Quest("s1", "", Bosun, 0, story: new ApiStory("ch", null)) with
        {
            Objectives =
            [
                // A find whose hand-over folds into it, of four items: one row, the count and the list.
                Bare("o1", "findItem", items: four, count: 5, fir: true),
                Bare("o2", "giveItem", items: four, count: 5, fir: true),
                Bare("o3", "findItem", items: four, count: 2),
                // Three or fewer stay inline, joined with "or".
                Bare("o4", "findItem", items: ["i-bolt", "i-nut", "i-tape"]),
                // As many as there are items: all of them, the find folding into its hand-over.
                Bare("o5", "findItem", items: four, count: 4),
                Bare("o6", "giveItem", items: four, count: 4),
            ],
        };
        var step = QuestList.Details(Data(true, s1), null, States(), "s1")!;
        Assert.Equal(["Hand over 5 of these 4 items, found in raid", "Find 2 of these 4 items", "Find Bolts or Nuts or Duct tape",
            "Hand over these 4 items"], step.Card.Objectives.Select(o => o.Text));
        var s2 = Quest("s2", "", Bosun, 0, story: new ApiStory("ch", null)) with { Objectives = [Bare("o7", "findItem", items: four, count: 4, fir: true)] };
        Assert.Equal("Find these 4 items in raid", QuestList.Details(Data(true, s2), null, States(), "s2")!.Card.Objectives.Single().Text);
        Assert.Equal(["Bolts", "Nuts", "Duct tape", "Wires"], step.Card.Objectives[0].Alternatives);
        Assert.Equal(["Bolts", "Nuts", "Duct tape", "Wires"], step.Card.Objectives[1].Alternatives);
        Assert.Empty(step.Card.Objectives[2].Alternatives);
        // No one item's cell beside a count of several items: only the names behind the list.
        Assert.All(step.Card.Objectives.Where(o => o.Alternatives.Count > 0), o => Assert.Null(o.ItemId));
        Assert.Equal("i-bolt", step.Card.Objectives[2].ItemId);
    }
}
