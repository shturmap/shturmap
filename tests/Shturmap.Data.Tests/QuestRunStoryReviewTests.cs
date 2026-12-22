using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The maps a review read in the wiki's guides (quest-run story-review and story-check): every id, name and number is made up.
public sealed class QuestRunStoryReviewTests
{
    private const string Chapter = "aaaaaaaaaaaaaaaaaaaa0001", Part = "aaaaaaaaaaaaaaaaaaaa0002", Other = "aaaaaaaaaaaaaaaaaaaa0003",
        Yard = "aaaaaaaaaaaaaaaaaaaa0101", Pier = "aaaaaaaaaaaaaaaaaaaa0102", Bolt = "aaaaaaaaaaaaaaaaaaaa0201", Nut = "aaaaaaaaaaaaaaaaaaaa0202",
        Find = "aaaaaaaaaaaaaaaaaaaa1001", Gate = "aaaaaaaaaaaaaaaaaaaa1002", Door = "aaaaaaaaaaaaaaaaaaaa1003", Kills = "aaaaaaaaaaaaaaaaaaaa1004",
        Pay = "aaaaaaaaaaaaaaaaaaaa1005";

    // Part 1: a find without a map whose item the wiki's line got wrong; a visit the wiki's link put on the wrong map, its
    // place kept aside; a visit a model placed at another one's zone. Part 2: kills and money without a map; a hand-over.
    private static string File(int run = 7) => string.Join("\r\n",
        $"{{\"format\":1,\"run\":{run},\"facts\":[",
        "],\"quests\":[",
        $"  {{\"id\":\"{Chapter}\",\"name\":\"Long Road\",\"story\":true,\"steps\":[\"{Part}\",\"{Other}\"],\"objectives\":[],\"wiki\":{{\"page\":7001,\"rev\":7101}}}},",
        $"  {{\"id\":\"{Part}\",\"name\":\"\",\"story\":true,\"chapter\":\"{Chapter}\",\"objectives\":["
            + $"{{\"id\":\"{Find}\",\"type\":\"findItem\",\"items\":[\"{Bolt}\"],\"maps\":[],\"zones\":[],\"place\":null,\"other\":{{\"items\":[\"{Nut}\"]}}}},"
            + $"{{\"id\":\"{Gate}\",\"type\":\"visit\",\"items\":[],\"maps\":[\"{Pier}\"],\"zones\":[\"gate\"],\"place\":null,"
            + $"\"other\":{{\"maps\":[\"{Yard}\"],\"place\":{{\"map\":\"{Yard}\",\"zone\":\"gate\",\"center\":[1,2,3]}}}}}},"
            + $"{{\"id\":\"{Door}\",\"type\":\"visit\",\"items\":[],\"maps\":[\"{Yard}\"],\"zones\":[\"door\"],\"place\":{{\"map\":\"{Yard}\",\"zone\":\"gate\",\"center\":[1,2,3],\"by\":\"model\"}}}}]}},",
        $"  {{\"id\":\"{Other}\",\"name\":\"\",\"story\":true,\"chapter\":\"{Chapter}\",\"objectives\":["
            + $"{{\"id\":\"{Kills}\",\"type\":\"shoot\",\"items\":[],\"maps\":[],\"zones\":[]}},"
            + $"{{\"id\":\"{Pay}\",\"type\":\"giveItem\",\"items\":[\"{Bolt}\"],\"maps\":[],\"zones\":[]}}]}}",
        "],\"retired\":[],\"briefs\":[",
        "],\"pictures\":[",
        "]}",
        "");

    private static readonly string[] Reviews =
    [
        $$"""{"objective":"{{Find}}","items":"game","maps":["{{Yard}}"],"page":7002,"rev":7102,"by":["wiki","game"]}""",
        $$"""{"objective":"{{Gate}}","maps":["{{Yard}}"],"page":7001,"rev":7101,"by":["wiki","game"]}""",
        $$"""{"objective":"{{Door}}","maps":["{{Pier}}"],"page":7001,"rev":7101,"by":["wiki"]}""",
        "",
        $$"""{"objective":"{{Kills}}","reason":"anywhere","page":7001,"rev":7101,"by":["wiki"]}""",
    ];

