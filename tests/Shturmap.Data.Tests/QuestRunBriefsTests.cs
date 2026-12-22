using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The check run's raid briefs and wiki pictures (docs/QUESTVIEW.md §9, §10) on a made-up quest page: every title,
// line, file, uploader and id is invented.
public sealed class QuestRunBriefsTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"briefs-{Guid.NewGuid():N}");
    private const string At = "2026-01-01T00:00:00.0000000+00:00", Quest = "aaaaaaaaaaaaaaaaaaaa0001", Obj = "aaaaaaaaaaaaaaaaaaaa0002",
        Other = "aaaaaaaaaaaaaaaaaaaa0003";

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    private const string Page = """
        {{Infobox quest|name=Test Errand}}
        == Objectives ==
        * Find the made-up crate in the Old Mill on Test Harbour
        == Guide ==
        The crate is on the second floor of the Old Mill, behind the locked door. Bring the Mill key and 2 grenades.
        <gallery>
        File:Mill outside.png|The Old Mill from the road
        File:Mill crate map.png|Map of the crate
        File:Mill door.jpg
        </gallery>
        === Second spawn ===
        Sometimes it is in the shed east of the Old Mill instead.
        == Rewards ==
        <gallery>
        File:Reward thing.png|A reward
        </gallery>
        == Trivia ==
        Nothing here matters for a raid, and this sentence is long enough to count.
        """;

    private static WikiQuest Errand(string content = Page) => new(Quest, "Test Errand", "Test Trader", 501, 601, "Test Errand", content,
        [new JsonObject { ["id"] = Obj, ["text"] = "Find the crate", ["maps"] = new JsonArray("Test Harbour") },
         new JsonObject { ["id"] = Other, ["text"] = "Visit the shed", ["maps"] = new JsonArray("Test Harbour") }])
    {
        Steps = ["Find the crate", "Visit the shed", "Hand over the crate"],
    };

    private static JsonObject Brief(params (string Text, string Section)[] lines) => new()
    {
        ["lines"] = new JsonArray([.. lines.Select(l => (JsonNode)new JsonObject { ["text"] = l.Text, ["section"] = l.Section })]),
    };

    private static JudgementAnswer Answer(Judgement j, JsonNode answer, string model = "test-model") => new(j.Key, j.InputHash, answer, "made-up reason", model, 1, At);

    [Fact]
    public void Version_three_picture_answers_replay_and_only_unsure_answers_are_reasked()
    {
        var questions = QuestRunPictures.Questions(Errand()).Select(q => q.Question).ToList();
        JudgementAnswer Previous(Judgement q, string word) => Answer(q, JsonValue.Create(word)!) with
        {
            InputHash = QuestRunJudge.PreviousPictureHash(q)!,
        };
        var book = new JudgementBook([Previous(questions[0], Obj), Previous(questions[1], "unsure"), Previous(questions[2], "none")]);
        QuestRunPictures.Place([Errand()], book);
        Assert.Empty(book.Pending);
        Assert.Equal(questions[1].Key, Assert.Single(book.Unsure).Key);
        QuestRunJudge.Write(_root, book);
        QuestRunJudge.Export(_root, 50, "picture", reask: true);
        var batch = File.ReadAllText(Path.Combine(QuestRunJudge.PromptsFolder(_root), "batch-001.txt"));
        Assert.Contains("prompt version 4", batch, StringComparison.Ordinal);
        Assert.Contains(questions[1].Key, batch, StringComparison.Ordinal);
        Assert.DoesNotContain(questions[0].Key, batch, StringComparison.Ordinal);
        Assert.DoesNotContain(questions[2].Key, batch, StringComparison.Ordinal);
        var changed = questions[0] with { Input = (JsonObject)questions[0].Input.DeepClone(), InputHash = "changed" };
        changed.Input["caption"] = "Different evidence";
        Assert.Null(book.Ask(changed));
        Assert.Equal(changed.Key, Assert.Single(book.Pending).Key);
    }

    [Fact]
    public void A_picture_set_is_validated_imported_and_drafted_under_each_objective()
    {
        var question = QuestRunPictures.Questions(Errand())[0].Question;
        var book = new JudgementBook([]);
        book.Ask(question);
        QuestRunJudge.Write(_root, book);
        QuestRunJudge.Export(_root, 50, "picture");
        var path = Path.Combine(_root, "answers.jsonl");
        void Write(JsonNode answer) => File.WriteAllText(path, new JsonObject
        {
            ["key"] = question.Key, ["answer"] = answer, ["why"] = "The same equipment serves both objectives.",
        }.ToJsonString());
        foreach (var bad in new JsonArray[] { new(), new(Obj), new(Obj, Obj), new(Obj, "none"), new(Obj, "unsure"), new(Obj, "unknown"), new(Obj, 4) })
        {
            Write(bad);
            Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, path, "test-model"));
        }
        Write(new JsonArray(Obj, Other));
        Assert.Equal(1, QuestRunJudge.Import(_root, path, "test-model"));
        var placed = QuestRunPictures.Place([Errand()], new JudgementBook(QuestRunJudge.ReadAnswers(QuestRunJudge.AnswersPath(_root))));
        Assert.Equal([Obj, Other], placed.Select(p => p.Objective));
        var records = QuestRunPictures.Records(placed, "Test licence", new Dictionary<string, PictureCredit>
        {
            ["File:Mill outside.png"] = new("File:Mill outside.png", "https://escapefromtarkov.fandom.com/wiki/File:Mill_outside.png", "Made Up", null, "site", []),
        });
        var draft = QuestRunCorrections.Build(1, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), pictures: records);
        var pictures = QuestCorrections.Parse(draft.Json).Pictures;
        var sets = Shturmap.Data.Wiki.QuestWiki.SetsOf(pictures, Quest);
        Assert.Equal([Obj, Other], sets.Select(s => s.Objective));
        Assert.All(sets, s => Assert.Equal("File:Mill outside.png", Assert.Single(s.Pictures).File));
        Assert.Equal(4, QuestRunJudge.PicturePromptVersion);
    }

    [Fact]
    public void Pending_curated_picture_checks_are_exported_without_resolving_the_queue()
    {
        var question = QuestRunPictures.Questions(Errand())[0].Question;
        var unsure = QuestRunPictures.Questions(Errand())[1].Question;
        var sure = QuestRunPictures.Questions(Errand())[2].Question;
        var book = new JudgementBook([Answer(unsure, JsonValue.Create("unsure")!), Answer(sure, JsonValue.Create(Other)!)]);
        book.Ask(question);
        book.Ask(unsure);
        book.Ask(sure);
        Directory.CreateDirectory(QuestRunJudge.Folder(_root));
        var curated = new[] { new CuratedKnown(question.Key, QuestRunJudge.PreviousPictureHash(question)!, Obj), new CuratedKnown(unsure.Key, unsure.InputHash, Obj) };
        File.WriteAllLines(QuestRunJudge.CuratedPath(_root), curated.Select(c => JsonSerializer.Serialize(c, QuestRunReader.Json)));
        Assert.Empty(QuestRunJudge.Write(_root, book));
        Assert.Equal(2, QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root)).Count);
        QuestRunJudge.Export(_root, 50, "picture", reask: true);
        var known = File.ReadAllText(Path.Combine(QuestRunJudge.PromptsFolder(_root), "known.txt"));
        Assert.Contains(question.Key, known, StringComparison.Ordinal);
        Assert.Contains(unsure.Key, known, StringComparison.Ordinal);
        Assert.DoesNotContain(sure.Key, known, StringComparison.Ordinal);
        Assert.Equal(question.Key, Assert.Single(QuestRunJudge.ReadPending(QuestRunJudge.PendingPath(_root))).Key);
        Assert.Equal(unsure.Key, Assert.Single(QuestRunJudge.ReadPending(QuestRunJudge.ReaskPath(_root))).Key);
    }

    [Fact]
    public void A_brief_question_gives_the_pages_objectives_guide_and_notes_by_heading()
    {
        var sections = QuestRunBriefs.Sections(Page);
        Assert.Equal(["Objectives", "Guide", "Second spawn"], sections.Select(s => s.Section));
        Assert.DoesNotContain("gallery", sections[1].Text, StringComparison.OrdinalIgnoreCase);
        var question = QuestRunBriefs.Question(Errand())!;
        Assert.Equal($"brief|{Quest}|501", question.Key);
        Assert.Equal(["none", "unsure"], question.Allowed);
        Assert.Equal(601, question.Input["rev"]!.GetValue<long>());
        // A new revision is a new question.
        Assert.NotEqual(question.InputHash, QuestRunBriefs.Question(Errand(Page.Replace("2 grenades", "3 grenades")))!.InputHash);
        Assert.Null(QuestRunBriefs.Question(Errand("== Objectives ==\n* Find the made-up crate somewhere\n")));
    }

    [Fact]
    public void Each_line_is_checked_against_its_section()
    {
        var input = QuestRunBriefs.Question(Errand())!.Input;
        Assert.Null(QuestRunBriefs.Problem(input, Brief(("Second floor of the Old Mill, behind the locked door.", "Guide"),
            ("Bring the Mill key and 2 grenades.", "Guide"), ("It may be in the shed east of the mill.", "Second spawn"))));
        Assert.Contains("3 is not in Guide", QuestRunBriefs.Problem(input, Brief(("Bring 3 grenades to the Old Mill.", "Guide"), ("Check the crate.", "Guide"))));
        Assert.Contains("Lighthouse is not in", QuestRunBriefs.Problem(input, Brief(("The crate is at the Lighthouse instead.", "Guide"), ("Check the crate.", "Guide"))));
        Assert.Contains("not one of the question's sections", QuestRunBriefs.Problem(input, Brief(("Behind the locked door.", "Trivia"), ("Check the crate.", "Guide"))));
        // One fact is one line; a page of several places has a line for each.
        Assert.Null(QuestRunBriefs.Problem(input, Brief(("Behind the locked door.", "Guide"))));
        Assert.Contains("1 to 4 lines", QuestRunBriefs.Problem(input, Brief([.. Enumerable.Repeat(("Behind the locked door.", "Guide"), 5)])));
        Assert.Contains("1 to 4 lines", QuestRunBriefs.Problem(input, Brief()));
        Assert.NotNull(QuestRunBriefs.Problem(input, JsonValue.Create("lines")!));
    }

    [Fact]
    public void A_brief_question_names_the_quests_keys_and_items_and_a_line_may_name_them()
    {
        var plain = QuestRunBriefs.Question(Errand())!;
        Assert.Null(plain.Input["keys"]);
        Assert.Null(plain.Input["items"]);
        var question = QuestRunBriefs.Question(Errand() with { Keys = ["Pump room 306 key"], Items = [("Made-up crate", 1)] })!;
        Assert.Equal(["Pump room 306 key"], question.Input["keys"]!.AsArray().Select(k => k!.GetValue<string>()));
        Assert.Equal(("Made-up crate", 1), (question.Input["items"]![0]!["name"]!.GetValue<string>(), question.Input["items"]![0]!["count"]!.GetValue<int>()));
        Assert.NotEqual(plain.InputHash, question.InputHash);
        Assert.Null(QuestRunBriefs.Problem(question.Input, Brief(("Bring the Pump room 306 key for the locked door.", "Guide"), ("Second floor of the Old Mill.", "Guide"))));
        Assert.Null(QuestRunBriefs.Problem(question.Input, Brief(("Find 1 Made-up crate on the second floor.", "Guide"), ("Second floor of the Old Mill.", "Guide"))));
        Assert.Contains("306 is not in Guide", QuestRunBriefs.Problem(plain.Input, Brief(("Bring the Pump room 306 key for the locked door.", "Guide"), ("Check the crate.", "Guide"))));
    }

    [Fact]
    public void A_names_possessive_or_plural_s_is_held_where_the_name_is()
    {
        var input = QuestRunBriefs.Question(Errand(Page.Replace("behind the locked door.", "behind the locked door. PMC's guard the Mill.")))!.Input;
        Assert.Null(QuestRunBriefs.Problem(input, Brief(("Go to the Mill's second floor, behind the locked door.", "Guide"), ("Some PMCs guard the Mill too.", "Guide"))));
        Assert.Contains("Lighthouse's is not in Guide", QuestRunBriefs.Problem(input, Brief(("Check the Lighthouse's crate instead.", "Guide"), ("Check the crate.", "Guide"))));
    }

    [Fact]
    public void A_number_with_a_leading_point_or_thousands_separators_is_held_whole()
    {
        var input = QuestRunBriefs.Question(Errand(Page.Replace("and 2 grenades.", "and 2 grenades. Use .338 rounds; the bounty is 1,000,000 roubles.")))!.Input;
        Assert.Null(QuestRunBriefs.Problem(input, Brief(("Bring .338 rounds for the locked door.", "Guide"), ("The bounty is 1,000,000 roubles.", "Guide"))));
        Assert.Contains("1,000 is not in Guide", QuestRunBriefs.Problem(input, Brief(("The bounty is 1,000 roubles.", "Guide"), ("Check the crate.", "Guide"))));
        Assert.Contains(".33 is not in Guide", QuestRunBriefs.Problem(input, Brief(("Bring .33 rounds for the door.", "Guide"), ("Check the crate.", "Guide"))));
    }

    [Fact]
    public void Only_a_counted_answer_that_passes_becomes_a_brief_record_under_the_sites_licence()
    {
        var question = QuestRunBriefs.Question(Errand())!;
        var good = Brief(("Second floor of the Old Mill, behind the locked door.", "Guide"), ("Bring the Mill key and 2 grenades.", "Guide"));
        var record = Assert.Single(QuestRunBriefs.Records([Errand()], new JudgementBook([Answer(question, good)]), "Test licence"));
        Assert.Equal((Quest, "en", 501L, 601L, "Test licence"), (record["quest"]!.GetValue<string>(), record["lang"]!.GetValue<string>(),
            record["page"]!.GetValue<long>(), record["rev"]!.GetValue<long>(), record["licence"]!.GetValue<string>()));
        Assert.Equal("Guide", record["lines"]![0]!["anchor"]!.GetValue<string>());
        var bad = Brief(("Bring 9 grenades.", "Guide"), ("Check the crate.", "Guide"));
        var book = new JudgementBook([Answer(question, bad)]);
        Assert.Empty(QuestRunBriefs.Records([Errand()], book, "Test licence"));
        Assert.Empty(QuestRunBriefs.Records([Errand()], new JudgementBook([Answer(question, good)]), null));
        // Unanswered: pending for a model.
        var pending = new JudgementBook([]);
        QuestRunBriefs.Records([Errand()], pending, "Test licence");
        Assert.Equal(question.Key, Assert.Single(pending.Pending).Key);
    }

    [Fact]
    public void A_published_lines_maps_stay_while_its_words_do()
    {
        static JsonObject Record(params (string Text, string? Map)[] lines) => new()
        {
            ["quest"] = Quest, ["lang"] = "en",
            ["lines"] = new JsonArray([.. lines.Select(l =>
            {
                var line = new JsonObject { ["text"] = l.Text, ["section"] = "Guide", ["anchor"] = "Guide" };
                if (l.Map is not null)
                    line["maps"] = new JsonArray(l.Map);
                return (JsonNode)line;
            })]),
        };
        var published = new JsonObject { ["briefs"] = new JsonArray(Record(("The transit to Test Woods.", "harbour"), ("Any crate will do.", null), ("It lies there.", "harbour"))) }.ToJsonString();
        var run = Record(("The transit to Test Woods.", "woods"), ("Any crate will do.", "woods"), ("It lies there.", null), ("It lies there now.", "woods"));
        QuestRunBriefs.KeepMaps([run], published);
        Assert.Equal(["harbour", null, "harbour", "woods"], run["lines"]!.AsArray().Select(l => l!["maps"]?[0]?.GetValue<string>()));
        QuestRunBriefs.KeepMaps([run], null);
        Assert.Equal(4, run["lines"]!.AsArray().Count);
    }

    [Fact]
    public void The_import_takes_a_brief_that_passes_and_rejects_one_that_does_not()
    {
        var book = new JudgementBook([]);
        QuestRunBriefs.Records([Errand()], book, "Test licence");
        QuestRunJudge.Write(_root, book);
        var key = book.Pending[0].Key;
        string File(JsonObject answer)
        {
            var path = Path.Combine(_root, $"answers-{Guid.NewGuid():N}.jsonl");
            System.IO.File.WriteAllText(path, new JsonObject { ["key"] = key, ["answer"] = answer, ["why"] = "made-up reason" }.ToJsonString());
            return path;
        }
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, File(Brief(("Bring 9 grenades.", "Guide"), ("Check the crate.", "Guide"))), "test-model"));
        Assert.Equal(1, QuestRunJudge.Import(_root, File(Brief(("Behind the locked door of the Old Mill.", "Guide"), ("Bring the Mill key.", "Guide"))), "test-model"));
    }

    [Fact]
    public void Gallery_pictures_including_maps_are_questions_over_all_the_objectives()
    {
        Assert.Equal(["Mill outside.png", "Mill crate map.png", "Mill door.jpg"], QuestRunPictures.Gallery(Page).Select(g => g.Picture.File));
        var questions = QuestRunPictures.Questions(Errand());
        Assert.Equal([$"picture|{Quest}|File:Mill outside.png", $"picture|{Quest}|File:Mill crate map.png", $"picture|{Quest}|File:Mill door.jpg"], questions.Select(q => q.Question.Key));
        Assert.Equal([Obj, Other, "none", "unsure"], questions[0].Question.Allowed);
        Assert.Equal("The Old Mill from the road", questions[0].Caption);
        Assert.Null(questions[2].Caption);
        Assert.Equal("Guide", questions[0].Question.Input["section"]!.GetValue<string>());
        Assert.Empty(QuestRunPictures.Questions(Errand() with { Objectives = [] }));
    }

    [Fact]
    public void Trader_picture_candidates_include_mapless_objectives_and_their_matched_wiki_lines()
    {
        Directory.CreateDirectory(_root);
        var pagePath = Path.Combine(_root, "page.json");
        File.WriteAllText(pagePath, JsonSerializer.Serialize(new WikiPageSource("Test Errand", 501, 601, 0,
            DateTimeOffset.UnixEpoch, DateTimeOffset.UnixEpoch, Page)));
        var taskPath = Path.Combine(_root, "tasks.json");
        File.WriteAllText(taskPath, new JsonObject
        {
            ["data"] = new JsonObject { ["tasks"] = new JsonArray(new JsonObject
            {
                ["id"] = Quest, ["name"] = "Test Errand", ["wikiLink"] = "https://escapefromtarkov.fandom.com/wiki/Test_Errand",
                ["objectives"] = new JsonArray(new JsonObject
                {
                    ["id"] = Obj, ["type"] = "findItem", ["description"] = "Find the made up crates in the Old Mill on Test Harbour",
                    ["maps"] = new JsonArray(),
                }, new JsonObject { ["id"] = Other, ["type"] = "giveItem", ["description"] = "Hand over the crate" }),
            }) },
        }.ToJsonString());
        var manifest = new QuestRunManifest
        {
            WikiIndex = new WikiIndex([], [new WikiRevision("Test Errand", "Test Errand", 501, 601, 0, DateTimeOffset.UnixEpoch)]),
            Items = [new SourceItem("wiki", "page:501", "601", "hash", pagePath, DateTimeOffset.UnixEpoch, 1),
                new SourceItem("tarkov.dev", "pve/tasks", "test", "hash", taskPath, DateTimeOffset.UnixEpoch, 1)],
        };
        var quest = Assert.Single(QuestRunPictures.Quests(manifest));
        var question = QuestRunPictures.Questions(quest)[0].Question;
        Assert.Equal([Obj, Other, "none", "unsure"], question.Allowed);
        var candidates = question.Input["candidates"]!.AsArray();
        Assert.Equal("Find the made-up crate in the Old Mill on Test Harbour", candidates[0]!["text"]!.GetValue<string>());
        Assert.Equal("findItem", candidates[0]!["type"]!.GetValue<string>());
        Assert.Empty(candidates[0]!["maps"]!.AsArray());
        Assert.Equal("giveItem", candidates[1]!["type"]!.GetValue<string>());
        Assert.Empty(candidates[1]!["maps"]!.AsArray());
        Assert.Contains("File:Mill crate map.png", QuestRunPictures.Questions(quest).Select(q => q.File));
    }

    [Fact]
    public void Only_picture_questions_use_the_new_prompt_version()
    {
        var input = new JsonObject { ["quest"] = "Test Errand" };
        var allowed = new JsonArray(Obj, "none", "unsure");
        string Hash(int version) => QuestRunReader.Hash(new JsonObject
        {
            ["input"] = input.DeepClone(), ["allowed"] = allowed.DeepClone(), ["promptVersion"] = version,
        }.ToJsonString());
        Assert.Equal(Hash(2), QuestRunJudge.Make("match", Quest, Obj, input, [Obj]).InputHash);
        Assert.Equal(Hash(4), QuestRunJudge.Make("picture", Quest, Obj, input, [Obj]).InputHash);
        Assert.Contains("section heading or caption", QuestRunJudge.Instruction("picture"), StringComparison.Ordinal);
        Assert.Contains("map picture", QuestRunJudge.Instruction("picture"), StringComparison.Ordinal);
    }

    [Fact]
    public void A_page_with_only_its_objectives_words_is_a_known_brief_question_whose_answer_is_none()
    {
        var known = Assert.Single(QuestRunBriefs.Known([Errand("== Objectives ==\n* Find the crate\n* (Optional) Visit the sheds\n")]));
        Assert.Equal(($"brief|{Quest}|501", "none"), (known.Question.Key, known.Answer));
        Assert.Equal(["Objectives"], known.Question.Input["sections"]!.AsArray().Select(x => x!["section"]!.GetValue<string>()));
        Assert.Equal(["none", "unsure"], known.Question.Allowed);
        // A line beyond the objectives' words, or a guide (then the page is asked), makes no known question.
        Assert.Empty(QuestRunBriefs.Known([Errand("== Objectives ==\n* Find the crate\n* The crate is behind the made-up door\n")]));
        Assert.Empty(QuestRunBriefs.Known([Errand()]));
    }

    [Fact]
    public void A_gallery_map_whose_marks_the_game_files_settle_to_one_objective_is_a_known_picture_question()
    {
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)
        {
            ["zone-crate"] = [new GameZone("map-test", 10, 0, 10) { Footprint = [(8, 8), (12, 8), (12, 12), (8, 12)], Bottom = -5, Top = 5 }],
            ["zone-shed"] = [new GameZone("map-test", 50, 0, 50) { Footprint = [(48, 48), (52, 48), (52, 52), (48, 52)], Bottom = -5, Top = 5 }],
        };
        MapMark Mark(double at, string zone, string objective) => new(501, "Test Errand", 601, false, Quest, "Test Errand", "Mill_crate_map.png",
            "0123456789abcdef", "map-test", "Test Harbour", ["map-test"], 1, 2, at, at, "wiki-maps/crops/c.png", zone, 0.5, null, zone,
            [new MarkCandidate(zone, "zone", objective, "findQuestItem", 0.5)]);
        var known = Assert.Single(QuestRunPictures.Known([Errand()], [Mark(10, "zone-crate", Obj)], zones));
        Assert.Equal(($"picture|{Quest}|File:Mill crate map.png", Obj), (known.Question.Key, known.Answer));
        Assert.Equal("Map of the crate", known.Question.Input["caption"]!.GetValue<string>());
        Assert.Equal(known.Question.InputHash, Assert.Single(QuestRunPictures.Questions(Errand()), q => q.File == "File:Mill crate map.png").Question.InputHash);
        Assert.Equal([Obj, Other, "none", "unsure"], known.Question.Allowed);
        // Marks at two objectives' zones, or a mark no game box holds, settle nothing.
        Assert.Empty(QuestRunPictures.Known([Errand()], [Mark(10, "zone-crate", Obj), Mark(50, "zone-shed", Other)], zones));
        Assert.Empty(QuestRunPictures.Known([Errand()], [Mark(30, "zone-crate", Obj)], zones));
    }

    [Theory]
    [InlineData("== Licensing ==\n{{Copyright fairuse}}", null, null)]
    [InlineData("File uploaded with MsUpload\n[[Category:Location images]]", null, "site")]
    [InlineData("{{Copyright CC-BY-NC-SA 4.0}}", null, "CC BY-NC-SA 4.0")]
    [InlineData("{{Information|description=x|author=[[User:Made Up|Made Up]]}}\n{{CC-BY-SA-3.0}}", "Made Up", "CC BY-SA 3.0")]
    [InlineData("{{Information|author=Made Up}}\n{{PD}}", "Made Up", "Public domain")]
    public void A_file_pages_credit_comes_only_from_what_it_says(string content, string? author, string? licence)
    {
        var credit = QuestRunPictures.Credit("File:Made up.png", content, "Uploader Made Up", "https://escapefromtarkov.fandom.com/wiki/File:Made_up.png");
        Assert.Equal((author, licence), (credit.Author, credit.Licence));
        Assert.Equal("Uploader Made Up", credit.Uploader);
    }

    [Fact]
    public void A_placed_picture_is_drafted_only_with_its_file_page_uploader_and_a_licence_that_is_not_fair_use()
    {
        var questions = QuestRunPictures.Questions(Errand());
        var book = new JudgementBook([Answer(questions[0].Question, JsonValue.Create(Obj)!), Answer(questions[1].Question, JsonValue.Create("none")!)]);
        var placed = Assert.Single(QuestRunPictures.Place([Errand()], book));
        Assert.Equal((Obj, "File:Mill outside.png"), (placed.Objective, placed.File));
        var page = "https://escapefromtarkov.fandom.com/wiki/File:Mill_outside.png";
        var record = Assert.Single(QuestRunPictures.Records([placed], "Test licence",
            new Dictionary<string, PictureCredit> { ["File:Mill outside.png"] = new("File:Mill outside.png", page, "Uploader Made Up", null, "site", []) }));
        Assert.Equal(("Uploader Made Up", "Test licence", "The Old Mill from the road"), (record["uploader"]!.GetValue<string>(), record["licence"]!.GetValue<string>(),
            record["caption"]!.GetValue<string>()));
        Assert.Null(record["author"]);
        Assert.Empty(QuestRunPictures.Records([placed], "Test licence",
            new Dictionary<string, PictureCredit> { ["File:Mill outside.png"] = new("File:Mill outside.png", page, null, "Made Up", "site", []) }));
        // Fair use: the file page's licence comes to none, and the picture is left out.
        var fairUse = QuestRunPictures.Credit("File:Mill outside.png", "{{Fairuse}}", "Uploader Made Up", page);
        Assert.Empty(QuestRunPictures.Records([placed], "Test licence", new Dictionary<string, PictureCredit> { ["File:Mill outside.png"] = fairUse }));
        Assert.Empty(QuestRunPictures.Records([placed], "Test licence",
            new Dictionary<string, PictureCredit> { ["File:Mill outside.png"] = new("File:Mill outside.png", page, "u", "Made Up", null, []) }));
    }

    [Fact]
    public void The_draft_carries_briefs_and_pictures_the_app_reads()
    {
        var brief = new JsonObject
        {
            ["quest"] = Quest, ["lang"] = "en", ["page"] = 501, ["rev"] = 601, ["title"] = "Test Errand", ["licence"] = "Test licence",
            ["lines"] = new JsonArray(new JsonObject { ["text"] = "Behind the locked door.", ["section"] = "Guide", ["anchor"] = "Guide" }),
        };
        var picture = new JsonObject
        {
            ["quest"] = Quest, ["objective"] = Obj, ["page"] = "Test Errand", ["file"] = "File:Mill outside.png",
            ["filePage"] = "https://escapefromtarkov.fandom.com/wiki/File:Mill_outside.png", ["uploader"] = "Made Up", ["licence"] = "Test licence", ["caption"] = null,
        };
        var draft = QuestRunCorrections.Build(3, [], new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), briefs: [brief], pictures: [picture]);
        var file = QuestCorrections.Parse(draft.Json);
        Assert.Equal(Quest, Assert.Single(file.Briefs).Quest);
        Assert.Equal("Mill outside", Assert.Single(file.Pictures).Shown);
        Assert.Contains("raid briefs: 1; wiki pictures: 1", draft.Diff, StringComparison.Ordinal);
    }

    private sealed class FakeFilePages : HttpMessageHandler
    {
        public List<(HttpMethod Method, Uri Uri, string Body)> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add((request.Method, request.RequestUri!, await request.Content!.ReadAsStringAsync(ct)));
            var body = new JsonObject
            {
                ["query"] = new JsonObject
                {
                    ["normalized"] = new JsonArray(new JsonObject { ["from"] = "File:made up.png", ["to"] = "File:Made up.png" }),
                    ["pages"] = new JsonArray(
                        new JsonObject
                        {
                            ["title"] = "File:Made up.png",
                            ["revisions"] = new JsonArray(new JsonObject { ["slots"] = new JsonObject { ["main"] = new JsonObject { ["content"] = "{{PD}}" } } }),
                            ["imageinfo"] = new JsonArray(new JsonObject { ["user"] = "Uploader Made Up", ["sha1"] = "abc", ["descriptionurl"] = "https://escapefromtarkov.fandom.com/wiki/File:Made_up.png" }),
                        },
                        new JsonObject { ["title"] = "File:Gone.png", ["missing"] = true }),
                },
            };
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body.ToJsonString()) };
        }
    }

    [Fact]
    public async Task File_pages_come_from_the_wikis_api_in_one_request()
    {
        var transport = new FakeFilePages();
        using var client = WikiApi.CreateClient("Shturmap-test", transport);
        var api = new WikiApi(client, _root);
        var pages = await api.FilePagesAsync(["File:made up.png", "File:Gone.png"], TestContext.Current.CancellationToken);
        var page = Assert.Single(pages);
        Assert.Equal(("File:made up.png", "File:Made up.png", "{{PD}}", "Uploader Made Up"), (page.Asked, page.Title, page.Content, page.Uploader));
        var (method, uri, form) = Assert.Single(transport.Requests);
        Assert.Equal((HttpMethod.Post, "/api.php"), (method, uri.AbsolutePath));
        Assert.Contains("prop=revisions%7Cimageinfo", form, StringComparison.Ordinal);
    }
}
