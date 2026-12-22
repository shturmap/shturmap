using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The story parts only the wiki tells of (the corrections file's wikiParts): added by hand, kept by a run, replaced by the
// game's own once a run finds them. Every id, name, word and number is made up.
public sealed class QuestRunWikiPartsTests
{
    private const string Chapter = "aaaaaaaaaaaaaaaaaaaa0001", Part = "aaaaaaaaaaaaaaaaaaaa0002", Later = "aaaaaaaaaaaaaaaaaaaa0009",
        Yard = "aaaaaaaaaaaaaaaaaaaa0101", Bolt = "aaaaaaaaaaaaaaaaaaaa0201", Nut = "aaaaaaaaaaaaaaaaaaaa0202", Coin = "aaaaaaaaaaaaaaaaaaaa0203",
        Find = "aaaaaaaaaaaaaaaaaaaa1001";

    private static readonly string File = string.Join("\n",
        "{\"format\":1,\"run\":7,\"facts\":[",
        "],\"quests\":[",
        $"  {{\"id\":\"{Chapter}\",\"name\":\"Long Road\",\"story\":true,\"steps\":[\"{Part}\"],\"objectives\":[],\"wiki\":{{\"page\":7001,\"rev\":7101}}}},",
        $"  {{\"id\":\"{Part}\",\"name\":\"\",\"story\":true,\"chapter\":\"{Chapter}\",\"objectives\":["
            + $"{{\"id\":\"{Find}\",\"type\":\"findItem\",\"items\":[\"{Bolt}\"],\"maps\":[\"{Yard}\"],\"zones\":[]}}]}}",
        "],\"retired\":[],\"briefs\":[",
        "],\"pictures\":[",
        "]}",
        "");

    private static string Words(string text) => JsonSerializer.Serialize(StoryObjectiveFingerprint.Create(text));

    // One way through the chapter: two hand-overs, then a find in the part after them.
    private static readonly string Dues = $$"""
        {"part":{"id":"wiki:road:dues","trader":"t-bosun","story":true,"chapter":"{{Chapter}}","unlockedBy":[["{{Part}}","failed"]],"objectives":[
        {"id":"wiki:road:dues:nuts","type":"giveItem","wordHashes":{{Words("Bring the bosun his brass nuts")}},"items":["{{Nut}}"],"count":40,"maps":[],"review":{"page":7002,"rev":7102,"by":["wiki"]} },
        {"id":"wiki:road:dues:coins","type":"giveItem","wordHashes":{{Words("Settle the harbour dues")}},"items":["{{Coin}}"],"count":500,"maps":[],"review":{"page":7002,"rev":7102,"by":["wiki"]} }],
        "wiki":{"page":7001,"rev":7101,"anchor":"Dues","licence":"Test licence"},
        "brief":{"quest":"wiki:road:dues","lang":"en","page":7001,"rev":7101,"title":"Long Road","licence":"Test licence","lines":[{"text":"The bosun waits by the crane.","section":"Dues","anchor":"Dues"}]}
        }
        }
        """.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

    private static readonly string Lamp = $$"""
        {"part":{"id":"wiki:road:lamp","story":true,"chapter":"{{Chapter}}","modes":["regular"],"unlockedBy":[["wiki:road:dues","completed"]],"objectives":[
        {"id":"wiki:road:lamp:find","type":"findItem","items":["{{Bolt}}"],"count":3,"maps":["{{Yard}}"],"review":{"page":7002,"rev":7102,"by":["wiki"]} }],
        "wiki":{"page":7001,"rev":7101,"licence":"Test licence"}
        }
        }
        """.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

    private static readonly string Added = QuestRunStoryReview.Apply(File, [Dues, Lamp]).Json;

    private static JsonObject Game(string id, params string[] objectives) =>
        JsonNode.Parse($$"""{"id":"{{id}}","name":"","story":true,"chapter":"{{Chapter}}","objectives":[{{string.Join(",", objectives)}}] }""")!.AsObject();

    private static string Give(string id, string item, int count, string words) =>
        $$"""{"id":"{{id}}","type":"giveItem","wordHashes":{{Words(words)}},"items":["{{item}}"],"count":{{count}},"maps":[],"zones":[]}""";

    [Fact]
    public void An_added_part_stands_after_its_chapters_own_in_its_modes_with_its_source_and_brief()
    {
        Assert.Equal(8, QuestCorrections.Parse(Added).Run);
        // The game's lines stay as they were, for a build that doesn't know the section.
        Assert.Equal(File.Split('\n')[2..6], Added.Split('\n')[2..6]);
        var pvp = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), Added, GameMode.Pvp);
        Assert.Equal([Part, "wiki:road:dues", "wiki:road:lamp"], pvp.Tasks[Chapter].Story!.Steps!);
        var dues = pvp.Tasks["wiki:road:dues"];
        Assert.Equal((Chapter, "Test licence"), (dues.Story!.Chapter, dues.Story.WikiLicence));
        Assert.Null(pvp.Tasks[Part].Story!.WikiLicence);
        Assert.Equal(["failed"], Assert.Single(dues.TaskRequirements!).Status!);
        Assert.Equal((Nut, 40), (Assert.Single(dues.Objectives![0].Items!), dues.Objectives[0].Count!.Value));
        Assert.Equal("The bosun waits by the crane.", Assert.Single(Assert.Single(pvp.Briefs, b => b.Quest == "wiki:road:dues").Lines).Text);
        Assert.Equal([Part, "wiki:road:dues"], QuestCorrections.Apply(new Dictionary<string, ApiTask>(), Added, GameMode.Pve).Tasks[Chapter].Story!.Steps!);
        // Read again, the part keeps one line.
        var again = QuestCorrections.Parse(QuestRunStoryReview.Apply(Added, [Dues.Replace("\"count\":40", "\"count\":45", StringComparison.Ordinal)]).Json);
        Assert.Equal([45, 3], again.WikiParts.Select(p => p["objectives"]![0]!["count"]!.GetValue<int>()));
    }

    [Theory]
    [InlineData("\"id\":\"wiki:road:lamp\"", "\"id\":\"aaaaaaaaaaaaaaaaaaaa0008\"", "a part's id")]
    [InlineData("wiki:road:lamp:find", "wiki:road:other:find", "starts with its part's")]
    [InlineData("\"chapter\":\"aaaaaaaaaaaaaaaaaaaa0001\"", "\"chapter\":\"aaaaaaaaaaaaaaaaaaaa0002\"", "no such chapter")]
    [InlineData("\"maps\":[\"aaaaaaaaaaaaaaaaaaaa0101\"]", "\"maps\":[]", "neither a map nor a reason")]
    [InlineData("\"maps\":[\"aaaaaaaaaaaaaaaaaaaa0101\"]", "\"maps\":[\"aaaaaaaaaaaaaaaaaaaa0999\"]", "is the id right")]
    [InlineData(",\"licence\":\"Test licence\"", "", "licence")]
    [InlineData("\"review\":{\"page\":7002,\"rev\":7102,\"by\":[\"wiki\"]}", "\"optional\":false", "no wiki page and revision")]
    public void A_part_without_what_it_needs_refuses_the_file(string from, string to, string why)
    {
        Assert.Contains(from, Lamp, StringComparison.Ordinal);
        Assert.Contains(why, Assert.ThrowsAny<JsonException>(() => QuestRunStoryReview.Apply(File, [Lamp.Replace(from, to, StringComparison.Ordinal)])).Message);
    }

    [Fact]
    public void The_check_covers_the_added_parts()
    {
        var parts = QuestCorrections.Parse(Added);
        var all = parts.Quests.Concat(parts.WikiParts).ToList();
        Assert.Empty(QuestRunStoryReview.Open(all));
        Assert.Equal(("Long Road \u00b7 wiki:road:dues", "wiki:road:dues:nuts", Nut), QuestRunStoryReview.Unnamed(all, new HashSet<string> { Bolt, Coin }).Single());
    }

    private static CorrectionsDraft Run(params JsonObject[] found) => QuestRunCorrections.Build(9, [],
        new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), Added, [.. QuestCorrections.Parse(File).Quests.Select(q => q.DeepClone().AsObject()), .. found]);

    [Fact]
    public void A_run_that_finds_nothing_new_keeps_the_parts()
    {
        var draft = QuestCorrections.Parse(Run().Json);
        Assert.Equal(QuestCorrections.Parse(Added).WikiParts.Select(p => p.ToJsonString()), draft.WikiParts.Select(p => p.ToJsonString()));
    }

    // One objective by the game's words, reworded a little; the other by its item and count.
    [Fact]
    public void A_run_that_finds_the_games_own_part_replaces_the_wikis_and_what_needed_it_needs_the_games()
    {
        var draft = Run(Game(Later, Give("aaaaaaaaaaaaaaaaaaaa1008", Nut, 45, "Bring the bosun brass nuts"), Give("aaaaaaaaaaaaaaaaaaaa1009", Coin, 500, "Pay")));
        var lamp = Assert.Single(QuestCorrections.Parse(draft.Json).WikiParts);
        Assert.Equal("wiki:road:lamp", lamp["id"]!.GetValue<string>());
        Assert.Equal($"[[\"{Later}\",\"completed\"]]", lamp["unlockedBy"]!.ToJsonString());
        Assert.Contains($"wiki:road:dues: game part {Later} replaces it", draft.Diff, StringComparison.Ordinal);
        var tasks = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), draft.Json, GameMode.Pvp);
        Assert.DoesNotContain("wiki:road:dues", tasks.Tasks.Keys);
        Assert.DoesNotContain(tasks.Briefs, b => b.Quest == "wiki:road:dues");
    }

    [Fact]
    public void A_run_that_finds_one_of_a_parts_objectives_takes_that_one_away()
    {
        var draft = Run(Game(Later, Give("aaaaaaaaaaaaaaaaaaaa1009", Coin, 500, "Settle the harbour dues")));
        var dues = QuestCorrections.Parse(draft.Json).WikiParts[0];
        Assert.Equal("wiki:road:dues:nuts", Assert.Single(dues["objectives"]!.AsArray())!["id"]!.GetValue<string>());
        Assert.Contains("replaces wiki:road:dues:coins; read the wiki again", draft.Diff, StringComparison.Ordinal);
    }

    // A part the published file has already is none newly found, whatever its words; nor does one that fits two parts pick one.
    [Fact]
    public void A_known_or_an_unclear_part_replaces_nothing()
    {
        var other = Dues.Replace("wiki:road:dues", "wiki:road:toll", StringComparison.Ordinal);
        var twice = QuestRunStoryReview.Apply(Added, [other]).Json;
        var game = Game(Later, Give("aaaaaaaaaaaaaaaaaaaa1009", Coin, 500, "Settle the harbour dues"));
        var parts = QuestCorrections.Parse(twice).WikiParts;
        Assert.Equal(3, QuestRunWikiParts.Carry(parts, [game], [], out var notes).Sum(p => p["objectives"]!.AsArray().Count) - 2);
        Assert.Contains("fits several alike", Assert.Single(notes), StringComparison.Ordinal);
        Assert.Equal(5, QuestRunWikiParts.Carry(parts, [game], [game], out notes).Sum(p => p["objectives"]!.AsArray().Count));
        Assert.Empty(notes);
    }
}
