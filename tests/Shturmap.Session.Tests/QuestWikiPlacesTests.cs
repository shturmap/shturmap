using Shturmap.Core.Logs;
using Shturmap.Data;
using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Session.Tests;

// Where a quest's pictures and brief lines belong, and which come first in a raid (docs/QUESTVIEW.md §23). Made-up maps,
// quests and places.
public class QuestWikiPlacesTests
{
    private const string Harbour = "harbour", HarbourNight = "harbour-night", Quarry = "quarry", Mill = "mill";

    private static ApiMap Map(string id, string name) => new(id, name, id, id, null, null, 40, [], [], [], [], []);

    private static ApiObjective Objective(string id, params string[] maps) =>
        new(id, "visit", id, false, [.. maps], null, null, 1, null, null, null, null, null, false, null, null, null, null);

    private static GameData Data() => new()
    {
        Mode = GameMode.Pve, Language = "en",
        Maps = new[] { Map(Harbour, "Harbour"), Map(HarbourNight, "Harbour at night"), Map(Quarry, "Quarry"), Map(Mill, "Old Mill") }.ToDictionary(m => m.Id),
        Tasks = new Dictionary<string, ApiTask>
        {
            ["q1"] = new("q1", "q1", null, null, null, null, false, false, null, null, null, false, null,
                [Objective("many", Harbour, HarbourNight, Quarry, Mill), Objective("one", Harbour)], null),
        },
        Traders = new Dictionary<string, ApiTrader>(), ItemNames = new Dictionary<string, string>(), CheckedAt = DateTimeOffset.Now,
        MapDefinitions = [],
    };

    private static QuestPictureSet Set(string objective, string? map, string? place, params string[] files) =>
        new("q1", objective, place, files.Select(f => new QuestPicture("q1", objective, place, "Test page", "File:" + f,
            new Uri("https://escapefromtarkov.fandom.com/wiki/File:" + f), "Made-up author", "Test licence", null) { Map = map }).ToList()) { Map = map };

    private static List<string> Shown(IEnumerable<QuestPictureSet> sets) =>
        sets.Select(s => $"{s.Head}: {string.Join(' ', s.Pictures.Select(p => p.File["File:".Length..]))}").ToList();

    private static readonly QuestPictureSet[] Many =
        [Set("many", Quarry, null, "q.png"), Set("many", Mill, "Cellar", "c.png"), Set("many", Harbour, null, "h.png"), Set("many", Mill, "Attic", "a.png", "b.png")];

    [Fact]
    public void Pictures_of_several_places_stand_under_their_map_and_place()
    {
        Assert.Equal(["Quarry: q.png", "Old Mill · Cellar: c.png", "Old Mill · Attic: a.png b.png", "Harbour: h.png"],
            Shown(QuestWikiPlaces.Ordered(Data(), "q1", Many, null)));
        // A view that names no place comes before them all, without words over it.
        Assert.Equal(": all.png", Shown(QuestWikiPlaces.Ordered(Data(), "q1", [.. Many, Set("many", null, null, "all.png")], Harbour))[0]);
    }

    [Fact]
    public void In_a_raid_its_map_comes_first() =>
        Assert.Equal(["Old Mill · Cellar: c.png", "Old Mill · Attic: a.png b.png", "Quarry: q.png", "Harbour: h.png"],
            Shown(QuestWikiPlaces.Ordered(Data(), "q1", Many, Mill)));

    [Fact]
    public void An_objective_of_one_map_shows_places_alone_and_one_place_no_words()
    {
        var sets = QuestWikiPlaces.Ordered(Data(), "q1", [Set("one", Harbour, null, "m.png"), Set("one", null, "First spawn", "1.png"), Set("one", null, "Second spawn", "2.png")], null);
        Assert.Equal([": m.png", "First spawn: 1.png", "Second spawn: 2.png"], Shown(sets));
        // The pictures the page gives no map are on the objective's only one.
        Assert.Equal([": m.png n.png"], Shown(QuestWikiPlaces.Ordered(Data(), "q1", [Set("one", Harbour, null, "m.png"), Set("one", null, null, "n.png")], null)));
        Assert.Equal([": 1.png"], Shown(QuestWikiPlaces.Ordered(Data(), "q1", [Set("one", null, "First spawn", "1.png")], null)));
    }

    [Fact]
    public void The_places_a_chapter_starts_at_always_say_their_map()
    {
        Assert.Equal(["Harbour: car.png"], Shown(QuestWikiPlaces.Ordered(Data(), "q1", [Set(QuestWiki.Start, Harbour, null, "car.png")], null)));
        QuestPictureSet[] two = [Set(QuestWiki.Start, Quarry, null, "tent.png"), Set(QuestWiki.Start, Mill, null, "bed.png")];
        Assert.Equal(["Old Mill: bed.png", "Quarry: tent.png"], Shown(QuestWikiPlaces.Ordered(Data(), "q1", two, Mill)));
        Assert.Equal([false, true], QuestWikiPlaces.Ordered(Data(), "q1", two, Mill).Select(s => s.Elsewhere));
    }

