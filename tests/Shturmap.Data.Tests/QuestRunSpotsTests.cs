using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

/// <summary>Which known coordinates stand for the places a page tells of (docs/QUESTVIEW.md §20). Made-up ids and places.</summary>
public class QuestRunSpotsTests
{
    private const string Harbour = "bbbbbbbbbbbbbbbbbbbb0001", Quarry = "bbbbbbbbbbbbbbbbbbbb0003", Dune = "bbbbbbbbbbbbbbbbbbbb0004",
        First = "aaaaaaaaaaaaaaaaaaaa0002", Second = "aaaaaaaaaaaaaaaaaaaa0003", Trader = "aaaaaaaaaaaaaaaaaaaa0005", Key = "aaaaaaaaaaaaaaaaaaaa0011", Quest = "aaaaaaaaaaaaaaaaaaaa0001";

    private static JsonObject Objective(string id, string[] maps, string[]? zones = null, string[]? keys = null) => new()
    {
        ["id"] = id, ["type"] = "visit", ["maps"] = new JsonArray([.. maps.Select(m => (JsonNode)m)]), ["zones"] = new JsonArray([.. (zones ?? []).Select(z => (JsonNode)z)]),
        ["keys"] = keys is null ? null : new JsonArray(new JsonArray([.. keys.Select(k => (JsonNode)k)])), ["place"] = null,
    };

    private static JsonObject Picture(string objective, string file, string? map) => new() { ["objective"] = objective, ["file"] = file, ["map"] = map };

    private static List<string> Fill(JsonObject[] objectives, Dictionary<string, List<GameZone>>? zones = null, Dictionary<string, List<Spot>>? traders = null,
        Dictionary<string, List<Spot>>? locks = null, JsonObject[]? pictures = null, params (string Objective, string[] Of)[] same) =>
        QuestRunSpots.Fill([new JsonObject { ["id"] = Quest, ["objectives"] = new JsonArray([.. objectives]) }], zones ?? [], traders ?? [], locks ?? [], pictures ?? [],
            new QuestRunWikiRead([.. same.Select(s => new JsonObject { ["objective"] = s.Objective, ["spotsOf"] = new JsonArray([.. s.Of.Select(o => (JsonNode)o)]) })]));

    private static List<(string Map, double X)> Of(JsonObject o) => [.. (o["possibleLocations"] as JsonArray ?? [])
        .SelectMany(l => l!["positions"]!.AsArray().Select(p => (l["map"]!.GetValue<string>(), p!["x"]!.GetValue<double>())))];

    [Fact]
    public void A_zone_of_several_boxes_gives_a_spot_for_each_on_the_objectives_maps()
    {
        var visit = Objective(First, [Harbour, Quarry], ["ritual"]);
        var notes = Fill([visit], new() { ["ritual"] = [new(Harbour, 10.123, 0, 0), new(Harbour, 12, 0, 0), new(Quarry, 50, 0, 0), new(Quarry, 90, 0, 0), new(Dune, 5, 0, 0)] });
        // Two boxes of one room are one spot.
        Assert.Equal([(Harbour, 10.12), (Quarry, 50), (Quarry, 90)], Of(visit));
        // The page doesn't name the third map: said, not shown.
        Assert.Contains(Dune, Assert.Single(notes), StringComparison.Ordinal);
    }

    [Fact]
    public void Keys_give_the_doors_they_open_where_no_zone_does()
    {
        var read = Objective(First, [Harbour, Quarry], ["office"], [Key]);
        Fill([read], new() { ["office"] = [new(Harbour, 1, 0, 0)] }, locks: new() { [Key] = [new(Harbour, 100, 0, 0), new(Quarry, 200, 0, 0), new(Dune, 300, 0, 0)] });
        Assert.Equal([(Harbour, 1), (Quarry, 200)], Of(read));
    }

