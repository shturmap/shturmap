#if DEVTOOLS
using System.Text.Json.Nodes;
using Shturmap.Core.Logs;
using Shturmap.Core.Maps;
using Shturmap.Core.Quests;
using Shturmap.Core.Raid;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Install;
using Shturmap.Game.Screenshots;
using Shturmap.Session.Dev;

namespace Shturmap.Session.Tests;

// F11 in a developer build (docs/DESIGN.md §8, "Developer aids", *Requests*): the folder, the request's file, and a state
// that holds to the diagnostics' privacy rules. Everything here is made up.
public sealed class DevRequestTests : IDisposable
{
    private const string Profile = @"C:\Users\Jane Doe";
    private const string ProfileId = "5f2a9c1e8b7d6a4f3e2d1c0b";
    private const string NoteText = "Meet at the old gas station with the flare";
    private static readonly DateTime At = new(2026, 1, 1, 12, 0, 0);

    private readonly string _root = Directory.CreateTempSubdirectory("shturmap-request-").FullName;

    public void Dispose() => Directory.Delete(_root, true);

    private static ApiTask Quest(string id, string name, ApiStory? story = null) =>
        new(id, name, null, null, null, 0, false, false, null, null, null, false, null,
            [new ApiObjective("o-" + id, "findItem", "Find the thing", false, null, null, null, 1, null, null, null, null, null, false)], null, story);

    private static SessionSnapshot Snapshot()
    {
        var data = new GameData
        {
            Mode = GameMode.Pve, Language = "en", Maps = new Dictionary<string, ApiMap>(), Traders = new Dictionary<string, ApiTrader>(),
            ItemNames = new Dictionary<string, string>(), MapDefinitions = [], CheckedAt = new DateTimeOffset(At),
            Tasks = new[]
            {
                Quest("ch", "Long Road", new ApiStory(null, ["p1", "p2"])), Quest("p1", "Copper Antenna", new ApiStory("ch", null)),
                Quest("p2", "Blue Door", new ApiStory("ch", null)), Quest("q1", "Lamp Room"),
            }.ToDictionary(t => t.Id),
        };
        var install = new InstallCandidate(InstallKind.Steam, Profile + @"\Games\EFT\build", Profile + @"\Games\EFT\build\Logs", null, "Steam library", null);
        return new SessionSnapshot
        {
            Data = data,
            Mode = GameMode.Pve,
            Map = new MapIdentity("m1", "woods", "Woods", null, "Woods"),
            Locations = new GameLocations(install, [install], Profile + @"\Documents\Screenshots", Profile + @"\AppData\Roaming"),
            ChosenGameFolder = Profile + @"\Games\EFT",
            Raid = new RaidState { RaidId = ProfileId },
            Quests = new Dictionary<string, QuestStatus> { ["p2"] = new("p2", QuestState.Active, ObservationSource.Log, null) },
            Story = new StoryView(new Dictionary<string, StoryChapterState>
            {
                ["ch"] = new(StoryFreshness.Fresh, new StoryRecord(At, new Dictionary<string, StoryPartState> { ["p1"] = StoryPartState.Done }), TimeSpan.Zero, 0, false),
            }),
            PicksByMap = new Dictionary<string, IReadOnlySet<string>> { ["woods"] = new HashSet<string> { "q1" }, ["customs"] = new HashSet<string>() },
            QuestNotes = new Dictionary<string, IReadOnlyList<QuestNote>> { ["q1"] = [new QuestNote("aaaa0001", new DateTimeOffset(At), NoteText)] },
        };
    }

    private static JsonObject State(params string[] log)
    {
        var s = Snapshot();
        var view = new DevRequestView
        {
            View = "Quests", Floor = "Ground", Zoom = 1.23456, Quest = "p1", Expanded = ["done objectives (2)"], Raid = "Not in a raid",
            Details = QuestList.Details(s.Data!, null, s.Quests, "p1", s.Ticks, s.Story),
        };
        return DevRequest.StateOf(s, view, At, "0.1.0+abc1234", "dev build",
            Diagnostics.Build(s, "0.1.0+abc1234", "Windows 11 (10.0.26200)", "dev build", log, At, Profile),
            Enumerable.Range(1, 9).Select(n => $"reading-{n}.png.txt"), log, Profile);
    }