    private static IReadOnlyList<JsonObject> Quests(string json) => QuestCorrections.Parse(json).Quests;

    private static JsonObject Objective(IEnumerable<JsonObject> quests, string id) =>
        quests.SelectMany(q => q["objectives"]!.AsArray()).Select(o => o!.AsObject()).Single(o => o["id"]!.GetValue<string>() == id);

    [Fact]
    public void An_objective_done_at_a_place_without_a_map_is_open_until_a_map_or_a_reason_is_reviewed()
    {
        Assert.Equal([("Long Road \u00b7 part 1", Find, "findItem"), ("Long Road \u00b7 part 2", Kills, "shoot")], QuestRunStoryReview.Open(Quests(File())));
        Assert.Empty(QuestRunStoryReview.Open(Quests(QuestRunStoryReview.Apply(File(), Reviews).Json)));
    }

    // A note to read is got somewhere; a level, a loyalty or another quest is done nowhere on a map.
    [Theory]
    [InlineData("condition", "CompletableItem", true)]
    [InlineData("useItem", null, true)]
    [InlineData("condition", "TraderLoyalty", false)]
    [InlineData("condition", "Quest", false)]
    [InlineData("condition", "GlobalVariableValue", false)]
    [InlineData("giveItem", null, false)]
    public void What_is_done_at_a_place_is_told_by_its_type_and_kind(string type, string? kind, bool open)
    {
        var quests = Quests(File());
        var kills = Objective(quests, Kills);
        (kills["type"], kills["kind"]) = (type, kind);
        Assert.Equal(open, QuestRunStoryReview.Open(quests).Any(o => o.Objective == Kills));
    }

