using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// Every page, name and id in these tests is made up.
public sealed class QuestRunStoryBriefsTests : IDisposable
{
    private const string Chapter = "aaaaaaaaaaaaaaaaaaaa0100", First = "aaaaaaaaaaaaaaaaaaaa0101", Second = "aaaaaaaaaaaaaaaaaaaa0102",
        Crate = "aaaaaaaaaaaaaaaaaaaa0111", Shed = "aaaaaaaaaaaaaaaaaaaa0112", Map = "aaaaaaaaaaaaaaaaaaaa0120";
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"story-briefs-{Guid.NewGuid():N}");
    private static readonly SourceItem Source = new("spt", QuestRunSpt.Key, "test", "hash", "unused", DateTimeOffset.UnixEpoch, 1);
    private const string Page = """
        == Objectives ==
        * Locate the shed on Test Harbour
        * Find the crate on Test Harbour
        == Guide ==
        === Find the crate on Test Harbour ===
        The crate is behind the locked door at the Old Mill. Bring 2 grenades and check the second floor before leaving.
        <gallery>
        File:Crate door.png|The crate's door
        File:Crate map.png|Map of the crate
        </gallery>
        ==== Side entrance ====
        There is another entrance behind the Old Mill, reached by following the fence around the yard.
        ==== Rewards ====
        <gallery>
        File:Reward.png|A reward
        </gallery>
        === Unmatched errand ===
        The unrelated Northwatch holds 999 widgets and has nothing to do with either of these objectives.
        <gallery>
        File:Unmatched.png|An unrelated place
        </gallery>
        === Locate the shed on Test Harbour ===
        The shed is at the quiet end of Test Harbour. Walk along the fence and look behind the stacks of empty boxes.
        <gallery>
        File:Shed door.png|The shed's door
        </gallery>
        """;

    private static SptStory Story() => new(
        [new SptQuest(Chapter, "Test Chapter", null, null, null, [], [First, Second], [])],
        new Dictionary<string, SptQuest>
        {
            [First] = new(First, "Test first part", null, Chapter, null, [], [],
                [new SptObjective(Crate, "FindItem", "findItem", 1, [], false, [Map], ["crate-zone"], null,
                    Text: "Find the crate on Test Harbour")]),
            [Second] = new(Second, "Test second part", null, Chapter, null, [], [],
                [new SptObjective(Shed, "VisitPlace", "visit", 1, [], false, [Map], ["shed-zone"], null,
                    Text: "Locate the shed on Test Harbour")]),
        }, 0, 0, []);

    private static Catalogue Cat() => new([], [], new Dictionary<string, string> { [Map] = "Test Harbour" });
    private static StoryPage Wiki(string text = Page) => new(501, 601, "Test Chapter", text);

    private static List<WikiQuest> Parts(string text = Page, JudgementBook? book = null, SptStory? story = null)
    {
        story ??= Story();
        var page = Wiki(text);
        var facts = QuestRunStory.Facts(story, Source, [page], Cat(), new Dictionary<string, List<GameZone>>(), new QuestRunManifest(), book);
        return QuestRunStoryBriefs.Parts(story, [page], facts, Cat().MapTitles, Cat().TraderNames, new Dictionary<string, List<GameZone>>());
    }

    [Fact]
    public void Parts_use_the_cross_checks_matched_lines_despite_reversed_page_order()
    {
        var parts = Parts();
        var first = Assert.Single(parts, p => p.Id == First);
        var second = Assert.Single(parts, p => p.Id == Second);
        var question = QuestRunBriefs.Question(first)!;
        Assert.Equal($"brief|{First}|501", question.Key);
        Assert.Contains("Side entrance", question.Input.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("999", question.Input.ToJsonString(), StringComparison.Ordinal);
        Assert.DoesNotContain("quiet end", question.Input.ToJsonString(), StringComparison.Ordinal);
        Assert.Equal([Crate, "none", "unsure"], Assert.Single(QuestRunPictures.Questions(first), q => q.File == "File:Crate door.png").Question.Allowed);
        Assert.Equal("File:Crate door.png", Assert.Single(QuestRunPictures.Questions(first), q => q.File == "File:Crate door.png").File);
        Assert.Equal("File:Shed door.png", Assert.Single(QuestRunPictures.Questions(second)).File);
        Assert.Empty(Parts(Page.Replace("Find the crate", "Unrecognisable wording").Replace("Locate the shed", "Other unrecognisable wording")));
    }

    [Theory]
    [InlineData("Locate and repair the relay below the signal mast on Test Harbour")]
    [InlineData("Repair and locate the relay below the signal mast on Test Harbour")]
    [InlineData("Below the signal mast on Test Harbour, locate and repair the relay")]
    public void A_combined_heading_supplies_each_parts_matched_objective_regardless_of_word_order(string heading)
    {
        var story = Story();
        var locate = "Locate the relay below the signal mast on Test Harbour";
        var repair = "Repair the relay below the signal mast on Test Harbour";
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps)
        {
            [First] = story.Steps[First] with { Objectives = [story.Steps[First].Objectives[0] with { Text = locate }] },
            [Second] = story.Steps[Second] with { Objectives = [story.Steps[Second].Objectives[0] with { Text = repair }] },
        } };
        var page = "== Objectives ==\n* " + repair + "\n* " + locate + "\n== Guide ==\n=== " + heading + " ===\n"
            + "The relay is behind the signal mast. Bring the tools before entering the yard, then repair the relay.\n"
            + "<gallery>\nFile:Relay map.png|Relay location marked on map\nFile:Relay.png|The relay\n</gallery>";
        var parts = Parts(page, story: story);
        Assert.Equal(2, parts.Count);
        Assert.All(parts, part =>
        {
            Assert.Equal(heading, part.Anchor);
            Assert.NotNull(QuestRunBriefs.Question(part));
            Assert.Equal(["File:Relay map.png", "File:Relay.png"], QuestRunPictures.Questions(part).Select(q => q.File));
        });
    }

    [Fact]
    public void Repeated_line_words_in_different_parts_do_not_identify_a_guide_heading()
    {
        var story = Story();
        var facts = QuestRunStory.Facts(story, Source, [Wiki()], Cat(), new Dictionary<string, List<GameZone>>(), new QuestRunManifest());
        var page = Wiki(Page.Replace("Locate the shed on Test Harbour", "Find the crate on Test Harbour"));
        var parts = QuestRunStoryBriefs.Parts(story, [page], facts, Cat().MapTitles, Cat().TraderNames, new Dictionary<string, List<GameZone>>());
        Assert.Equal(2, parts.Count);
        Assert.All(parts, part => Assert.Empty(QuestRunPictures.Questions(part)));
    }

    private const string Requirements = "== Requirements ==\nRead the made-up letter from one of the following locations:\n* In the red hut on [[Test Harbour]]\n"
        + "<gallery>\nFile:Letter hut.png|The letter\n</gallery>\n";

    private static List<WikiQuest> PartsWith(string page, IReadOnlyDictionary<string, string>? items = null, SptStory? story = null, QuestRunWikiRead? read = null)
    {
        story ??= Story();
        var facts = QuestRunStory.Facts(story, Source, [Wiki(page)], Cat(), new Dictionary<string, List<GameZone>>(), new QuestRunManifest());
        return QuestRunStoryBriefs.Parts(story, [Wiki(page)], facts, Cat().MapTitles, Cat().TraderNames, new Dictionary<string, List<GameZone>>(), items, read);
    }

    [Fact]
    public void A_chapters_requirements_belong_to_the_part_that_sends_there_or_wants_their_item()
    {
        // Nothing says whose they are.
        Assert.All(PartsWith(Requirements + Page), p => Assert.DoesNotContain(p.Pictures!, g => g.Picture.File == "Letter hut.png"));
        var sent = PartsWith(Requirements + Page.Replace("The crate is behind", "See [[#Requirements|requirements]]. The crate is behind"));
        var first = Assert.Single(sent, p => p.Id == First);
        Assert.Contains(first.Pictures!, g => g.Picture.File == "Letter hut.png" && g.Section == "Requirements");
        Assert.Contains(first.BriefSections!, s => s.Section == "Requirements" && s.Text.Contains("red hut", StringComparison.Ordinal));
        Assert.DoesNotContain(Assert.Single(sent, p => p.Id == Second).Pictures!, g => g.Picture.File == "Letter hut.png");

        const string letter = "aaaaaaaaaaaaaaaaaaaa0130";
        var story = Story();
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps)
        {
            [Second] = story.Steps[Second] with { Objectives = [story.Steps[Second].Objectives[0] with { Items = [letter] }] },
        } };
        var wanted = PartsWith(Requirements.Replace("made-up letter", "[[Made-up letter]]") + Page, new Dictionary<string, string> { [letter] = "Made-up letter" }, story);
        Assert.Contains(Assert.Single(wanted, p => p.Id == Second).Pictures!, g => g.Picture.File == "Letter hut.png");
        Assert.DoesNotContain(Assert.Single(wanted, p => p.Id == First).Pictures!, g => g.Picture.File == "Letter hut.png");
    }

    [Fact]
    public void A_review_gives_a_section_to_the_parts_it_names_until_the_section_changes()
    {
        var section = Shturmap.Cli.Wiki.WikiSections.Parse(Page).Single(s => s.Heading == "Unmatched errand");
        QuestRunWikiRead Read(string hash) => new([new JsonObject { ["page"] = 501L, ["rev"] = 601L, ["section"] = section.Anchor, ["hash"] = hash, ["quests"] = new JsonArray(Second) }]);
        var given = Assert.Single(PartsWith(Page, read: Read(section.Hash)), p => p.Id == Second);
        Assert.Contains(given.BriefSections!, s => s.Section == "Unmatched errand");
        Assert.DoesNotContain(Assert.Single(PartsWith(Page, read: Read("000000000000")), p => p.Id == Second).BriefSections!, s => s.Section == "Unmatched errand");
    }

    private static readonly WikiMapNames Names = new(new Dictionary<string, string> { [Map] = "Test Harbour", ["aaaaaaaaaaaaaaaaaaaa0121"] = "Quarry" });

    private static readonly Dictionary<string, PictureCredit> Credits = new[] { "Letter hut.png", "Crate door.png", "Crate map.png", "Shed door.png" }
        .ToDictionary(f => "File:" + f, f => new PictureCredit("File:" + f, "https://escapefromtarkov.fandom.com/wiki/File:" + f.Replace(' ', '_'), "Made Up", null, "site", []));

    // Requirements that only a review gives a part say where the chapter starts: no picture of an objective's place, no
    // question for a model, and a section of their own in the file.
    [Fact]
    public void A_chapters_start_has_its_pictures_on_the_first_part_a_review_names_and_on_no_objective()
    {
        var page = Requirements + Page;
        var section = WikiSections.Parse(page).Single(s => WikiSections.IsRequirements(s.Heading));
        QuestRunWikiRead Read(params string[] parts) => new([new JsonObject { ["page"] = 501L, ["rev"] = 601L, ["section"] = section.Anchor, ["hash"] = section.Hash,
            ["quests"] = new JsonArray([.. parts.Select(p => (JsonNode)p)]) }]);
        var read = PartsWith(page, read: Read(Second, First));
        var first = Assert.Single(read, p => p.Id == First);
        Assert.DoesNotContain(QuestRunPictures.Questions(first), q => q.File == "File:Letter hut.png");
        // Another part it names is done there.
        Assert.Contains(QuestRunPictures.Questions(Assert.Single(read, p => p.Id == Second)), q => q.File == "File:Letter hut.png");
        Assert.Contains(first.BriefSections!, s => s.Section == "Requirements");
        Assert.Empty(Assert.Single(read, p => p.Id == Second).Start);
        var starts = QuestRunPictures.Records(QuestRunPictures.Starts(read, Names), "Test licence", Credits);
        var start = Assert.Single(starts);
        Assert.Equal((First, "File:Letter hut.png", Map, "The letter"), (start["quest"]!.GetValue<string>(), start["file"]!.GetValue<string>(), start["map"]!.GetValue<string>(), start["caption"]!.GetValue<string>()));
        Assert.Null(start["objective"]);
        var draft = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), starts: starts);
        Assert.Equal((First, Shturmap.Data.Wiki.QuestWiki.Start), (Assert.Single(QuestCorrections.Parse(draft.Json).Pictures).Quest, QuestCorrections.Parse(draft.Json).Pictures[0].Objective));
        // The way to one map is on another.
        var way = PartsWith(page.Replace("In the red hut on", "The gate to [[Quarry]] is on"), read: new QuestRunWikiRead([new JsonObject { ["page"] = 501L, ["rev"] = 601L,
            ["section"] = section.Anchor, ["hash"] = WikiSections.Parse(page.Replace("In the red hut on", "The gate to [[Quarry]] is on")).Single(s => WikiSections.IsRequirements(s.Heading)).Hash,
            ["quests"] = new JsonArray(First) }]));
        Assert.Equal(Map, Assert.Single(QuestRunPictures.Starts(way, Names)).Map);
        // A part whose own words send there, or that wants what lies there, has them as its own place.
        var sent = PartsWith(page.Replace("The crate is behind", "See [[#Requirements|requirements]]. The crate is behind"), read: Read(First));
        Assert.Empty(QuestRunPictures.Starts(sent, Names));
        Assert.Contains(QuestRunPictures.Questions(Assert.Single(sent, p => p.Id == First)), q => q.File == "File:Letter hut.png");
    }

    [Fact]
    public void A_review_says_whose_place_a_picture_shows_over_any_answer_until_its_section_changes()
    {
        var parts = PartsWith(Page);
        var section = WikiSections.Parse(Page).Single(s => s.Heading == "Find the crate on Test Harbour");
        QuestRunWikiRead Read(string objective, string hash) => new([new JsonObject { ["page"] = 501L, ["rev"] = 601L, ["section"] = section.Anchor, ["hash"] = hash,
            ["unit"] = "File:Crate door.png", ["objectives"] = new JsonArray(objective) }]);
        JudgementBook Book() => new([.. QuestRunPictures.Questions(Assert.Single(parts, p => p.Id == First)).Select(q => new JudgementAnswer(q.Question.Key, q.Question.InputHash,
            JsonValue.Create(Crate)!, "made-up reason", QuestRunJudge.Person, 1, "2026-01-01T00:00:00Z"))]);
        List<string> Of(QuestRunWikiRead read) => [.. QuestRunPictures.Place(parts, Book(), read: read).Where(p => p.File == "File:Crate door.png").Select(p => p.Objective!)];
        Assert.Equal([Crate], Of(QuestRunWikiRead.None));
        Assert.Equal([Crate], Of(Read(Crate, section.Hash)));
        // Another part's: none of this one's objectives.
        Assert.Empty(Of(Read(Shed, section.Hash)));
        Assert.Equal([Crate], Of(Read(Shed, "000000000000")));
        Assert.Null(Read(Crate, section.Hash).ReasonOf(501, section, "File:Crate door.png"));
    }

    // "The transit to Quarry" is on Test Harbour: a page's word for a map gives way to the one map what it shows is done on.
    [Fact]
    public void A_picture_of_what_is_done_on_one_map_was_taken_there()
    {
        var page = Page.Replace("The crate's door", "The crate's door at the way to Quarry");
        var part = Assert.Single(PartsWith(page), p => p.Id == First) with { Objectives = [new JsonObject { ["id"] = Crate, ["type"] = "findItem", ["text"] = "", ["maps"] = new JsonArray("Test Harbour") }] };
        string? MapOf(WikiQuest quest, params JsonObject[] settled) => QuestRunPictures.Place([quest], new JudgementBook([.. QuestRunPictures.Questions(quest).Select(q => new JudgementAnswer(q.Question.Key,
            q.Question.InputHash, JsonValue.Create(Crate)!, "made-up reason", QuestRunJudge.Person, 1, "2026-01-01T00:00:00Z"))]), Names, settled: settled).Single(p => p.File == "File:Crate door.png").Map;
        Assert.Equal(Map, MapOf(part));
        // A review gave it another map since.
        Assert.Equal("aaaaaaaaaaaaaaaaaaaa0121", MapOf(part, new JsonObject { ["id"] = First, ["objectives"] = new JsonArray(new JsonObject { ["id"] = Crate, ["maps"] = new JsonArray("aaaaaaaaaaaaaaaaaaaa0121") }) }));
        // Those to kill may be on other maps than the one the data names.
        var kills = part with { Objectives = [new JsonObject { ["id"] = Crate, ["type"] = "shoot", ["text"] = "", ["maps"] = new JsonArray("Test Harbour") }] };
        Assert.Equal("aaaaaaaaaaaaaaaaaaaa0121", MapOf(kills));
    }

    private static JsonObject Brief(string section, string first = "Bring 2 grenades for the locked door.") => new()
    {
        ["lines"] = new JsonArray(new JsonObject { ["text"] = first, ["section"] = section },
            new JsonObject { ["text"] = "Check behind the locked door.", ["section"] = section }),
    };

    [Fact]
    public void An_item_condition_keeps_its_matched_wiki_map_and_guide_without_an_spt_map()
    {
        var story = Story();
        var step = story.Steps[First];
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps)
        {
            [First] = step with { Objectives = [step.Objectives[0] with { Type = "condition", Kind = "CompletableItem", Maps = [], Zones = [] }] },
        } };
        var page = Wiki(Page.Replace("on Test Harbour", "on [[Test Harbour]]"));
        var zones = new Dictionary<string, List<GameZone>>();
        var facts = QuestRunStory.Facts(story, Source, [page], Cat(), zones, new QuestRunManifest()).Select(QuestRunRules.Decide).ToList();
        var map = Assert.Single(facts, f => f.Quest == First && f.Kind == QuestRunStory.Maps);
        Assert.Equal("R3 wiki", map.Rule);
        var parts = QuestRunStoryBriefs.Parts(story, [page], facts, Cat().MapTitles, Cat().TraderNames, zones);
        var first = Assert.Single(parts, p => p.Id == First);
        Assert.NotNull(QuestRunBriefs.Question(first));
        Assert.Equal("Test Harbour", Assert.Single(first.Objectives)["maps"]![0]!.GetValue<string>());
        var entry = Assert.Single(QuestRunStory.Entries(story, facts, zones, new HashSet<string>(), parts), q => q["id"]!.GetValue<string>() == First);
        Assert.Equal(Map, entry["objectives"]![0]!["maps"]![0]!.GetValue<string>());
        Assert.Equal("Find the crate on Test Harbour", entry["wiki"]!["anchor"]!.GetValue<string>());
        var draft = QuestRunCorrections.Build(1, facts, new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests:
            QuestRunStory.Entries(story, facts, zones, new HashSet<string>(), parts));
        var tasks = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), draft.Json, GameMode.Pve).Tasks;
        Assert.EndsWith("?curid=501#Find_the_crate_on_Test_Harbour", tasks[First].WikiLink, StringComparison.Ordinal);
        Assert.EndsWith("?curid=501", tasks[Chapter].WikiLink, StringComparison.Ordinal);
        var noMaps = Assert.Single(Parts(story: story), p => p.Id == First);
        Assert.Empty(Assert.Single(noMaps.Objectives)["maps"]!.AsArray());
        Assert.Equal([Crate, "none", "unsure"], QuestRunPictures.Questions(noMaps)[0].Question.Allowed);
        Assert.NotNull(QuestRunBriefs.Question(noMaps));
    }

    [Fact]
    public void An_unmatched_part_still_links_to_its_chapters_page()
    {
        var story = Story();
        var facts = QuestRunStory.Facts(story, Source, [Wiki("== Objectives ==\n* Unrelated objective")], Cat(),
            new Dictionary<string, List<GameZone>>(), new QuestRunManifest()).Select(QuestRunRules.Decide).ToList();
        var entries = QuestRunStory.Entries(story, facts, new Dictionary<string, List<GameZone>>(), new HashSet<string>());
        Assert.All(entries, q => Assert.Equal(501, q["wiki"]!["page"]!.GetValue<long>()));
        Assert.All(entries, q => Assert.Null(q["wiki"]!["anchor"]));
        foreach (var q in entries.Where(q => q["chapter"] is not null))
            q.Remove("wiki");
        var draft = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries);
        var loaded = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), draft.Json, GameMode.Pve).Tasks;
        Assert.Equal(loaded[Chapter].WikiLink, loaded[First].WikiLink);
        entries[0]["wiki"]!["anchor"] = 12;
        Assert.Throws<JsonException>(() => QuestRunCorrections.Build(1, [],
            new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries));
    }

    [Fact]
    public void A_wiki_map_disagreement_keeps_the_spt_map_as_other_and_no_mark_on_the_wrong_map()
    {
        var story = Story();
        var step = story.Steps[First];
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps)
        {
            [First] = step with { Objectives = [step.Objectives[0] with { Maps = ["wrong-map"] }] },
        } };
        var zones = new Dictionary<string, List<GameZone>> { ["crate-zone"] = [new("wrong-map", 1, 2, 3)] };
        var page = Wiki(Page.Replace("on Test Harbour", "on [[Test Harbour]]"));
        var facts = QuestRunStory.Facts(story, Source, [page], Cat(), zones, new QuestRunManifest()).Select(QuestRunRules.Decide).ToList();
        var entry = Assert.Single(QuestRunStory.Entries(story, facts, zones, new HashSet<string>()), q => q["id"]!.GetValue<string>() == First);
        var objective = entry["objectives"]![0]!;
        Assert.Equal(Map, objective["maps"]![0]!.GetValue<string>());
        Assert.Equal("wrong-map", objective["other"]!["maps"]![0]!.GetValue<string>());
        Assert.Null(objective["place"]);
        Assert.Equal("wrong-map", objective["other"]!["place"]!["map"]!.GetValue<string>());
    }

    [Fact]
    public void Story_briefs_use_the_same_import_checks_and_draft_under_the_part_id()
    {
        var part = Assert.Single(Parts(), p => p.Id == First);
        var question = QuestRunBriefs.Question(part)!;
        var section = "Find the crate on Test Harbour";
        var book = new JudgementBook([]);
        QuestRunBriefs.Records([part], book, "Test licence");
        QuestRunJudge.Write(_root, book);
        var path = Path.Combine(_root, "answers.jsonl");
        void Write(JsonObject answer) => File.WriteAllText(path, new JsonObject
        {
            ["key"] = question.Key, ["answer"] = answer, ["why"] = "made-up reason",
        }.ToJsonString());
        Write(Brief(section, "Bring 999 grenades to the Northwatch."));
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, path, "test-model"));
        Write(Brief(section, "Walk to the Northwatch for the crate."));
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, path, "test-model"));
        Write(Brief("Unmatched errand"));
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, path, "test-model"));
        Write(Brief(section));
        Assert.Equal(1, QuestRunJudge.Import(_root, path, "test-model"));
        var answer = new JudgementAnswer(question.Key, question.InputHash, Brief(section), "made-up reason", QuestRunJudge.Person, 1, "2026-01-01T00:00:00Z");
        var record = Assert.Single(QuestRunBriefs.Records([part], new JudgementBook([answer]), "Test licence"));
        Assert.Equal(First, record["quest"]!.GetValue<string>());
        Assert.Equal(section, record["lines"]![0]!["anchor"]!.GetValue<string>());
        Assert.NotEqual(question.InputHash, QuestRunBriefs.Question(Assert.Single(Parts(Page.Replace("2 grenades", "3 grenades")), p => p.Id == First))!.InputHash);
    }

    [Fact]
    public void A_model_matched_line_owns_the_guide_section_too()
    {
        var page = Wiki(Page.Replace("Find the crate on Test Harbour", "Read the inscription above the crate"));
        var story = Story();
        var pending = new JudgementBook([]);
        QuestRunStory.Facts(story, Source, [page], Cat(), new Dictionary<string, List<GameZone>>(), new QuestRunManifest(), pending);
        var match = Assert.Single(pending.Pending, j => j.Type == QuestRunJudge.MatchJudgement);
        var answer = new JudgementAnswer(match.Key, match.InputHash, JsonValue.Create(Crate)!, "made-up reason", QuestRunJudge.Person, 1, "2026-01-01T00:00:00Z");
        var parts = Parts(page.Source, new JudgementBook([answer]));
        Assert.NotNull(QuestRunBriefs.Question(Assert.Single(parts, p => p.Id == First)));
        Assert.Equal("File:Crate door.png", Assert.Single(QuestRunPictures.Questions(Assert.Single(parts, p => p.Id == First)), q => q.File == "File:Crate door.png").File);
    }

    [Fact]
    public void Objectives_only_parts_are_known_none_briefs()
    {
        var parts = Parts("== Objectives ==\n* Find the crate on Test Harbour\n* Locate the shed on Test Harbour\n");
        Assert.Equal(2, parts.Count);
        Assert.All(parts, p => Assert.Null(QuestRunBriefs.Question(p)));
        var known = QuestRunBriefs.Known(parts).ToList();
        Assert.Equal(2, known.Count);
        Assert.All(known, k => Assert.Equal("none", k.Answer));
    }

    [Fact]
    public void Guide_headings_can_match_the_objective_sections_and_keep_the_real_duplicate_anchor()
    {
        var text = Page.Replace("* Locate the shed on Test Harbour", "=== Shed errand ===\n* Locate the shed on Test Harbour")
            .Replace("* Find the crate on Test Harbour", "=== Crate errand ===\n* Find the crate on Test Harbour")
            .Replace("=== Find the crate on Test Harbour ===", "=== Crate errand ===")
            .Replace("=== Locate the shed on Test Harbour ===", "=== Shed errand ===");
        var first = Assert.Single(Parts(text), p => p.Id == First);
        var question = QuestRunBriefs.Question(first)!;
        Assert.Contains("Crate errand_2", question.Input["sections"]!.AsArray().Select(s => s!["section"]!.GetValue<string>()));
        Assert.Equal("Crate errand_2", Assert.Single(QuestRunPictures.Questions(first), q => q.File == "File:Crate door.png").Question.Input["section"]!.GetValue<string>());
    }

    [Fact]
    public void Each_fragment_of_a_guide_heading_can_use_an_objective_or_its_heading()
    {
        var page = Page.Replace("* Find the crate on Test Harbour", "=== Crate errand ===\n* Find the crate on Test Harbour")
            .Replace("=== Find the crate on Test Harbour ===", "=== Crate errand / Locate the shed on Test Harbour ===");
        var first = Assert.Single(Parts(page), p => p.Id == First);
        Assert.Contains("Crate errand / Locate the shed on Test Harbour", QuestRunBriefs.Question(first)!.Input["sections"]!.AsArray()
            .Select(s => s!["section"]!.GetValue<string>()));
    }

    [Fact]
    public void Objective_section_galleries_follow_the_matched_lines_and_extra_prose_is_not_a_known_none()
    {
        const string page = """
            == Objectives ==
            === Crate errand ===
            * Find the crate on Test Harbour
            <gallery>
            File:Crate door.png|The crate's door
            </gallery>
            === Shed errand ===
            * Locate the shed on Test Harbour
            <gallery>
            File:Shed door.png|The shed's door
            </gallery>
            """;
        var first = Assert.Single(Parts(page), p => p.Id == First);
        Assert.Equal("File:Crate door.png", Assert.Single(QuestRunPictures.Questions(first), q => q.File == "File:Crate door.png").File);
        var extra = Parts(page.Replace("=== Crate errand ===", "=== Crate errand ===\nExtra instructions beyond the objectives go here."));
        Assert.Empty(QuestRunBriefs.Known(extra));
    }

    [Fact]
    public void Unmatched_mapless_objectives_are_candidates_without_exporting_spt_text()
    {
        var story = Story();
        var first = story.Steps[First];
        var extra = new SptObjective("aaaaaaaaaaaaaaaaaaaa0113", "VisitPlace", "visit", 1, [], false, [], [], null,
            Text: "Private made-up SPT text with no matching wiki line");
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps) { [First] = first with { Objectives = [.. first.Objectives, extra] } } };
        var part = Assert.Single(Parts(story: story), p => p.Id == First);
        var question = Assert.Single(QuestRunPictures.Questions(part), q => q.File == "File:Crate door.png").Question;
        Assert.Contains(extra.Id, question.Allowed);
        var candidate = Assert.Single(question.Input["candidates"]!.AsArray(), c => c!["id"]!.GetValue<string>() == extra.Id)!;
        Assert.Equal("visit", candidate["type"]!.GetValue<string>());
        Assert.Equal("visit", candidate["text"]!.GetValue<string>());
        Assert.Empty(candidate["maps"]!.AsArray());
        Assert.DoesNotContain(extra.Text!, question.Input.ToJsonString(), StringComparison.Ordinal);
    }

    private QuestRunManifest Manifest()
    {
        Directory.CreateDirectory(_root);
        var path = Path.Combine(_root, "page.json");
        File.WriteAllText(path, JsonSerializer.Serialize(new WikiPageSource("Test Chapter", 501, 601, 0, DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, Page)));
        return new QuestRunManifest
        {
            WikiIndex = new WikiIndex([new WikiCategory(WikiMissing.StoryCategory, [new WikiMember(501, "Test Chapter", false)])], []),
            Items = [new SourceItem("wiki", "page:501", "601", "hash", path, DateTimeOffset.UnixEpoch, 1)],
        };
    }

    [Fact]
    public void Item_positions_reuse_the_snapshot_and_keep_alternatives_on_the_objectives_maps()
    {
        var manifest = Manifest();
        var path = Path.Combine(_root, "maps.json");
        File.WriteAllText(path, """
            {"data":{"maps":[
              {"id":"aaaaaaaaaaaaaaaaaaaa0120","lootLoose":[
                {"position":{"x":1,"y":2,"z":3},"items":["test-item"]},
                {"position":{"x":4,"y":5,"z":6},"items":["test-item"]}]},
              {"id":"other-map","lootLoose":[{"position":{"x":7,"y":8,"z":9},"items":["test-item"]}]}
            ]}}
            """);
        manifest.Items.Add(new SourceItem("tarkov.dev", "pve/maps", "test", "hash", path, DateTimeOffset.UnixEpoch, 1));
        var taskPath = Path.Combine(_root, "tasks.json");
        File.WriteAllText(taskPath, """
            {"data":{"tasks":[{"id":"test-quest","objectives":[
              {"type":"findQuestItem","questItem":"quest-item","possibleLocations":[
                {"map":"quest-map","positions":[{"x":10,"y":11,"z":12}]}]}
            ]}]}}
            """);
        manifest.Items.Add(new SourceItem("tarkov.dev", "pve/tasks", "test", "hash", taskPath, DateTimeOffset.UnixEpoch, 1));
        var itemPlaces = QuestRunStory.ReadItemPlaces(manifest);
        Assert.Equal(3, itemPlaces["test-item"].Count);
        Assert.Equal("quest-map", Assert.Single(itemPlaces["quest-item"]).Map);
        var story = Story();
        var step = story.Steps[First];
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps)
        {
            [First] = step with { Objectives = [step.Objectives[0] with { Items = ["test-item"], Zones = [] }] },
        } };
        var entries = QuestRunStory.Entries(story, [], new Dictionary<string, List<GameZone>>(), new HashSet<string>(), itemPlaces: itemPlaces);
        var draft = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries);
        var task = QuestCorrections.Apply(new Dictionary<string, ApiTask>(), draft.Json, GameMode.Pve).Tasks[First];
        var location = Assert.Single(Assert.Single(task.Objectives!).PossibleLocations!);
        Assert.Equal(Map, location.Map);
        Assert.Equal([1d, 4d], location.Positions!.Select(p => p.X));
        Assert.Null(Assert.Single(task.Objectives!).Zones);
        Assert.Empty(QuestRunStory.ItemPlaces(step.Objectives[0] with { Type = "giveItem" }, [], itemPlaces));
        var first = entries.First(q => q["id"]!.GetValue<string>() == First);
        first["objectives"]![0]!["possibleLocations"]![0]!["positions"]![0]!["x"] = null;
        Assert.Throws<JsonException>(() => QuestRunCorrections.Build(1, [],
            new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries));
    }

    [Fact]
    public void The_shared_quest_list_includes_story_parts_from_the_manifests_matched_facts()
    {
        var manifest = Manifest();
        var templates = new JsonObject();
        foreach (var step in Story().Steps.Values)
        {
            var o = step.Objectives[0];
            templates[step.Id] = new JsonObject
            {
                ["isStoryQuest"] = true, ["location"] = Map,
                ["localization"] = new JsonObject { ["en"] = new JsonObject { [o.Id] = o.Text } },
                ["conditions"] = new JsonObject { ["AvailableForFinish"] = new JsonArray(new JsonObject
                {
                    ["id"] = o.Id, ["conditionType"] = "VisitPlace", ["target"] = o.Zones[0],
                }) },
            };
        }
        templates[Chapter] = new JsonObject
        {
            ["isStoryQuest"] = true,
            ["localization"] = new JsonObject { ["en"] = new JsonObject { [Chapter + " name"] = "Test Chapter" } },
            ["conditions"] = new JsonObject { ["AvailableForFinish"] = new JsonArray([.. new[] { First, Second }.Select(id => (JsonNode)new JsonObject
            {
                ["id"] = "aaaaaaaaaaaaaaaaaaaa013" + id[^1], ["conditionType"] = "Quest", ["target"] = id,
            })]) },
        };
        var path = Path.Combine(_root, "templates.json");
        File.WriteAllText(path, templates.ToJsonString());
        manifest.Items.Add(Source with { Path = path, Hash = QuestRunReader.Hash(templates.ToJsonString()) });
        var facts = QuestRunStory.Facts(Story(), Source, [Wiki()], Cat(), new Dictionary<string, List<GameZone>>(), manifest);
        var parts = QuestRunPictures.Quests(manifest, facts);
        Assert.Equal([First, Second], parts.Select(p => p.Id));
        Assert.All(parts, p => Assert.NotNull(QuestRunBriefs.Question(p)));
        Assert.Equal(2, QuestRunPictures.Questions(Assert.Single(parts, p => p.Id == First)).Count);
        Assert.Single(QuestRunPictures.Questions(Assert.Single(parts, p => p.Id == Second)));
    }

    [Fact]
    public async Task Offline_credits_include_story_gallery_files_without_fetching_pages()
    {
        var manifest = Manifest();
        using var client = WikiApi.CreateClient("Shturmap-test");
        var pictures = new QuestRunPictures(new WikiApi(client, Path.Combine(_root, "cache", "wiki")), Path.Combine(_root, "cache"));
        await pictures.ReadAsync(manifest, _root, offline: true, item => { manifest.Items.Add(item); return item; });
        Assert.Equal(0, manifest.WikiCreditRequests);
        // Credits cover possible galleries before matching, including the unmatched section, including maps but no rewards.
        Assert.Equal(4, manifest.Counts["wiki gallery pictures"]);
        Assert.Equal(4, Assert.Single(manifest.Items, i => i.Source == QuestRunPictures.Source).Count);
    }

    [Fact]
    public void Story_gallery_maps_have_known_answers_only_when_every_mark_settles_to_one_objective()
    {
        var part = Assert.Single(Parts(), p => p.Id == First);
        var zones = new Dictionary<string, List<GameZone>>
        {
            ["crate-zone"] = [new GameZone(Map, 10, 0, 10) { Footprint = [(8, 8), (12, 8), (12, 12), (8, 12)], Bottom = -5, Top = 5 }],
            ["shed-zone"] = [new GameZone(Map, 50, 0, 50) { Footprint = [(48, 48), (52, 48), (52, 52), (48, 52)], Bottom = -5, Top = 5 }],
        };
        MapMark Mark(double at) => new(501, "Test Chapter", 601, true, null, null, "Crate map.png", "hash", Map, "Test Harbour", [Map],
            1, 2, at, at, "wiki-maps/crops/test.png", null, null, null, null, []);
        var known = Assert.Single(QuestRunPictures.Known([part], [Mark(10)], zones));
        Assert.Equal(Crate, known.Answer);
        Assert.Empty(QuestRunPictures.Known([part], [Mark(10), Mark(50)], zones));
        Assert.Empty(QuestRunPictures.Known([part], [Mark(30)], zones));
        Assert.Empty(QuestRunPictures.Known([part], [Mark(10) with { Rev = 602 }], zones));
    }

    [Fact]
    public void Pictures_and_briefs_round_trip_through_the_corrections_draft_with_part_ids()
    {
        var part = Assert.Single(Parts(), p => p.Id == First);
        var brief = QuestRunBriefs.Question(part)!;
        var picture = Assert.Single(QuestRunPictures.Questions(part), q => q.File == "File:Crate door.png").Question;
        JudgementAnswer Answer(Judgement q, JsonNode a) => new(q.Key, q.InputHash, a, "made-up reason", QuestRunJudge.Person, 1, "2026-01-01T00:00:00Z");
        var book = new JudgementBook([Answer(brief, Brief("Find the crate on Test Harbour")), Answer(picture, JsonValue.Create(Crate)!)]);
        var briefs = QuestRunBriefs.Records([part], book, "Test licence");
        var pictures = QuestRunPictures.Records(QuestRunPictures.Place([part], book), "Test licence", new Dictionary<string, PictureCredit>
        {
            ["File:Crate door.png"] = new("File:Crate door.png", "https://escapefromtarkov.fandom.com/wiki/File:Crate_door.png", "Made Up", null, "site", []),
        });
        var draft = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), briefs: briefs, pictures: pictures);
        var parsed = QuestCorrections.Parse(draft.Json);
        Assert.Equal(First, Assert.Single(parsed.Briefs).Quest);
        Assert.Equal(First, Assert.Single(parsed.Pictures).Quest);
        Assert.Equal(Crate, Assert.Single(parsed.Pictures).Objective);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }
}