    [Fact]
    public void The_state_names_what_was_shown_with_ids()
    {
        var state = State("one line");
        Assert.Equal("p1", (string?)state["quest"]!["id"]);
        // As the window names a story step.
        Assert.Equal("Long Road · part 1", (string?)state["quest"]!["name"]);
        Assert.Equal("p1", (string?)state["details"]!["id"]);
        Assert.Equal("o-p1", (string?)state["details"]!["objectives"]![0]!["id"]);
        Assert.Equal("woods", (string?)state["map"]!["key"]);
        Assert.Equal("Lamp Room", (string?)state["marked"]!["woods"]![0]!["name"]);
        Assert.Null(state["marked"]!["customs"]);
        Assert.Equal("ch", (string?)state["story"]!["id"]);
        Assert.Equal(["Done", null], state["story"]!["parts"]!.AsArray().Select(p => (string?)p!["read"]));
        Assert.Equal([null, "Active"], state["story"]!["parts"]!.AsArray().Select(p => (string?)p!["state"]));
        Assert.Equal(DevRequest.LastReadings, state["lastReadings"]!.AsArray().Count);
        Assert.Contains("Mode: Pve", state["diagnostics"]!.AsArray().Select(l => (string?)l));
        Assert.DoesNotContain("one line", state["diagnostics"]!.AsArray().Select(l => (string?)l));
        Assert.Equal(["one line"], state["log"]!.AsArray().Select(l => (string?)l));
    }

    [Fact]
    public void The_log_is_its_last_lines()
    {
        var log = State([.. Enumerable.Range(1, 80).Select(n => $"line {n}")])["log"]!.AsArray();
        Assert.Equal(DevRequest.LogLines, log.Count);
        Assert.Equal("line 80", (string?)log[^1]);
    }

    [Fact]
    public void The_state_has_no_account_id_path_or_note()
    {
        var folder = Request($@"Logs: {Profile}\Games\EFT\build\Logs", $"profile {ProfileId} joined").Save(_root, "Words");
        var saved = File.ReadAllText(Path.Combine(folder, DevRequest.StateFile)) + File.ReadAllText(Path.Combine(folder, DevRequest.RequestFile));
        Assert.DoesNotContain("Jane", saved);
        Assert.DoesNotContain(ProfileId, saved);
        Assert.DoesNotContain("gas station", saved);
        Assert.Contains("profile <id> joined", saved);
        Assert.Contains("%USERPROFILE%", saved);
    }

    [Fact]
    public void A_request_is_a_folder_of_its_own_with_the_words_first()
    {
        var first = Request().Save(_root, "  The door's map is missing.\r\nIt is Woods.  ");
        Assert.Equal(Path.Combine(_root, "2026-01-01 12-00-00"), first);
        Assert.Equal([DevRequest.RequestFile, DevRequest.StateFile, DevRequest.PictureFile], Directory.GetFiles(first).Select(Path.GetFileName).Order());
        Assert.Equal([1, 2, 3], File.ReadAllBytes(Path.Combine(first, DevRequest.PictureFile)));
        Assert.NotNull(JsonNode.Parse(File.ReadAllText(Path.Combine(first, DevRequest.StateFile))));
        var text = File.ReadAllText(Path.Combine(first, DevRequest.RequestFile)).ReplaceLineEndings("\n");
        Assert.StartsWith("# Shturmap request\n\nThe door's map is missing.\nIt is Woods.\n\n## What was shown\n\n- Taken: 2026-01-01 12:00:00\n", text);
        Assert.Contains("- View: Quests, Pve\n- Map: Woods, Ground\n", text);
        Assert.Contains("(p1)\n", text);
        Assert.DoesNotContain("Opened in it", text);
        Assert.Contains("- window.png: ", text);
        Assert.Contains("- state.json: ", text);
        // Another within the same second keeps the first.
        Assert.Equal(first + " (2)", Request().Save(_root, "Again"));
        Assert.Equal(first + " (3)", Request().Save(_root, "And again"));
        Assert.Equal("Shturmap request: " + first, DevRequest.ClipboardLine(first));
    }

    private static DevRequest Request(params string[] log) => new(At, [1, 2, 3], State(log));

    [Fact]
    public void Without_game_data_there_is_still_a_state()
    {
        var state = DevRequest.StateOf(new SessionSnapshot(), new DevRequestView { View = "Plan" }, At, "0.1.0", "dev build", "", [], [], null);
        Assert.Null(state["quest"]);
        Assert.Contains("- View: Plan", DevRequest.Text("Words", state));
    }

    [Theory]
    [InlineData("request press", "press", "")]
    [InlineData("request write The map is missing\\nfor this step", "write", "The map is missing\nfor this step")]
    [InlineData("request save", "save", "")]
    [InlineData("request cancel", "cancel", "")]
    public void The_script_step_reads(string line, string act, string text)
    {
        var (steps, errors) = DevScript.Parse(line);
        Assert.Empty(errors);
        Assert.Equal((act, text), DevScript.RequestOf(Assert.Single(steps)));
    }

    [Theory]
    [InlineData("request")]
    [InlineData("request write")]
    [InlineData("request send")]
    public void The_script_step_refuses(string line) => Assert.Single(DevScript.Parse(line).Errors);
}
#endif
