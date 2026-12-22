using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;
using Shturmap.Cli.Wiki;

namespace Shturmap.Data.Tests;

// A chapter's endings and forks (the corrections file's storyEndings): added by hand, checked against the file's parts, kept
// by a run, watched on the wiki. Every id, name and number is made up.
public sealed class QuestRunStoryEndingsTests
{
    private const string Chapter = "aaaaaaaaaaaaaaaaaaaa0001", Part = "aaaaaaaaaaaaaaaaaaaa0002", Later = "aaaaaaaaaaaaaaaaaaaa0009", Coin = "aaaaaaaaaaaaaaaaaaaa0203";

    private static readonly string File = string.Join("\n",
        "{\"format\":1,\"run\":7,\"facts\":[",
        "],\"quests\":[",
        $"  {{\"id\":\"{Chapter}\",\"name\":\"Long Road\",\"story\":true,\"steps\":[\"{Part}\"],\"objectives\":[],\"wiki\":{{\"page\":7001,\"rev\":7101}}}},",
        $"  {{\"id\":\"{Part}\",\"name\":\"\",\"story\":true,\"chapter\":\"{Chapter}\",\"objectives\":[]}}",
        "],\"retired\":[],\"briefs\":[",
        "],\"pictures\":[",
        "]}",
        "");

    private static readonly string Dues = $$"""{"part":{"id":"wiki:road:dues","story":true,"chapter":"{{Chapter}}","unlockedBy":[["{{Part}}","failed"]],"objectives":[{"id":"wiki:road:dues:coins","type":"giveItem","items":["{{Coin}}"],"count":500,"maps":[],"review":{"page":7001,"rev":7101,"by":["wiki"]} }],"wiki":{"page":7001,"rev":7101,"licence":"Test licence"} } }""";

    private static readonly string Endings = $$"""
        {"endings":{"chapter":"{{Chapter}}","wiki":{"page":7001,"rev":7101,"licence":"Test licence"},"sources":[{"page":7002,"rev":7102}],
        "endings":[{"id":"home","name":"Home","last":"{{Part}}"},{"id":"sea","name":"Sea","last":"wiki:road:dues","mayNeed":{"items":["{{Coin}}"]} }],
        "forks":[{"id":"boat","at":["{{Part}}"],"sides":[{"id":"stay","when":[["{{Part}}","completed"]],"endings":["home"]},{"id":"leave","when":[["{{Part}}","failed"]],"endings":["sea"]}]}],
        "parts":[{"part":"{{Part}}","endings":["home","sea"]},{"part":"wiki:road:dues","endings":["sea"],"modes":["pve"],"on":{"boat":"leave"},"after":["{{Part}}"]}]}
        }
        """.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

    private static readonly string Added = QuestRunStoryReview.Apply(File, [Dues, Endings]).Json;

    private static StoryEndings In(string file, GameMode mode) => Assert.Single(QuestCorrections.Apply(new Dictionary<string, ApiTask>(), file, mode).StoryEndings);

    [Fact]
    public void Added_endings_say_each_modes_way_and_leave_the_file_as_it_was_for_an_older_build()
    {
        Assert.Equal(File.Split('\n')[1..6], Added.Split('\n')[1..6]);
        var pve = In(Added, GameMode.Pve);
        Assert.Equal([Part, "wiki:road:dues"], pve.Parts.Select(p => p.Part));
        Assert.Equal(("leave", Part), (pve.Parts[1].On["boat"], Assert.Single(pve.Parts[1].After)));
        Assert.Equal([Coin], pve.Endings[1].MayNeed);
        Assert.Equal([(Part, "failed")], pve.Forks[0].Sides[1].When);
        Assert.Equal([Part], In(Added, GameMode.Pvp).Parts.Select(p => p.Part));
        // Read again, the chapter keeps one record.
        Assert.Equal("House", Assert.Single(QuestCorrections.Parse(QuestRunStoryReview.Apply(Added, [Endings.Replace("Home", "House", StringComparison.Ordinal)]).Json).StoryEndings)["endings"]![0]!["name"]!.GetValue<string>());
        Assert.Empty(QuestCorrections.Parse(File).StoryEndings);
    }