    [Fact]
    public void Reviews_set_maps_places_items_and_reasons_and_touch_only_their_quests_lines()
    {
        var (json, changed) = QuestRunStoryReview.Apply(File(), Reviews);
        Assert.Equal(4, changed);
        var document = QuestCorrections.Parse(json);
        Assert.Equal(8, document.Run);
        var find = Objective(document.Quests, Find);
        Assert.Equal(($"[\"{Nut}\"]", $"[\"{Yard}\"]"), (find["items"]!.ToJsonString(), find["maps"]!.ToJsonString()));
        Assert.Null(find["other"]);
        Assert.Equal("{\"page\":7002,\"rev\":7102,\"by\":[\"wiki\",\"game\"]}", find["review"]!.ToJsonString());
        // The place the wrong map had pushed aside is back; the map that gave way stands in its stead.
        var gate = Objective(document.Quests, Gate);
        Assert.Equal("gate", gate["place"]!["zone"]!.GetValue<string>());
        Assert.Equal($"{{\"maps\":[\"{Pier}\"]}}", gate["other"]!.ToJsonString());
        // A model's guess on the map that gave way is no place any more.
        var door = Objective(document.Quests, Door);
        Assert.Null(door["place"]);
        Assert.Null(door["other"]!["place"]);
        Assert.Equal("anywhere", Objective(document.Quests, Kills)["review"]!["reason"]!.GetValue<string>());

        var (before, after) = (File().Split('\n'), json.Split('\n'));
        Assert.Equal(before.Length, after.Length);
        Assert.Equal([0, 3, 4], Enumerable.Range(0, before.Length).Where(i => before[i] != after[i]));

        // The app: the maps are the objective's, and any map is known to do for the kills.
        var tasks = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), json, GameMode.Pve).Tasks;
        Assert.Equal([Yard], tasks[Part].Objectives![0].Maps!);
        Assert.Null(tasks[Part].Objectives![0].NoMap);
        Assert.Equal(NoMapReason.Anywhere, tasks[Other].Objectives![0].NoMap);
    }

    [Theory]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa9999","reason":"made","page":1,"rev":1,"by":["wiki"]}""", "no such story objective")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","maps":["aaaaaaaaaaaaaaaaaaaa0999"],"page":1,"rev":1,"by":["wiki"]}""", "is the id right")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","reason":"somewhere","page":1,"rev":1,"by":["wiki"]}""", "unknown reason")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","reason":"made","by":["wiki"]}""", "no wiki page")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","reason":"made","page":1,"rev":1,"by":["me"]}""", "by is a list")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","reason":"made","maps":["aaaaaaaaaaaaaaaaaaaa0101"],"page":1,"rev":1,"by":["wiki"]}""", "not both")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1002","reason":"made","page":1,"rev":1,"by":["wiki"]}""", "it has a map")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1002","items":"game"}""", "no other items")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1002","maps":[],"page":1,"rev":1,"by":["wiki"]}""", "only a hand-over's")]
    [InlineData("""{"item":"aaaaaaaaaaaaaaaaaaaa0202","name":""}""", "a name, a page")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","maps":["aaaaaaaaaaaaaaaaaaaa0101"],"keys":["x"],"page":1,"rev":1,"by":["wiki"]}""", "wrong shape")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","count":"game"}""", "no other count")]
    [InlineData("""{"chapter":"aaaaaaaaaaaaaaaaaaaa0002","guides":[{"page":1,"rev":1}]}""", "no such chapter")]
    [InlineData("""{"chapter":"aaaaaaaaaaaaaaaaaaaa0001","guides":[{"page":1}]}""", "pages and revisions")]
    [InlineData("""{"objective":"aaaaaaaaaaaaaaaaaaaa1001","quote":"words","page":1,"rev":1}""", "unknown field")]
    public void A_bad_review_line_refuses_the_file(string line, string why) =>
        Assert.Contains(why, Assert.ThrowsAny<JsonException>(() => QuestRunStoryReview.Apply(File(), [line])).Message);

    [Fact]
    public void A_later_run_keeps_the_reviews_whose_objectives_are_the_same_and_names_the_others()
    {
        var published = Quests(QuestRunStoryReview.Apply(File(), Reviews).Json);
        // The run reads the same sources again, now with the game's item; the door's zone is another; a source maps the kills.
        var run = Quests(File());
        Objective(run, Find)["items"] = new JsonArray(Nut);
        Objective(run, Door)["zones"] = new JsonArray("other_door");
        Objective(run, Kills)["maps"] = new JsonArray(Pier);

        var notes = QuestRunStoryReview.Carry(run, published);

        Assert.Equal($"[\"{Yard}\"]", Objective(run, Find)["maps"]!.ToJsonString());
        Assert.Equal("gate", Objective(run, Gate)["place"]!["zone"]!.GetValue<string>());
        Assert.NotNull(Objective(run, Gate)["review"]);
        Assert.Null(Objective(run, Door)["review"]);
        Assert.Equal($"[\"{Pier}\"]", Objective(run, Kills)["maps"]!.ToJsonString());
        Assert.Equal(2, notes.Count);
        Assert.Contains(notes, n => n.Contains(Door, StringComparison.Ordinal) && n.Contains("read the wiki again", StringComparison.Ordinal));
        Assert.Contains(notes, n => n.Contains(Kills, StringComparison.Ordinal));
    }

    // A hand-over the wiki's line put on a map it only speaks of, with a class read as its count; and the chapter's guide.
    [Fact]
    public void A_map_only_spoken_of_is_taken_away_a_count_put_right_and_a_guide_watched_and_a_run_keeps_all_three()
    {
        var file = File().Replace($"\"id\":\"{Pay}\",\"type\":\"giveItem\",\"items\":[\"{Bolt}\"],\"maps\":[]",
            $"\"id\":\"{Pay}\",\"type\":\"giveItem\",\"count\":5,\"other\":{{\"count\":2,\"maps\":[]}},\"items\":[\"{Bolt}\"],\"maps\":[\"{Pier}\"]", StringComparison.Ordinal);
        var published = Quests(QuestRunStoryReview.Apply(file,
        [
            $$"""{"objective":"{{Pay}}","maps":[],"count":"game","page":7001,"rev":7101,"by":["wiki"]}""",
            $$"""{"chapter":"{{Chapter}}","guides":[{"page":7003,"rev":7103}]}""",
        ]).Json);
        var run = Quests(file);
        Assert.Empty(QuestRunStoryReview.Carry(run, published));
        foreach (var quests in new[] { published, run })
        {
            Assert.Equal(("[]", "2"), (Objective(quests, Pay)["maps"]!.ToJsonString(), Objective(quests, Pay)["count"]!.ToJsonString()));
            Assert.Equal("{\"page\":7003,\"rev\":7103}", quests.Single(q => q["id"]!.GetValue<string>() == Chapter)["guides"]![0]!.ToJsonString());
        }
    }

    // A thing sent by message whose line speaks of the map its contents came from: the game gives no map, so how it is got
    // takes the map's stead, in a later run too.
    [Fact]
    public void How_a_thing_is_got_takes_the_stead_of_a_map_only_its_line_speaks_of()
    {
        var file = File().Replace($"\"id\":\"{Kills}\",\"type\":\"shoot\",\"items\":[],\"maps\":[]",
            $"\"id\":\"{Kills}\",\"type\":\"condition\",\"kind\":\"CompletableItem\",\"other\":{{\"maps\":[]}},\"items\":[],\"maps\":[\"{Pier}\"]", StringComparison.Ordinal);
        var published = Quests(QuestRunStoryReview.Apply(file, [$$"""{"objective":"{{Kills}}","reason":"given","page":7001,"rev":7101,"by":["wiki"]}"""]).Json);
        var run = Quests(file);
        Assert.Empty(QuestRunStoryReview.Carry(run, published));
        foreach (var quests in new[] { published, run })
            Assert.Equal(("[]", "given"), (Objective(quests, Kills)["maps"]!.ToJsonString(), Objective(quests, Kills)["review"]!["reason"]!.GetValue<string>()));
    }

    // An item tarkov.dev has no name for, and the key of the room it lies in; both outlive a later run.
    [Fact]
    public void An_items_name_and_an_objectives_key_reach_the_app_and_a_later_draft()
    {
        const string key = "aaaaaaaaaaaaaaaaaaaa0301";
        string[] lines =
        [
            $$"""{"objective":"{{Find}}","items":"game","maps":["{{Yard}}"],"keys":[["{{key}}"]],"page":7002,"rev":7102,"by":["wiki","game"]}""",
            $$"""{"item":"{{Nut}}","name":"Made-up Charm","page":7004,"rev":7104}""",
        ];
        var json = QuestRunStoryReview.Apply(File(), lines).Json;
        var result = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), json, GameMode.Pve);
        Assert.Null(result.Problem);
        Assert.Equal("Made-up Charm", result.ItemNames[Nut]);
        Assert.Equal(key, result.Tasks[Part].Objectives![0].RequiredKeys!.Single().Single());
        // Named again, the item keeps one line.
        var again = QuestRunStoryReview.Apply(json, [lines[1].Replace("7104", "7105", StringComparison.Ordinal)]).Json;
        Assert.Equal(7105, Assert.Single(QuestCorrections.Parse(again).ItemNames)["rev"]!.GetValue<long>());

        var quests = Quests(File());
        Objective(quests, Find)["items"] = new JsonArray(Nut);
        Assert.Empty(QuestRunStoryReview.Carry(quests, Quests(json)));
        var draft = QuestCorrections.Parse(QuestRunCorrections.Build(9, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), json, quests).Json);
        Assert.Equal("Made-up Charm", Assert.Single(draft.ItemNames)["name"]!.GetValue<string>());
        Assert.Equal($"[[\"{key}\"]]", Objective(draft.Quests, Find)["keys"]!.ToJsonString());

        Assert.Equal([("Long Road \u00b7 part 1", Find, Nut)], QuestRunStoryReview.Unnamed(quests, new HashSet<string> { Bolt }));
        Assert.Empty(QuestRunStoryReview.Unnamed(quests, new HashSet<string> { Bolt, Nut }));
    }

    [Fact]
    public void A_run_finding_another_map_than_the_reviewed_one_is_named()
    {
        var published = Quests(QuestRunStoryReview.Apply(File(), Reviews).Json);
        var run = Quests(File());
        Objective(run, Find)["items"] = new JsonArray(Nut);
        Objective(run, Find)["maps"] = new JsonArray(Pier);
        Assert.Contains(QuestRunStoryReview.Carry(run, published), n => n.Contains(Find, StringComparison.Ordinal) && n.Contains(Pier, StringComparison.Ordinal));
        Assert.Equal($"[\"{Yard}\"]", Objective(run, Find)["maps"]!.ToJsonString());
    }

    private sealed class Pages : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Assert.Contains("pageids=7001%7C7002%7C7003", await request.Content!.ReadAsStringAsync(ct), StringComparison.Ordinal);
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    {"query":{"pages":[{"pageid":7001,"title":"Long Road","revisions":[{"revid":7101,"parentid":1,"timestamp":"2026-01-01T00:00:00Z"}]},
                      {"pageid":7002,"title":"Template:Long Road guide","revisions":[{"revid":7999,"parentid":7102,"timestamp":"2026-01-01T00:00:00Z"}]},
                      {"pageid":7003,"title":"Template:Long Road ending","revisions":[{"revid":7998,"parentid":7103,"timestamp":"2026-01-01T00:00:00Z"}]}]}}
                    """),
            };
        }
    }

    [Fact]
    public async Task The_check_names_each_page_changed_since_it_was_read_a_guide_template_of_a_review_included()
    {
        using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", new Pages());
        var api = new WikiApi(client, Path.Combine(Path.GetTempPath(), $"story-check-{Guid.NewGuid():N}"));
        var document = QuestCorrections.Parse(QuestRunStoryReview.Apply(File(), [.. Reviews, $$"""{"chapter":"{{Chapter}}","guides":[{"page":7003,"rev":7103}]}"""]).Json);
        var all = await QuestRunStoryReview.MovedAsync(document, api, TestContext.Current.CancellationToken);
        Assert.Equal([7002L, 7003L], all.Select(m => m.Page));
        Assert.Equal(["Long Road"], all[1].Names);
        var moved = all[0];
        Assert.Equal((7002L, 7102L, (long?)7999L), (moved.Page, moved.Read, moved.Now));
        Assert.Equal(["Long Road \u00b7 part 1"], moved.Names);
        var report = QuestRunStoryReview.Report([], [], [moved], []);
        Assert.Contains("without a map or a reviewed reason: 0", report);
        Assert.Contains("Template:Long Road guide (7002): read 7102, now 7999", report);
    }

    [Fact]
    public void A_draft_published_over_a_reviewed_file_gets_a_higher_run_number()
    {
        var root = Path.Combine(Path.GetTempPath(), "shturmap-review-" + Guid.NewGuid().ToString("N"));
        try
        {
            var run = Path.Combine(root, "quest-run", "runs", "8");
            Directory.CreateDirectory(run);
            var summary = new CorrectionsSummary([], 0, 0, 0, 0);
            System.IO.File.WriteAllText(Path.Combine(run, "manifest.json"), JsonSerializer.Serialize(
                new QuestRunManifest { Run = 8, StartedAt = new(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), Finished = true, Corrections = summary }, QuestRunReader.Json));
            System.IO.File.WriteAllText(Path.Combine(run, "corrections.draft.json"), File(8));
            var destination = Path.Combine(root, "published.json");
            System.IO.File.WriteAllText(destination, QuestRunStoryReview.Apply(File(8), Reviews).Json);
            QuestRunCorrections.Publish(root, destination);
            Assert.Equal(File(10), System.IO.File.ReadAllText(destination));
            // The same number with other facts is no newer either.
            System.IO.File.WriteAllText(destination, QuestRunStoryReview.Apply(File(7), Reviews).Json);
            QuestRunCorrections.Publish(root, destination);
            Assert.Equal(File(9), System.IO.File.ReadAllText(destination));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }
}
