using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;
using Shturmap.Map;

namespace Shturmap.Session.Tests;

public sealed class StoryActiveTests
{
    private static readonly DateTime At = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Utc);

    private static GameData Data()
    {
        var maps = SessionRig.Data(GameMode.Pve);
        var corrections = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), """
            {"format":1,"run":1,"facts":[],"retired":[],"quests":[
              {"id":"test-chapter","story":true,"name":"Copper Trail","steps":["test-part","test-later"]},
              {"id":"test-part","story":true,"chapter":"test-chapter","objectives":[
                {"id":"test-placed","type":"visit","maps":["map-customs"],
                 "place":{"map":"map-customs","zone":"test-zone","center":[10,0,20]}},
                {"id":"test-unplaced","type":"visit","maps":["map-customs"]}]},
              {"id":"test-later","story":true,"chapter":"test-chapter","objectives":[
                {"id":"test-later-objective","type":"visit","maps":["map-customs"]}]}
            ]}
            """, GameMode.Pve);
        Assert.Null(corrections.Problem);
        return new GameData
        {
            Mode = GameMode.Pve, Language = "en", Maps = maps.Maps, MapDefinitions = maps.MapDefinitions,
            Tasks = corrections.Tasks, Traders = maps.Traders, CheckedAt = new DateTimeOffset(At),
        };
    }

    private static StoryChapterReading Reading(StoryPartState state = StoryPartState.Active) => new("test-chapter", [state, StoryPartState.NotStarted])
    {
        ObjectiveWords = new Dictionary<string, string> { ["test-placed"] = "Locate the copper test beacon" },
    };

    // The pictures of where a chapter starts fold away once the part, or for the chapter any part, has begun.
    [Theory]
    [InlineData(StoryPartState.NotStarted, false)]
    [InlineData(StoryPartState.Active, true)]
    [InlineData(StoryPartState.ProbablyStarted, true)]
    [InlineData(StoryPartState.Done, true)]
    public void A_chapters_start_is_behind_the_player_once_its_part_has_begun(StoryPartState state, bool begun)
    {
        var data = Data();
        var none = new Dictionary<string, QuestStatus>();
        var record = StoryProgress.Take(data, Reading(state), null, At)!.Record;
        var story = StoryProgress.View(data, new Dictionary<string, StoryRecord> { ["test-chapter"] = record }, none, new Dictionary<string, DateTime>(), [], At);
        Assert.Equal((begun, begun, false), (Begun("test-part"), Begun("test-chapter"), Begun("test-later")));
        Assert.False(QuestList.Details(data, null, none, "test-part")!.Begun);
        // The logs alone show it too.
        Assert.True(QuestList.Details(data, null, new Dictionary<string, QuestStatus>
            { ["test-part"] = new("test-part", QuestState.Active, ObservationSource.Log, At) }, "test-chapter")!.Begun);

        bool Begun(string quest) => QuestList.Details(data, null, none, quest, story: story)!.Begun;
    }

    [Theory]
    [InlineData(0, StoryPartState.Active)]
    [InlineData(8, StoryPartState.Active)]
    [InlineData(0, StoryPartState.ProbablyStarted)]
    [InlineData(8, StoryPartState.ProbablyStarted)]
    public void Active_parts_count_in_plans_and_only_objectives_with_places_get_marks(int days, StoryPartState state)
    {
        var data = Data();
        var record = StoryProgress.Take(data, Reading(state), null, At)!.Record;
        var story = StoryProgress.View(data, new Dictionary<string, StoryRecord> { ["test-chapter"] = record },
            new Dictionary<string, QuestStatus>(), new Dictionary<string, DateTime>(), [], At.AddDays(days));
        var active = StoryProgress.WithActive(data, new Dictionary<string, QuestStatus>(), story).Values.Where(q => q.State == QuestState.Active).Select(q => q.QuestId).ToList();
        var plan = Assert.Single(Planning.Suggest(data, active, story: story));
        var part = Assert.Single(plan.Finish.Concat(plan.Progress));
        Assert.Equal("test-part", part.QuestId);
        Assert.Equal("Copper Trail · Locate the copper test beacon", part.Name);
        Assert.Empty(part.Synopsis);
        Assert.Contains("From your screenshot", Planning.StoryLine(data, part.QuestId, story));
        Assert.Equal(days >= 7, Planning.StoryLine(data, part.QuestId, story).Contains("Possibly out of date", StringComparison.OrdinalIgnoreCase));
        var map = MapContentBuilder.Build(data, "map-customs", active, new HashSet<string>());
        Assert.Equal(2, map.Objectives.Count);
        var mark = Assert.Single(map.Markers.Where(m => m.Group == "test-part"));
        Assert.Contains("test-placed", mark.Id);
        Assert.Empty(map.Objectives.Single(o => o.Objective.Id == "test-unplaced").Places);
        Assert.DoesNotContain(map.Markers, m => m.Group == "test-later");
    }

    // Without a screenshot's words the part's name is its number: the row says what is open, as the objective reads
    // everywhere else.
    [Fact]
    public void A_part_without_read_words_says_what_is_open_on_its_row()
    {
        var data = Data();
        var plan = Assert.Single(Planning.Suggest(data, ["test-part"], story: StoryView.None));
        var row = Assert.Single(plan.Finish.Concat(plan.Progress));
        Assert.Equal(GameSession.ObjectiveText(data.Tasks["test-part"].Objectives![0], optional: false, data, data.Tasks["test-part"]), row.Synopsis);
        Assert.NotEmpty(row.Synopsis);
    }

    [Theory]
    [InlineData("Ü")]
    [InlineData("[3")]
    [InlineData("O")]
    [InlineData("□")]
    [InlineData("0")]
    public void Stored_objective_words_are_cleaned_for_titles_cards_and_plan_rows(string glyph)
    {
        var data = Data();
        const string words = "Locate the copper test beacon";
        // A record from an older build, without going through a new screenshot reading.
        var record = new StoryRecord(At, new Dictionary<string, StoryPartState> { ["test-part"] = StoryPartState.Active })
        {
            ObjectiveWords = new Dictionary<string, string> { ["test-placed"] = glyph + " " + words },
        };
        var story = StoryProgress.View(data, new Dictionary<string, StoryRecord> { ["test-chapter"] = record },
            new Dictionary<string, QuestStatus>(), new Dictionary<string, DateTime>(), [], At);
        Assert.Equal(words, story.Words(data, data.Tasks["test-part"], "test-placed"));
        Assert.Equal("Copper Trail · " + words, story.Name(data, data.Tasks["test-part"]));
        var card = QuestCards.Build(data, new Dictionary<string, QuestStatus>(), "test-part", story: story)!;
        Assert.Equal(words, card.Objectives.Single(o => o.ObjectiveId == "test-placed").Text);
        var plan = Assert.Single(Planning.Suggest(data, ["test-part"], story: story));
        var row = Assert.Single(plan.Finish.Concat(plan.Progress));
        Assert.Equal("Copper Trail · " + words, row.Name);
        Assert.Empty(row.Synopsis);
    }

    [Theory]
    [InlineData(StoryPartState.Active)]
    [InlineData(StoryPartState.ProbablyStarted)]
    public async Task A_reading_reaches_the_sessions_plan_map_and_raid_candidates_and_undo_removes_it(StoryPartState state)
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
        await rig.Session.TakeStoryAsync(Reading(state), At);
        var undo = rig.Said[^1].StoryUndo!;
        Assert.Equal(1, rig.Snapshot.ActiveQuestCount);
        Assert.Contains(rig.Snapshot.Plan.SelectMany(p => p.Finish.Concat(p.Progress)), q => q.QuestId == "test-part");
        Assert.Contains(rig.Snapshot.Content!.Markers, m => m.Group == "test-part" && m.Label.Contains("copper test beacon", StringComparison.Ordinal));
        var objective = rig.Snapshot.Objectives.Single(o => o.ObjectiveId == "test-placed");
        Assert.Equal("Locate the copper test beacon", objective.Text);
        Assert.True(objective.HasPlace);
        var nearest = new RaidDetails();
        Assert.Equal("test-part", nearest.Decide([new RaidCandidate(objective.QuestId, objective.ObjectiveId, 20, 0, 0)], new HashSet<string>())?.Quest);
        var pane = nearest.View(new RaidPaneFacts(Running: true, Open: true, Located: true, MarkedHere: null, Marked: null));
        Assert.Equal(new QuestTab("test-part", null, true, Next: true), Assert.Single(QuestTabs.InRaid([], pane, done: false)));
        Assert.True(await rig.Session.UndoStoryAsync(undo.Id));
        Assert.Equal(0, rig.Snapshot.ActiveQuestCount);
        Assert.Empty(rig.Snapshot.Plan);
        Assert.DoesNotContain(rig.Snapshot.Content!.Markers, m => m.Group == "test-part");
    }
}