    [Theory]
    [InlineData("\"chapter\":\"aaaaaaaaaaaaaaaaaaaa0001\"", "\"chapter\":\"aaaaaaaaaaaaaaaaaaaa0002\"", "no such chapter")]
    [InlineData("\"last\":\"wiki:road:dues\"", "\"last\":\"wiki:road:none\"", "is no part of the chapter")]
    [InlineData(",{\"part\":\"wiki:road:dues\",\"endings\":[\"sea\"],\"modes\":[\"pve\"],\"on\":{\"boat\":\"leave\"},\"after\":[\"aaaaaaaaaaaaaaaaaaaa0002\"]}", "", "has no endings")]
    [InlineData("\"endings\":[\"home\",\"sea\"]", "\"endings\":[\"home\",\"hill\"]", "Unknown story ending")]
    [InlineData("\"on\":{\"boat\":\"leave\"}", "\"on\":{\"boat\":\"swim\"}", "Unknown side")]
    [InlineData(",\"licence\":\"Test licence\"", "", "Invalid story endings")]
    [InlineData("\"completed\"", "\"started\"", "Invalid story fork")]
    public void Endings_that_do_not_fit_refuse_the_file(string from, string to, string why)
    {
        Assert.Contains(from, Endings, StringComparison.Ordinal);
        Assert.Contains(why, Assert.ThrowsAny<JsonException>(() => QuestRunStoryReview.Apply(File, [Dues, Endings.Replace(from, to, StringComparison.Ordinal)])).Message);
    }

    [Fact]
    public void A_run_keeps_them_gives_a_replaced_part_its_game_id_and_names_a_part_on_no_way()
    {
        CorrectionsDraft Run(params JsonObject[] found) => QuestRunCorrections.Build(9, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), Added,
            [.. QuestCorrections.Parse(File).Quests.Select(q => q.DeepClone().AsObject()), .. found]);
        Assert.Equal(QuestCorrections.Parse(Added).StoryEndings.Single().ToJsonString(), QuestCorrections.Parse(Run().Json).StoryEndings.Single().ToJsonString());
        JsonObject Game(int count) => JsonNode.Parse($$"""{"id":"{{Later}}","name":"","story":true,"chapter":"{{Chapter}}","objectives":[{"id":"aaaaaaaaaaaaaaaaaaaa1009","type":"giveItem","items":["{{Coin}}"],"count":{{count}},"maps":[],"zones":[]}] }""")!.AsObject();
        var replaced = Run(Game(500));
        Assert.Equal([Part, Later], In(replaced.Json, GameMode.Pve).Parts.Select(p => p.Part));
        Assert.Equal(Later, In(replaced.Json, GameMode.Pve).Endings[1].Last);
        Assert.DoesNotContain("story endings:", replaced.Diff, StringComparison.Ordinal);
        Assert.Contains($"story endings: part {Later} is on no way", Run(Game(3)).Diff, StringComparison.Ordinal);
    }

    private sealed class Pages : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) => Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent("""
                {"query":{"pages":[{"pageid":7001,"title":"Long Road","revisions":[{"revid":7101,"parentid":1,"timestamp":"2026-01-01T00:00:00Z"}]},
                  {"pageid":7002,"title":"Ways out","revisions":[{"revid":7999,"parentid":7102,"timestamp":"2026-01-01T00:00:00Z"}]}]}}
                """),
        });
    }

    [Fact]
    public async Task The_check_names_a_changed_page_of_the_endings_and_a_part_on_no_way()
    {
        using var client = WikiApi.CreateClient("Shturmap/0.0.0 (test)", new Pages());
        var api = new WikiApi(client, Path.Combine(Path.GetTempPath(), $"story-endings-{Guid.NewGuid():N}"));
        var moved = Assert.Single(await QuestRunStoryReview.MovedAsync(QuestCorrections.Parse(Added), api, TestContext.Current.CancellationToken));
        Assert.Equal((7002L, 7102L, (long?)7999L, "Long Road, its endings"), (moved.Page, moved.Read, moved.Now, Assert.Single(moved.Names)));
        Assert.Contains("on no ending's way: 1", QuestRunStoryReview.Report([], [], [moved], [Later]), StringComparison.Ordinal);
    }
}
