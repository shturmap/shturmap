using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;
using Shturmap.Map;

namespace Shturmap.Session.Tests;

// A story part that only starts when another part, a waiting one, is over (docs/QUESTVIEW.md §19, *Waiting for another
// part*; owner, 2026-12-22): listed and said to wait, but no work. Every name and id is made up; times are of 2026-01-01.
public sealed class StoryWaitingTests
{
    private static readonly DateTime At = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly Dictionary<string, QuestStatus> NoQuests = new();
    private const string Words = "Waiting for part 2";

    // Part 2 waits for part 3 to start; both, and part 4, need part 1 done. Part 3 marks a place on Customs; part 5's one
    // condition is that part 4 is completed, part 6 has another objective beside its wait for part 4.
    private static GameData Data(string states = """["started"]""")
    {
        var maps = SessionRig.Data(GameMode.Pve);
        var corrections = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), $$$"""
            {"format":1,"run":1,"facts":[],"retired":[],"quests":[
              {"id":"ch","story":true,"name":"Copper Trail","steps":["p1","p2","p3","p4","p5","p6"]},
              {"id":"p1","story":true,"chapter":"ch","objectives":[{"id":"o1","type":"visit","maps":["map-customs"]}]},
              {"id":"p2","story":true,"chapter":"ch","unlockedBy":[["p1","completed"]],"objectives":[
                {"id":"o2","type":"condition","kind":"Quest","target":"p3","states":{{{states}}} }]},
              {"id":"p3","story":true,"chapter":"ch","unlockedBy":[["p1","completed"]],"objectives":[
                {"id":"o3","type":"visit","maps":["map-customs"],"place":{"map":"map-customs","zone":"z","center":[10,0,20]}},
                {"id":"o3-plant","type":"plantItem","items":["item-beacon"],"count":2,"maps":["map-customs"]}]},
              {"id":"p4","story":true,"chapter":"ch","unlockedBy":[["p1","completed"]],"objectives":[
                {"id":"o4","type":"visit","maps":["map-customs"],"place":{"map":"map-customs","zone":"z4","center":[50,0,20]}}]},
              {"id":"p5","story":true,"chapter":"ch","objectives":[{"id":"o5","type":"condition","kind":"Quest","target":"p4","states":["completed"]}]},
              {"id":"p6","story":true,"chapter":"ch","objectives":[{"id":"o6","type":"condition","kind":"Quest","target":"p4","states":["started"]},
                {"id":"o6b","type":"visit","maps":["map-customs"]}]}
            ]}
            """, GameMode.Pve);
        Assert.Null(corrections.Problem);
        return new GameData
        {
            Mode = GameMode.Pve, Language = "en", Maps = maps.Maps, MapDefinitions = maps.MapDefinitions,
            Tasks = corrections.Tasks, Traders = maps.Traders, CheckedAt = new DateTimeOffset(At),
        };
    }

    private static StoryView Story(GameData data, StoryPartState second = StoryPartState.Active, StoryPartState third = StoryPartState.ProbablyStarted,
        int days = 0, StoryPartState fourth = StoryPartState.NotStarted) =>
        StoryProgress.View(data, new Dictionary<string, StoryRecord>
        {
            ["ch"] = new(At, new Dictionary<string, StoryPartState>
            {
                ["p1"] = StoryPartState.Done, ["p2"] = second, ["p3"] = third, ["p4"] = fourth, ["p5"] = StoryPartState.Active, ["p6"] = StoryPartState.Active,
            }),
        }, NoQuests, new Dictionary<string, DateTime>(), [], At.AddDays(days));

    [Theory]
    [InlineData("""["started"]""", 0)]
    [InlineData("""["started","failed"]""", 0)]
    [InlineData("""["started"]""", 8)]
    public void A_probably_started_part_an_active_one_waits_for_is_listed_as_waiting(string states, int days)
    {
        var data = Data(states);
        var story = Story(data, days: days);
        var quests = StoryProgress.WithActive(data, NoQuests, story);
        Assert.Equal((QuestState.Active, (int?)2, false), (quests["p3"].State, quests["p3"].WaitsForPart, quests["p3"].CanBeWorkedOn));
        Assert.True(quests["p2"].CanBeWorkedOn);
        var note = story.Note(data, quests, data.Tasks["p3"])!;
        Assert.Equal((Words, days >= 7), (note.Part, note.Stale));
        Assert.Contains("From your screenshot", note.Line, StringComparison.Ordinal);
        Assert.Equal(Words, QuestList.Details(data, null, NoQuests, "p3", story: story)!.State);
        Assert.Contains(Words, QuestCards.Build(data, quests, "p3", story: story)!.Status, StringComparison.Ordinal);
        // The same where the states were resolved before.
        Assert.Equal(2, StoryProgress.WithActive(data, quests, story)["p3"].WaitsForPart);
    }

    [Fact]
    public void It_waits_only_while_the_other_part_is_active_and_nothing_shows_it_started()
    {
        var data = Data();
        int? Waits(StoryView story, params QuestStatus[] log) =>
            StoryProgress.WithActive(data, log.ToDictionary(q => q.QuestId), story).GetValueOrDefault("p3")?.WaitsForPart;
        Assert.Equal(2, Waits(Story(data)));
        foreach (var over in new[] { StoryPartState.Done, StoryPartState.Failed, StoryPartState.NotStarted, StoryPartState.Unread })
        {
            var story = Story(data, over);
            Assert.Null(Waits(story));
            Assert.Equal("Probably started · not on the screen", story.Note(data, StoryProgress.WithActive(data, NoQuests, story), data.Tasks["p3"])!.Part);
        }
        Assert.Null(Waits(Story(data, third: StoryPartState.Active)));
        // The logs win: the other part over, or this one started.
        Assert.Null(Waits(Story(data), new QuestStatus("p2", QuestState.Completed, ObservationSource.Log, At)));
        Assert.Null(Waits(Story(data), new QuestStatus("p3", QuestState.Active, ObservationSource.Log, At)));
    }

    [Fact]
    public void Another_objective_or_a_wait_for_a_completion_makes_no_part_wait()
    {
        var data = Data();
        Assert.True(StoryProgress.WithActive(data, NoQuests, Story(data, fourth: StoryPartState.ProbablyStarted))["p4"].CanBeWorkedOn);
        Assert.False(StoryProgress.WithActive(data, NoQuests, Story(data, fourth: StoryPartState.ProbablyStarted))["p3"].CanBeWorkedOn);
    }

    [Fact]
    public void Plans_list_a_waiting_part_last_with_its_words_and_count_bring_and_suggest_nothing_for_it()
    {
        var data = Data();
        var story = Story(data);
        var quests = StoryProgress.WithActive(data, NoQuests, story);
        var active = quests.Values.Where(q => q.State == QuestState.Active).Select(q => q.QuestId).ToList();
        var waiting = StoryProgress.Waiting(quests);
        Assert.Equal(["p3"], waiting.Keys);
        var plan = Assert.Single(Planning.Suggest(data, active, story: story, waiting: waiting));
        Assert.DoesNotContain(plan.Finish.Concat(plan.Progress), q => q.QuestId == "p3");
        Assert.Empty(plan.Requirements);
        var none = new HashSet<string>();
        var row = Planning.Sections(plan, none).Progress[^1];
        Assert.Equal(("p3", Words, true), (row.QuestId, row.Synopsis, row.Waiting));
        Assert.Equal("p3", Assert.Single(Planning.Sections(plan, new HashSet<string> { "p3" }).Picks).QuestId);
        Assert.Equal("p3", Planning.Sections(plan, new HashSet<string> { "p6" }).Progress[^1].QuestId);
        Assert.True(Planning.CanMark([plan], [], plan.NormalizedName, "p3"));
        // Alone, it suggests no map, and the map's own plan still lists it.
        Assert.Empty(Planning.Suggest(data, ["p3"], story: story, waiting: waiting));
        Assert.Equal("p3", Assert.Single(Planning.PlanFor(data, ["p3"], "customs", story: story, waiting: waiting)!.Waiting).QuestId);
        // Once it can start it is work like any other.
        Assert.NotEmpty(Assert.Single(Planning.Suggest(data, ["p3"], story: story)).Requirements);
    }

    [Fact]
    public async Task In_the_session_it_has_a_row_without_a_distance_and_its_places_show_only_while_it_is_open()
    {
        var data = Data();
        await using var rig = new SessionRig(At.AddHours(-1), (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = _ => data, Clock = () => At, Zone = TimeZoneInfo.Utc,
        });
        rig.Log("Session mode: Pve", At.AddMinutes(-1));
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Mode == GameMode.Pve, "the story catalogue");
        await rig.Session.SelectMapAsync("customs");
        StoryChapterReading Reading(StoryPartState second) => new("ch",
            [StoryPartState.Done, second, StoryPartState.ProbablyStarted, StoryPartState.NotStarted, StoryPartState.NotStarted, StoryPartState.NotStarted]);
        await rig.Session.TakeStoryAsync(Reading(StoryPartState.Active), At);
        var s = rig.Snapshot;
        Assert.Empty(s.Plan);
        Assert.Equal("p3", Assert.Single(s.MapPlan!.Waiting).QuestId);
        Assert.Empty(s.MapPlan.Requirements);
        var row = Assert.Single(RaidRows.Of(s.Objectives, s.MapPlan, new HashSet<string>(), s.AnyMap, _ => RaidInstead.Anywhere).Progress);
        Assert.Equal(new RaidRow("p3", row.Name, row.Kind, Words, null, RaidInstead.Nothing), row);
        bool Drawn(MapContent? content) => content!.Markers.Any(m => m.Group == "p3");
        Assert.False(Drawn(StoryProgress.OnMap(s.Content, s.Quests, open: null)));
        Assert.True(Drawn(StoryProgress.OnMap(s.Content, s.Quests, open: "p3")));

        await rig.Session.TakeStoryAsync(Reading(StoryPartState.Done), At);
        s = rig.Snapshot;
        Assert.Contains(Assert.Single(s.Plan).Finish, q => q.QuestId == "p3");
        Assert.True(Drawn(StoryProgress.OnMap(s.Content, s.Quests, open: null)));
    }

    [Fact]
    public void The_corrections_file_s_waiting_parts_are_found()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        var corrections = QuestCorrections.Apply(new Dictionary<string, ApiTask>(),
            File.ReadAllText(Path.Combine(root!.FullName, "data", "quest-corrections.json")), GameMode.Pve);
        var data = new GameData
        {
            Mode = GameMode.Pve, Language = "en", Maps = new Dictionary<string, ApiMap>(), MapDefinitions = [], Tasks = corrections.Tasks,
            Traders = new Dictionary<string, ApiTrader>(), CheckedAt = new DateTimeOffset(At),
        };
        var pairs = new List<string>();
        foreach (var chapter in GameSession.StoryCandidates(data))
            for (var i = 0; i < chapter.Parts.Count; i++)
            {
                var parts = chapter.Parts.ToDictionary(p => p.Id, p => p.Id == chapter.Parts[i].Id ? StoryPartState.Active : StoryPartState.ProbablyStarted);
                var story = StoryProgress.View(data, new Dictionary<string, StoryRecord> { [chapter.Id] = new(At, parts) }, NoQuests,
                    new Dictionary<string, DateTime>(), [], At);
                var quests = StoryProgress.WithActive(data, NoQuests, story);
                pairs.AddRange(chapter.Parts.Select((p, n) => (p.Id, Number: n + 1)).Where(p => quests[p.Id].WaitsForPart == i + 1)
                    .Select(p => $"{chapter.Name} {i + 1}→{p.Number}"));
            }
        Assert.Equal(
        [
            "Falling Skies 4→5", "Falling Skies 6→7", "Falling Skies 8→9", "Falling Skies 10→11", "Falling Skies 12→13",
            "The Ticket 12→13", "The Ticket 18→19", "The Ticket 33→34", "Batya 16→17", "Batya 24→25", "The Labyrinth 2→3", "The Unheard 9→10",
        ], pairs);
    }
}