    [Fact]
    public void A_large_pictures_line_says_its_own_map_before_the_objectives()
    {
        Assert.Equal("Old Mill · Cellar", QuestWikiPlaces.Where(Data(), Many[1], "Harbour, Old Mill, Quarry"));
        Assert.Equal("Harbour, Old Mill, Quarry", QuestWikiPlaces.Where(Data(), Set("many", null, null, "all.png"), "Harbour, Old Mill, Quarry"));
        Assert.Equal("Cellar", QuestWikiPlaces.Where(Data(), Set("many", null, "Cellar", "c.png"), ""));
        Assert.Equal("", QuestWikiPlaces.Where(Data(), null, ""));
    }

    [Fact]
    public void In_a_raid_a_briefs_lines_of_its_map_come_first_with_what_belongs_to_them()
    {
        static RaidBriefLine Line(string text, params string[] maps) => new(text, "Guide", "Guide") { Maps = maps };
        var brief = new RaidBrief("q1", "en", 1, 1, "Test page", "Test licence",
            [Line("One place is enough."), Line("Quarry: the hut.", Quarry), Line("Harbour: the shed.", Harbour), Line("Bring its key."), Line("Old Mill: the cellar.", Mill)]);
        List<string> In(string? map) => QuestWikiPlaces.Ordered(Data(), brief, map).Lines.Select(l => l.Text).ToList();
        Assert.Equal(["One place is enough.", "Harbour: the shed.", "Bring its key.", "Quarry: the hut.", "Old Mill: the cellar."], In(Harbour));
        // Out of a raid, and in one the brief says nothing of, it stays as it is written.
        Assert.Same(brief, QuestWikiPlaces.Ordered(Data(), brief, null));
        Assert.Same(brief, QuestWikiPlaces.Ordered(Data(), brief, HarbourNight));
        // The lines of other maps end the brief, for the details' fold; one that names no map is never among them.
        List<string> Folded(string? map) => QuestWikiPlaces.Ordered(Data(), brief, map) is var b ? b.Lines.TakeLast(b.Elsewhere).Select(l => l.Text).ToList() : [];
        Assert.Equal(["Quarry: the hut.", "Old Mill: the cellar."], Folded(Harbour));
        Assert.Equal(["Harbour: the shed.", "Old Mill: the cellar."], Folded(Quarry));
        Assert.Equal(["One place is enough.", "Quarry: the hut.", "Bring its key."], In(Quarry).Take(3));
        Assert.Empty(Folded(null));
        Assert.Empty(Folded(HarbourNight));
        // A line of several maps stays for each of them.
        var both = brief with { Lines = [Line("Either has it.", Quarry, Harbour), Line("Old Mill: the cellar.", Mill)] };
        Assert.Equal(1, QuestWikiPlaces.Ordered(Data(), both, Harbour).Elsewhere);
    }

    [Fact]
    public void In_a_raid_pictures_of_other_maps_are_marked_only_where_its_map_has_some()
    {
        List<string> Folded(string? map, params QuestPictureSet[] sets) =>
            QuestWikiPlaces.Ordered(Data(), "q1", sets, map).Where(s => s.Elsewhere).Select(s => s.Head!).ToList();
        Assert.Equal(["Quarry", "Harbour"], Folded(Mill, Many));
        Assert.Empty(Folded(null, Many));
        // None of this map: nothing is put away. One that names no map never is.
        Assert.Empty(Folded(HarbourNight, Many));
        Assert.Equal(3, QuestWikiPlaces.Ordered(Data(), "q1", [.. Many, Set("many", null, null, "all.png")], Mill).Count(s => !s.Elsewhere));
    }

    [Fact]
    public void The_corrections_file_gives_pictures_and_lines_their_maps()
    {
        var pictures = QuestWiki.ReadPictures(System.Text.Json.Nodes.JsonNode.Parse("""
            [{"quest":"q1","objective":"many","page":"P","file":"File:a.png","filePage":"https://escapefromtarkov.fandom.com/wiki/File:a.png","uploader":"u","licence":"l","map":"quarry","place":"Hut"},
             {"quest":"q1","objective":"many","page":"P","file":"File:b.png","filePage":"https://escapefromtarkov.fandom.com/wiki/File:b.png","uploader":"u","licence":"l","map":"mill","place":"Hut"}]
            """));
        Assert.Equal([(Quarry, "Hut"), (Mill, "Hut")], QuestWiki.SetsOf(pictures, "q1").Select(s => (s.Map!, s.Place!)));
        var brief = Assert.Single(QuestWiki.ReadBriefs(System.Text.Json.Nodes.JsonNode.Parse("""
            [{"quest":"q1","lang":"en","page":1,"rev":2,"title":"P","licence":"l","lines":[{"text":"There.","section":"S","anchor":"S","maps":["quarry"]},{"text":"Anywhere.","section":"S","anchor":"S"}]}]
            """)));
        Assert.Equal([1, 0], brief.Lines.Select(l => l.Maps.Count));
    }
}
