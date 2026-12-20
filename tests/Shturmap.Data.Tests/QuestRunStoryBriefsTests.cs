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
        Assert.Equal([Crate, "none", "unsure"], Assert.Single(QuestRunPictures.Questions(first)).Question.Allowed);
        Assert.Equal("File:Crate door.png", Assert.Single(QuestRunPictures.Questions(first)).File);
        Assert.Equal("File:Shed door.png", Assert.Single(QuestRunPictures.Questions(second)).File);
        Assert.Empty(Parts(Page.Replace("Find the crate", "Unrecognisable wording").Replace("Locate the shed", "Other unrecognisable wording")));
    }

    private static JsonObject Brief(string section, string first = "Bring 2 grenades for the locked door.") => new()
    {
        ["lines"] = new JsonArray(new JsonObject { ["text"] = first, ["section"] = section },
            new JsonObject { ["text"] = "Check behind the locked door.", ["section"] = section }),
    };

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
        Assert.Equal("File:Crate door.png", Assert.Single(QuestRunPictures.Questions(Assert.Single(parts, p => p.Id == First))).File);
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
        Assert.Equal("Crate errand_2", Assert.Single(QuestRunPictures.Questions(first)).Question.Input["section"]!.GetValue<string>());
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
        Assert.Equal("File:Crate door.png", Assert.Single(QuestRunPictures.Questions(first)).File);
        var extra = Parts(page.Replace("=== Crate errand ===", "=== Crate errand ===\nExtra instructions beyond the objectives go here."));
        Assert.Empty(QuestRunBriefs.Known(extra));
    }

    [Fact]
    public void Unmatched_objectives_with_maps_are_candidates_without_exporting_spt_text()
    {
        var story = Story();
        var first = story.Steps[First];
        var extra = new SptObjective("aaaaaaaaaaaaaaaaaaaa0113", "VisitPlace", "visit", 1, [], false, [Map], [], null,
            Text: "Private made-up SPT text with no matching wiki line");
        story = story with { Steps = new Dictionary<string, SptQuest>(story.Steps) { [First] = first with { Objectives = [.. first.Objectives, extra] } } };
        var part = Assert.Single(Parts(story: story), p => p.Id == First);
        var question = Assert.Single(QuestRunPictures.Questions(part)).Question;
        Assert.Contains(extra.Id, question.Allowed);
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
        Assert.All(parts, p => Assert.Single(QuestRunPictures.Questions(p)));
    }

    [Fact]
    public async Task Offline_credits_include_story_gallery_files_without_fetching_pages()
    {
        var manifest = Manifest();
        using var client = WikiApi.CreateClient("Shturmap-test");
        var pictures = new QuestRunPictures(new WikiApi(client, Path.Combine(_root, "cache", "wiki")), Path.Combine(_root, "cache"));
        await pictures.ReadAsync(manifest, _root, offline: true, item => { manifest.Items.Add(item); return item; });
        Assert.Equal(0, manifest.WikiCreditRequests);
        // Credits cover possible galleries before matching, including the unmatched section, but no maps or rewards.
        Assert.Equal(3, manifest.Counts["wiki gallery pictures"]);
        Assert.Equal(3, Assert.Single(manifest.Items, i => i.Source == QuestRunPictures.Source).Count);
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
        var picture = Assert.Single(QuestRunPictures.Questions(part)).Question;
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
