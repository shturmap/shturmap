using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// Every page, name and id in these tests is made up.
public sealed class QuestRunWikiLeftOutTests
{
    private const string Quest = "aaaaaaaaaaaaaaaaaaaa0201", Find = "aaaaaaaaaaaaaaaaaaaa0211", Shoot = "aaaaaaaaaaaaaaaaaaaa0212", Part = "aaaaaaaaaaaaaaaaaaaa0202",
        Harbour = "aaaaaaaaaaaaaaaaaaaa0220", HarbourNight = "aaaaaaaaaaaaaaaaaaaa0221", Quarry = "aaaaaaaaaaaaaaaaaaaa0222";
    private static readonly WikiMapNames Maps = new(new Dictionary<string, string>
    {
        [Harbour] = "Test Harbour", [HarbourNight] = "Test Harbour", [Quarry] = "Quarry",
    });

    private const string Page = """
        '''Dialogue of the made-up trader, long enough to be words.'''
        == Requirements ==
        * This quest is only available to made-up players
        * Pick up the made-up note from one of the following locations:
        ** In the red hut at the Old Mill on [[Test Harbour]]
        <gallery>
        File:Note hut.png|The note on the shelf
        </gallery>
        ** On the crane at the North Ridge on [[Quarry]]
        <gallery>
        File:Note crane.png|The crane
        File:Note icon.png|
        </gallery>
        == Objectives ==
        * Find the note
        == Rewards ==
        * +1,000 made-up experience points
        <gallery>
        File:Reward.png|A reward
        </gallery>
        == Guide ==
        {| class="wikitable"
        ! colspan="4" | Related Quest Items
        |-
        ! Icon
        ! Item name
        ! Amount
        ! Requirement
        |-
        | [[File:Mill key icon.png]]
        | [[Mill key]]
        | 1
        | Required
        |}
        The cellar is reached by the ladder behind the Old Mill.
        === First spawn ===
        On the shelf under the window.
        <gallery>
        File:Spawn 1.png|
        </gallery>
        """;

    private static List<WikiSection> Sections(string page = Page) => WikiSections.Parse(page);

    private static WikiQuest TraderQuest(string page = Page) => new(Quest, "Test errand", "Test Trader", 701, 801, "Test errand", page,
        [new JsonObject { ["id"] = Find, ["type"] = "findItem", ["text"] = "Find the note", ["maps"] = new JsonArray() },
            new JsonObject { ["id"] = Shoot, ["type"] = "shoot", ["text"] = "Eliminate 3 targets", ["maps"] = new JsonArray() }]) { Steps = ["Find the note"] };

    private static QuestPage PageOf(string page = Page) => new(701, 801, "Test errand", false, Sections(page), [TraderQuest(page)]);

    private static QuestCorrections.Document Data(IEnumerable<(string Text, string Section)>? lines = null, IEnumerable<string>? files = null, QuestRunWikiRead? read = null) =>
        QuestCorrections.Parse(Json(lines, files, read));