    [Fact]
    public void A_picture_of_another_objectives_one_place_gives_that_place()
    {
        var (first, second) = (Objective(First, [Harbour]), Objective(Second, [Harbour, Quarry]));
        var traders = new Dictionary<string, List<Spot>> { [Trader] = [new(Harbour, 7, 0, 0), new(Harbour, 9, 0, 0)], [Key] = [new(Harbour, 7, 0, 0), new(Harbour, 70, 0, 0)] };
        Fill([first, second], traders: traders, pictures:
        [
            // The hut stands at one place; the overview shows two; the picture of no known map stands for none.
            Picture(First, "File:Hut.png", null), Picture(Trader, "File:Hut.png", Harbour), Picture(First, "File:Overview.png", Harbour), Picture(Key, "File:Overview.png", Harbour),
            Picture(Second, "File:Hut.png", null),
        ]);
        Assert.Equal([(Harbour, 7)], Of(first));
        Assert.Null(second["possibleLocations"]);
    }

    [Fact]
    public void A_review_of_the_page_counts_more_than_the_games_boxes()
    {
        var (visit, note) = (Objective(First, [Harbour, Quarry], ["ritual"]), Objective(Second, [Harbour, Quarry]));
        Fill([visit, note], new() { ["ritual"] = [new(Harbour, 1, 0, 0), new(Quarry, 2, 0, 0)] }, new() { [Trader] = [new(Quarry, 500, 0, 0)] },
            same: [(First, [Trader]), (Second, [First, Trader])]);
        Assert.Equal([(Harbour, 1), (Quarry, 500)], Of(visit));
        Assert.Equal((Harbour, 1), Of(note)[0]);
    }

    [Fact]
    public void An_objective_with_a_place_of_its_own_keeps_it()
    {
        var own = Objective(First, [Harbour], ["office"]);
        own["place"] = new JsonObject { ["map"] = Harbour, ["zone"] = "office", ["center"] = new JsonArray(1.0, 0.0, 0.0) };
        Fill([own], locks: new() { [Key] = [new(Harbour, 100, 0, 0)] });
        Assert.Null(own["possibleLocations"]);
    }

    [Fact]
    public void A_trader_objective_without_a_map_gets_the_one_its_pictures_were_taken_on()
    {
        static ApiTask Task(string more) => JsonSerializer.Deserialize(
            $$"""{"id":"{{Quest}}","name":"q","trader":"t","taskRequirements":[],"neededKeys":[],"objectives":[{"id":"{{First}}","type":"findItem","description":"d"{{more}}}]}""", ApiJsonContext.Default.ApiTask)!;
        static List<JsonObject> Maps(string more, params JsonObject[] pictures) => QuestRunCorrections.PictureMaps(
            [new WikiQuest(Quest, "Test errand", "Test Trader", 701, 801, "Test errand", "", [])],
            new Dictionary<string, IReadOnlyDictionary<string, ApiTask>> { ["pve"] = new Dictionary<string, ApiTask> { [Quest] = Task(more) } }, pictures);
        var one = new[] { Picture(First, "File:Door.png", Harbour), Picture(First, "File:Coat.png", Harbour) };
        var fact = Assert.Single(Maps(""","maps":[]""", one));
        Assert.Equal(("maps", Harbour, 801L), (fact["kind"]!.GetValue<string>(), Assert.Single(fact["value"]!.AsArray())!.GetValue<string>(), fact["wiki"]!.GetValue<long>()));
        // Pictures of two maps, or one of none, say nothing; a thing found in raid lies on any map; a map it has stays.
        Assert.Empty(Maps(""","maps":[]""", [.. one, Picture(First, "File:Shed.png", Quarry)]));
        Assert.Empty(Maps(""","maps":[]""", [.. one, Picture(First, "File:Shed.png", null)]));
        Assert.Empty(Maps(""","maps":[],"foundInRaid":true""", one));
        Assert.Empty(Maps($$""","maps":["{{Quarry}}"]""", one));
    }

    [Fact]
    public void A_review_names_the_objectives_at_the_same_place()
    {
        var pages = new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, WikiSections.Parse("== Guide ==\nIn the hut.")) };
        var empty = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>()).Json;
        string Line(string of) => $$"""{"page":701,"objective":"{{First}}","spotsOf":["{{of}}"]}""";
        Assert.Equal([Trader], QuestRunWikiRead.Of(QuestRunWikiRead.Apply(empty, [Line(Trader)], pages).Json).SpotsOf(First));
        Assert.Contains("other objectives", Assert.Throws<JsonException>(() => QuestRunWikiRead.Apply(empty, [Line(First)], pages)).Message, StringComparison.Ordinal);
    }
}
