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

    // The endings with what they say (docs/QUESTVIEW.md §21). Every text is made up.
    private static readonly string Words = Endings[..^2] + $$$$$"""
        ,"words":{"lang":"en","licence":"Test licence","order":["sea","home"],"every":[{"text":"It is over.","from":[{"page":7001,"rev":7101}]}],
        "endings":[{"id":"home","short":{"text":"You stay","from":[{"page":7001,"rev":7101}]},"how":{"text":"Stay.","from":[{"page":7001,"rev":7101}]},"happens":{"text":"You stay home.","from":[{"page":7001,"rev":7101}]},"means":[],"wayOut":{"text":"A key.","from":[{"page":7001,"rev":7101}]},"rewards":{"exp":10,"keepsakes":["Mug"],"from":[{"page":7001,"rev":7101}]}},
        {"id":"sea","short":{"text":"You sail","from":[{"page":7001,"rev":7101}]},"how":{"text":"Leave.","from":[{"page":7001,"rev":7101}]},"happens":{"text":"You sail off.","from":[{"page":7001,"rev":7101}]},"means":[{"text":"More coins.","modes":["pve"],"from":[{"page":7002,"rev":7102}]},{"text":"You left.","on":{"boat":"leave"},"from":[{"page":7001,"rev":7101}]}],"wayOut":{"text":"A boat.","from":[{"page":7001,"rev":7101}]},"rewards":{"exp":20,"money":{"currency":"dollars","regular":9,"pve":4},"items":[{"id":"{{{{{Coin}}}}}","count":2}],"keepsakes":["Shell"],"cases":1,"summary":"Coins","from":[{"page":7001,"rev":7101}]}}],
        "forks":[{"id":"boat","question":"Take the boat?","kind":"ending","tag":"Decides the ending","sides":[{"id":"stay","word":"Stay","text":"No boat.","done":"You stayed","closed":"when you stayed"},{"id":"leave","word":"Leave","text":"A boat.","done":"You left","closed":"when you left"}],"from":[{"page":7001,"rev":7101}]}],
        "stretches":[{"id":"dues","title":"Pay your dues","parts":[{"part":"wiki:road:dues"}],"costs":[{"text":"500 coins.","on":{"boat":["undecided","leave"]}}],"from":[{"page":7001,"rev":7101}]}],
        "heads":[{"on":{"boat":"leave"},"text":"If you left"}],
        "titles":[{"part":"{{{{{Part}}}}}","title":"The boat","from":[{"page":7001,"rev":7101}]},{"part":"wiki:road:dues","title":"The dues","from":[{"page":7001,"rev":7101}]}]}}}
        """.Replace("\r", "", StringComparison.Ordinal).Replace("\n", "", StringComparison.Ordinal);

    [Fact]
    public void The_words_are_read_for_a_mode()
    {
        var file = QuestRunStoryReview.Apply(File, [Dues, Words]).Json;
        var (pve, pvp) = (In(file, GameMode.Pve), In(file, GameMode.Pvp));
        var words = pve.Words!;
        Assert.Equal(["sea", "home"], words.Order);
        Assert.Equal((4L, 9L), (words.Endings["sea"].Rewards.Money!.Amount, pvp.Words!.Endings["sea"].Rewards.Money!.Amount));
        Assert.Equal(["More coins.", "You left."], words.Endings["sea"].Means.Select(m => m.Text));
        Assert.Equal(["You left."], pvp.Words.Endings["sea"].Means.Select(m => m.Text));
        Assert.True(words.Forks["boat"].Decides);
        Assert.Equal((Part, "when you left"), (words.Forks["boat"].Part, words.Forks["boat"].Sides["leave"].Closed));
        Assert.Equal("If you left", words.Heads[StoryWords.Head("boat", "leave")]);
        // A stretch whose parts are all another mode's isn't there.
        Assert.Single(words.Stretches);
        Assert.Empty(pvp.Words.Stretches);
    }

    // What the player goes out to do in a part stands beside the words, where an older build passes over it.
    [Fact]
    public void A_part_may_say_what_the_player_goes_out_to_do()
    {
        string With(string part, string kind) => Words.Replace(",\"words\":{", $",\"kinds\":[{{\"part\":\"{part}\",\"kind\":\"{kind}\"}}],\"words\":{{", StringComparison.Ordinal);
        var story = In(QuestRunStoryReview.Apply(File, [Dues, With(Part, "exploration")]).Json, GameMode.Pve);
        Assert.Equal((Part, Core.Quests.ObjectiveKind.Exploration), (Assert.Single(story.Kinds).Key, story.Kinds[Part]));
        Assert.NotNull(story.Words);
        Assert.ThrowsAny<JsonException>(() => QuestRunStoryReview.Apply(File, [Dues, With("wiki:road:nowhere", "exploration")]));
        Assert.ThrowsAny<JsonException>(() => QuestRunStoryReview.Apply(File, [Dues, With(Part, "2")]));
    }

    [Theory]
    [InlineData("\"order\":[\"sea\",\"home\"]", "\"order\":[\"sea\"]", "leave out ending home")]
    [InlineData("\"order\":[\"sea\",\"home\"]", "\"order\":[\"sea\",\"home\",\"hill\"]", "unknown ending: hill")]
    [InlineData(",{\"id\":\"leave\",\"word\":\"Leave\",\"text\":\"A boat.\",\"done\":\"You left\",\"closed\":\"when you left\"}", "", "leave out side of boat leave")]
    [InlineData("\"kind\":\"ending\"", "\"kind\":\"price\"", "wrong kind of boat")]
    [InlineData(",{\"part\":\"wiki:road:dues\",\"title\":\"The dues\",\"from\":[{\"page\":7001,\"rev\":7101}]}", "", "leave out part wiki:road:dues")]
    [InlineData("\"title\":\"The dues\",\"from\":[{\"page\":7001,\"rev\":7101}]", "\"title\":\"The dues\"", "name no page")]
    [InlineData("{\"id\":\"dues\",", "{\"id\":\"early\",\"title\":\"Early\",\"parts\":[{\"part\":\"wiki:road:dues\"}],\"from\":[{\"page\":7001,\"rev\":7101}]},{\"id\":\"dues\",", "in two stretches")]
    [InlineData("\"undecided\"", "\"perhaps\"", "unknown answer of boat")]
    [InlineData("{\"on\":{\"boat\":\"leave\"},\"text\":\"If you left\"}", "", "leave out the head of boat.leave")]
    [InlineData("\"every\":[{\"text\":\"It is over.\",\"from\":[{\"page\":7001", "\"every\":[{\"text\":\"It is over.\",\"from\":[{\"page\":7009", "page 7009 at revision 7101")]
    public void Words_that_do_not_fit_refuse_the_review_and_leave_a_published_record_its_facts(string from, string to, string why)
    {
        Assert.Contains(from, Words, StringComparison.Ordinal);
        var bad = Words.Replace(from, to, StringComparison.Ordinal);
        Assert.Contains(why, Assert.ThrowsAny<JsonException>(() => QuestRunStoryReview.Apply(File, [Dues, bad])).Message, StringComparison.Ordinal);
        // In a file that came all the same, the desk's facts stand; a page missing among the sources is the check's alone.
        var record = JsonNode.Parse(bad)!["endings"]!.ToJsonString();
        var file = Added[..(Added.IndexOf("\"storyEndings\":[", StringComparison.Ordinal) + 16)] + record + "]}";
        var story = In(file, GameMode.Pve);
        Assert.Equal(2, story.Endings.Count);
        Assert.Equal(why.StartsWith("page", StringComparison.Ordinal), story.Words is not null);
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