    private static string Json(IEnumerable<(string Text, string Section)>? lines = null, IEnumerable<string>? files = null, QuestRunWikiRead? read = null)
    {
        var briefs = lines is null ? [] : new List<JsonObject>
        {
            new()
            {
                ["quest"] = Quest, ["lang"] = "en", ["page"] = 701, ["rev"] = 801, ["title"] = "Test errand", ["licence"] = "Test licence",
                ["lines"] = new JsonArray([.. lines.Select(l => (JsonNode)new JsonObject { ["text"] = l.Text, ["section"] = l.Section, ["anchor"] = l.Section })]),
            },
        };
        var pictures = (files ?? []).Select(f => new JsonObject
        {
            ["quest"] = Quest, ["objective"] = Find, ["page"] = "Test errand", ["file"] = f, ["filePage"] = "https://escapefromtarkov.fandom.com/wiki/" + f.Replace(' ', '_'),
            ["uploader"] = "Made Up", ["licence"] = "Test licence",
        }).ToList();
        return QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), briefs: briefs, pictures: pictures,
            wikiRead: read?.Records).Json;
    }

    private static List<QuestRunWikiLeftOut.Unit> Check(QuestCorrections.Document data, QuestRunWikiRead? read = null, QuestPage? page = null, IReadOnlySet<string>? wanted = null, IReadOnlySet<string>? things = null, IReadOnlySet<string>? held = null) =>
        QuestRunWikiLeftOut.Check([page ?? PageOf()], data, read ?? QuestRunWikiRead.None, Maps,
            new Dictionary<string, IReadOnlySet<string>> { [Quest] = wanted ?? new HashSet<string>() }, new HashSet<string> { "File:Unlicensed.png" }, things ?? new HashSet<string>(),
            new Dictionary<long, IReadOnlySet<string>> { [701] = held ?? new HashSet<string> { Catalogue.Norm("Mill key") } });

    [Fact]
    public void Sections_know_why_they_are_not_read_and_a_repeated_heading_its_anchor()
    {
        var sections = Sections(Page + "\n=== First spawn ===\nAnother.\n== Trivia ==\nWords.\n=== More ===\nWords.");
        Assert.Equal(["", "Requirements", "Objectives", "Rewards", "Guide", "First spawn", "First spawn_2", "Trivia", "More"], sections.Select(s => s.Anchor));
        Assert.Equal([WikiLeftOut.Dialogue, null, null, WikiLeftOut.Rewards, null, null, null, WikiLeftOut.Trivia, WikiLeftOut.Trivia], sections.Select(s => s.LeftOut));
        Assert.Equal(["Guide"], sections[5].Above);
        Assert.NotEqual(sections[5].Hash, sections[6].Hash);
        // The fingerprint passes over spaces and line endings, and changes with a word.
        Assert.Equal(sections[4].Hash, Sections(Page.ReplaceLineEndings("\r\n"))[4].Hash);
        Assert.NotEqual(sections[4].Hash, Sections(Page.Replace("the ladder", "the stairs"))[4].Hash);
    }

    [Fact]
    public void A_picture_knows_the_map_its_caption_or_the_bullet_above_it_names()
    {
        var requirements = Sections()[1];
        Assert.Equal([("Note hut.png", "Test Harbour"), ("Note crane.png", "Quarry"), ("Note icon.png", "Quarry")],
            WikiSections.Pictures(requirements, Maps).Select(p => (p.File, p.Map)));
        // What to bring is read, not taken for what the quest gives.
        var bring = Sections("== Initial Equipment ==\n{|class=\"wikitable\"\n!Icon\n!Item name\n!Amount\n|-\n|x\n|[[Shed key]]\n|1\n|}")[1];
        Assert.Null(bring.LeftOut);
        Assert.Equal("Shed key", Assert.Single(WikiText.ItemTables(bring.Body, equipment: true)).Items[0].Target);
        Assert.Empty(WikiText.ItemTables(bring.Body));
        var guide = Sections("== Guide ==\n=== Test Harbour ===\nWords.\n<gallery>\nFile:A.png|\nFile:B.png|Seen from [[Quarry]]\nFile:A.png|Again\nNo prefix.png|The shed\n</gallery>\nWords [[File:Inline.png|400px|thumb|The hut]] and [[File:Small.png|30px]].");
        Assert.Equal([("A.png", "Again", "Test Harbour"), ("B.png", "Seen from [[Quarry]]", "Quarry"), ("No prefix.png", "The shed", "Test Harbour"), ("Inline.png", "The hut", "Test Harbour")],
            WikiSections.Pictures(guide[2], Maps).Select(p => (p.File, p.Caption, p.Map)));
    }

    [Fact]
    public void A_picture_its_section_gives_no_map_takes_its_names_or_the_one_before_its()
    {
        var quest = TraderQuest("== Guide ==\nTwo ways lead out.\n<gallery>\nFile:Overview.png|\nFile:QuarryWayOut2.png|\nFile:The ladder.png|\nFile:DuneWay.png|\n</gallery>\n=== Location ===\n<gallery>\nFile:Hut.png|\n</gallery>\n=== The cellar ===\n<gallery>\nFile:Cellar.png|\n</gallery>");
        quest.Objectives[0]["maps"] = new JsonArray(Harbour, Quarry);
        var where = QuestRunPictures.Where(quest, Maps);
        Assert.Equal([(null, null), (Quarry, null), (Quarry, null), (Quarry, null), (null, null), (null, "The cellar")], where.Values);
        // A map no objective of the quest is on is only a word in the file's name.
        quest.Objectives[0]["maps"] = new JsonArray(Harbour);
        Assert.Null(QuestRunPictures.Where(quest, Maps)["File:QuarryWayOut2.png"].Map);
    }

    [Fact]
    public void Everything_without_a_use_or_a_reason_is_open()
    {
        var units = Check(Data());
        string? Of(string what, string start) => Assert.Single(units, u => u.What == what && u.Shown.StartsWith(start, StringComparison.Ordinal)).Became ?? "OPEN";
        Assert.Equal(WikiLeftOut.Condition, Of("condition", ""));
        Assert.Equal("OPEN", Of("picture", "File:Note hut.png"));
        Assert.Equal(WikiLeftOut.Icon, Of("picture", "File:Note icon.png"));
        Assert.Equal(WikiLeftOut.Rewards, Of("picture", "File:Reward.png"));
        Assert.Equal("OPEN", Of("words", "• Pick up the made-up note"));
        Assert.Equal("OPEN", Of("words", "The cellar"));
        Assert.Equal("OPEN", Of("words", "On the shelf"));
        Assert.Equal("OPEN", Of("item", "Mill key"));
        Assert.Equal(WikiLeftOut.Dialogue, Of("words", "Dialogue of"));
        Assert.Contains("OPEN: 7", QuestRunWikiLeftOut.Report(units, []), StringComparison.Ordinal);
    }

    [Fact]
    public void A_used_section_is_still_open_for_a_place_or_a_map_no_line_tells()
    {
        var first = ("Test Harbour: the red hut at the Old Mill.", "Requirements");
        var units = Check(Data([first, ("Down the ladder behind it.", "Guide")], ["File:Note hut.png", "File:Note crane.png", "File:Spawn 1.png"]),
            wanted: new HashSet<string> { Catalogue.Norm("Mill key") });
        var open = units.Where(u => u.Became is null).Select(u => (u.What, u.Shown)).ToList();
        Assert.Equal([("map", "Quarry"), ("place", "• On the crane at the North Ridge on Quarry")], open);
        // A spawn told by its picture under its heading.
        Assert.Equal(WikiLeftOut.Pictured, Assert.Single(units, u => u.Section == "First spawn" && u.What == "words").Became);
        Assert.DoesNotContain(Check(Data([first, ("Quarry: on the crane at the North Ridge.", "Requirements"), ("Down the ladder.", "Guide")],
            ["File:Note hut.png", "File:Note crane.png", "File:Spawn 1.png"]), wanted: new HashSet<string> { Catalogue.Norm("Mill key") }), u => u.Became is null);
    }

    [Theory]
    [InlineData("In this quest you have to find the note in a raid.", WikiLeftOut.Objective)]
    [InlineData("Visit [[Test Trader]] in the menu through the trader screen and ask him about the hut.", WikiLeftOut.Outside)]
    [InlineData("Wait 30 minutes for the word.", WikiLeftOut.Outside)]
    [InlineData("Paint can be purchased from [[Test Trader]] level 2.", WikiLeftOut.Source)]
    [InlineData("Wait 30 minutes at the crane near the hut. Then enter the hut.", null)]
    [InlineData("Visit the hut and enter the code 27.893.", null)]
    public void Words_that_only_repeat_the_objective_or_happen_in_a_menu_are_left_out_by_rule(string words, string? became) =>
        Assert.Equal(became, Assert.Single(Check(Data(), page: PageOf("== Objectives ==\n* Find the note\n== Guide ==\n" + words)), u => u.Section == "Guide").Became);

    [Fact]
    public void A_bullet_that_is_an_item_is_no_place()
    {
        var page = PageOf("== Guide ==\nAny of these helmets:\n* The [[Made-up Mk2 helmet]]\n* By the crane at North Ridge");
        var units = Check(Data([("Wear a helmet of the list.", "Guide"), ("Then go there.", "Guide")]), page: page, things: new HashSet<string> { Catalogue.Norm("The Made-up Mk2 helmet") });
        Assert.Equal("• By the crane at North Ridge", Assert.Single(units, u => u.What == "place").Shown);
    }

    [Theory]
    [InlineData("In this quest you have to find the note. Afterwards you have to eliminate 3 targets.", WikiLeftOut.Objective)]
    [InlineData("In this quest you have to find the note in the red hut at the Old Mill.", null)]
    [InlineData("In this quest you have to find the note. It lies behind the crane.", null)]
    public void An_opening_that_sums_up_the_objectives_is_left_out_unless_it_names_more(string words, string? became) =>
        Assert.Equal(became, Assert.Single(Check(Data(), page: PageOf("== Objectives ==\n* Find the note\n* Eliminate 3 targets\n== Guide ==\n" + words)), u => u.Section == "Guide" && u.What == "words").Became);

    [Fact]
    public void A_required_key_no_objective_has_is_open()
    {
        Assert.Null(Assert.Single(Check(Data(), held: new HashSet<string>()), u => u.What == "key").Became);
        Assert.Equal(QuestRunWikiLeftOut.Used, Assert.Single(Check(Data()), u => u.What == "key").Became);
        var pages = new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, Sections()) };
        var read = QuestRunWikiRead.Of(QuestRunWikiRead.Apply(Json(), ["""{"page":701,"section":"Guide","key":"Mill key","reason":"source"}"""], pages).Json);
        Assert.Equal(WikiLeftOut.Source, Assert.Single(Check(Data(), read, held: new HashSet<string>()), u => u.What == "key").Became);
    }

    [Fact]
    public void An_item_with_a_heading_of_its_own_is_told_there()
    {
        var page = PageOf(Page + "\n=== Mill key ===\nFound in the red hut at the Old Mill.");
        Assert.Equal(WikiLeftOut.Repeats, Assert.Single(Check(Data(), page: page), u => u.What == "item").Became);
    }

    [Fact]
    public void A_review_closes_a_map_the_words_only_compare_with()
    {
        const string words = "== Guide ==\nIn the cellar of the red hut, marked like the one on Quarry.";
        var data = Data([("In the cellar of the red hut.", "Guide")]);
        Assert.Null(Assert.Single(Check(data, page: PageOf(words)), u => u.What == "map").Became);
        var read = QuestRunWikiRead.Of(QuestRunWikiRead.Apply(Json(), ["""{"page":701,"section":"Guide","map":"Quarry","reason":"nothing"}"""],
            new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, Sections(words)) }).Json);
        Assert.Equal(WikiLeftOut.Nothing, Assert.Single(Check(data, read, PageOf(words)), u => u.What == "map").Became);
    }

    [Fact]
    public void A_review_closes_a_unit_until_its_section_changes()
    {
        var pages = new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, Sections()) };
        var (json, changed) = QuestRunWikiRead.Apply(Json(),
            ["""{"page":701,"section":"First spawn","reason":"nothing"}""", """{"page":701,"section":"First spawn","files":["File:Spawn 1.png"],"reason":"repeats"}""", "",
                """{"page":701,"section":"Guide","item":"Mill key","reason":"source"}""", $$"""{"page":701,"objective":"{{Find}}","reason":"other"}"""], pages);
        Assert.Equal(4, changed);
        Assert.Equal(2, QuestCorrections.Parse(json).Run);
        var read = QuestRunWikiRead.Of(json);
        Assert.All(read.Records, r => Assert.Equal(801, r["rev"]!.GetValue<long>()));
        var units = Check(Data(), read);
        Assert.Equal(WikiLeftOut.Nothing, Assert.Single(units, u => u.Section == "First spawn" && u.What == "words").Became);
        Assert.Equal(WikiLeftOut.Repeats, Assert.Single(units, u => u.Section == "First spawn" && u.What == "picture").Became);
        Assert.Equal(WikiLeftOut.Source, Assert.Single(units, u => u.What == "item").Became);
        Assert.Equal(["other", "anywhere"], QuestRunWikiLeftOut.Objectives([PageOf()], Data(), read, new HashSet<string>(), new Dictionary<string, string>()).Select(u => u.Became));

        var changedPage = Page.Replace("under the window", "under the stairs");
        var after = Check(Data(), read, PageOf(changedPage));
        Assert.All(after.Where(u => u.Section == "First spawn"), u => Assert.Null(u.Became));
        Assert.Null(QuestRunWikiLeftOut.Objectives([PageOf(changedPage)], Data(), read, new HashSet<string>(), new Dictionary<string, string>())[0].Became);
        var (holding, dropped) = read.Against(new Dictionary<long, List<WikiSection>> { [701] = Sections(changedPage) });
        Assert.Single(holding);
        Assert.Equal(3, dropped.Count);
        // Taken back.
        Assert.Equal(3, QuestRunWikiRead.Of(QuestRunWikiRead.Apply(json, ["""{"page":701,"section":"First spawn","reason":null}"""], pages).Json).Records.Count);
    }

    [Fact]
    public void A_review_names_the_objectives_whose_place_a_picture_shows()
    {
        var file = JsonNode.Parse(Json())!.AsObject();
        file["quests"] = new JsonArray(new JsonObject { ["id"] = Quest, ["name"] = "Test errand", ["story"] = true, ["objectives"] = new JsonArray(new JsonObject { ["id"] = Find, ["type"] = "visit" }) });
        var pages = new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, Sections()) };
        string Apply(string line) => QuestRunWikiRead.Apply(file.ToJsonString(), [line], pages).Json;
        var read = QuestRunWikiRead.Of(Apply($$"""{"page":701,"section":"First spawn","file":"File:Spawn 1.png","objectives":["{{Find}}"]}"""));
        Assert.Equal([Find], Assert.Single(read.PicturesOf(701, Sections())).Value);
        Assert.Empty(read.PicturesOf(701, Sections(Page.Replace("under the window", "under the stairs"))));
        foreach (var bad in new[] { "\"objectives\":[\"" + Find + "\"]", "\"file\":\"File:Spawn 1.png\",\"objectives\":[]", "\"file\":\"File:Spawn 1.png\",\"objectives\":[\"" + Quest + "\"]",
            "\"file\":\"File:Spawn 1.png\",\"reason\":\"repeats\",\"objectives\":[\"" + Find + "\"]" })
            Assert.Contains("objectives are", Assert.Throws<JsonException>(() => Apply("{\"page\":701,\"section\":\"First spawn\"," + bad + "}")).Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("""{"page":702,"section":"Guide","reason":"nothing"}""", "no such page")]
    [InlineData("""{"page":701,"section":"Gide","reason":"nothing"}""", "no section Gide")]
    [InlineData("""{"page":701,"section":"Guide","reason":"boring"}""", "unknown reason")]
    [InlineData("""{"page":701,"section":"Guide","file":"File:Spawn 1.png","reason":"repeats"}""", "shows no")]
    [InlineData("""{"page":701,"section":"Guide","item":"Fuel","reason":"source"}""", "table has no")]
    [InlineData("""{"page":701,"section":"Guide","key":"Attic key","reason":"source"}""", "needs no")]
    [InlineData("""{"page":701,"section":"Guide","map":"Quarry","reason":"nothing"}""", "names no")]
    [InlineData("""{"page":701,"objective":"aaaaaaaaaaaaaaaaaaaa0002","keys":["key"]}""", "keys are")]
    [InlineData("""{"page":701,"section":"Guide","quests":["aaaaaaaaaaaaaaaaaaaa0999"]}""", "story parts")]
    [InlineData("""{"page":701,"section":"Guide","why":"because","reason":"nothing"}""", "unknown field why")]
    public void A_bad_review_refuses_the_file(string line, string why) => Assert.Contains(why, Assert.Throws<JsonException>(() =>
        QuestRunWikiRead.Apply(Json(), [line], new Dictionary<long, (long, List<WikiSection>)> { [701] = (801, Sections()) })).Message, StringComparison.Ordinal);

    [Fact]
    public void An_objective_nothing_tells_the_place_of_is_open_unless_the_wiki_is_silent()
    {
        List<string?> Of(QuestPage page, QuestCorrections.Document data, params string[] placed) =>
            QuestRunWikiLeftOut.Objectives([page], data, QuestRunWikiRead.None, placed.ToHashSet(), new Dictionary<string, string>()).Select(u => u.Became).ToList();
        Assert.Equal([null, "anywhere"], Of(PageOf(), Data()));
        Assert.Equal(["wiki", "anywhere"], Of(PageOf("== Objectives ==\n* Find the note\n== Rewards ==\n* Words, words and more words"), Data()));
        Assert.Equal([QuestRunWikiLeftOut.Used, "anywhere"], Of(PageOf(), Data(), Find));
        Assert.Equal([QuestRunWikiLeftOut.Used, "anywhere"], Of(PageOf(), Data(files: ["File:Note hut.png"])));
    }

    [Fact]
    public void A_pages_own_guide_templates_are_part_of_it()
    {
        const string page = "== Guide ==\n{{Test errand Harbour Guide}}\n{{Navbox quests}}\nWords {{Test errand inline}}";
        Assert.Equal(["Template:Test errand Harbour Guide"], WikiSections.OwnTemplates("Test errand", page));
        Assert.Contains("=== The hut ===", WikiSections.Expand(page, new Dictionary<string, string> { ["Template:Test errand Harbour Guide"] = "=== The hut ===\nWords." }), StringComparison.Ordinal);
    }
}
