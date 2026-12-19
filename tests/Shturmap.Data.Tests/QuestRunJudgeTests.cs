using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;
using static Shturmap.Data.Tests.QuestRunStoryTests;

namespace Shturmap.Data.Tests;

// The judgement queue on the made-up story of QuestRunStoryTests: every id, line, zone and answer is invented.
public sealed class QuestRunJudgeTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), $"judge-{Guid.NewGuid():N}");
    private static readonly SourceItem Spt = new("spt", QuestRunSpt.Key, "f00d", "beef", "unused", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), 1);
    private const string At = "2026-01-01T00:00:00.0000000+00:00";

    private static string C(int n) => $"cccccccccccccccccccc{n:0000}";

    public void Dispose()
    {
        if (Directory.Exists(_root))
            Directory.Delete(_root, true);
    }

    private static (List<QuestFact> Facts, JudgementBook Book, QuestRunManifest Manifest) Run(IEnumerable<JudgementAnswer>? answers = null,
        string page = "", Dictionary<string, List<GameZone>>? zones = null, JudgementBook? from = null)
    {
        var book = from ?? new JudgementBook(answers ?? []);
        var manifest = new QuestRunManifest { Run = 1 };
        var facts = QuestRunStory.Facts(QuestRunSpt.Parse(Templates(), MapIds), Spt,
            [new StoryPage(7001, 7101, "Test Chapter (story chapter)", page.Length > 0 ? page : Page("\n"))], Cat(), zones ?? Zones(), manifest, book)
            .Select(QuestRunRules.Decide).ToList();
        return (facts, book, manifest);
    }

    private static JudgementAnswer Answer(Judgement j, string answer, string model = "test-model") => new(j.Key, j.InputHash, answer, "made-up reason", model, 1, At);

    private static Judgement Line(JudgementBook book, string start) =>
        Assert.Single(book.Pending, j => j.Type == "match" && j.Input["line"]!.GetValue<string>().StartsWith(start, StringComparison.Ordinal));

    private static QuestFact Fact(List<QuestFact> facts, string quest, string kind, string? target) =>
        Assert.Single(facts, f => f.Fact == $"{quest}|{kind}|{target}|story");

    [Fact]
    public void Lines_code_leaves_unmatched_and_places_without_a_zone_are_self_contained_questions()
    {
        var (facts, book, manifest) = Run();
        // The visit line on the wrong map and the verbless line; the plant whose zone is on two other maps.
        Assert.Equal(["match", "match", "zone"], book.Pending.Select(j => j.Type).Order());
        var visit = Line(book, "Locate the radio tower");
        Assert.StartsWith("match|7001|", visit.Key, StringComparison.Ordinal);
        // The candidates are the objectives code left unmatched, with names for their ids.
        Assert.Equal([C(2), C(4), C(7), C(8), C(14), C(15), C(40), "none", "unsure"], visit.Allowed);
        var widget = visit.Input["candidates"]!.AsArray().Single(c => c!["id"]!.GetValue<string>() == C(2))!;
        Assert.Equal("Test Widget", widget["items"]![0]!["name"]!.GetValue<string>());
        Assert.Equal(Step1, widget["step"]!.GetValue<string>());
        Assert.Equal(Chapter, visit.Input["chapter"]!.GetValue<string>());
        // The hash covers the input, its candidates and the prompt version.
        Assert.Equal(visit.InputHash, QuestRunJudge.Make("match", "7001", visit.Key.Split('|')[2], visit.Input, visit.Allowed.SkipLast(2)).InputHash);
        Assert.NotEqual(visit.InputHash, QuestRunJudge.Make("match", "7001", visit.Key.Split('|')[2], visit.Input, visit.Allowed.Take(3)).InputHash);
        Line(book, "Talk to");
        var zone = Assert.Single(book.Pending, j => j.Type == "zone");
        Assert.Equal($"zone|7001|{C(6)}", zone.Key);
        // On the step's map, of the place family a plant needs: zone_one is a visit zone.
        Assert.Equal(["zone_four", "none", "unsure"], zone.Allowed);
        Assert.Equal(C(6), zone.Input["objective"]!["id"]!.GetValue<string>());
        // It names its quest (the chapter) and the step's trader, as a known zone question names its quest.
        Assert.Equal(("Test Chapter", Trader), (zone.Input["quest"]!.GetValue<string>(), zone.Input["trader"]!.GetValue<string>()));
        Assert.StartsWith("Stash the Test Gadget", zone.Input["line"]!.GetValue<string>(), StringComparison.Ordinal);
        Assert.Equal("[3,2,4]", zone.Input["candidates"]![0]!["size"]!.ToJsonString());
        Assert.Equal("[\"place\"]", zone.Input["candidates"]![0]!["family"]!.ToJsonString());
        Assert.Equal("judgement pending", Fact(facts, Step1, QuestRunStory.Place, C(6)).Relation);
        Assert.Equal((2, 1), (manifest.Counts["judgements pending match"], manifest.Counts["judgements pending zone"]));
        // Lines code matched by their items or maps are the known questions.
        Assert.NotEmpty(book.Known);
        Assert.All(book.Known, k => Assert.Equal("match", k.Question.Type));
        Assert.All(book.Known, k => Assert.Contains(k.Answer, k.Question.Allowed));
    }

    [Fact]
    public void An_answer_whose_key_and_input_still_match_is_replayed_and_a_changed_input_asks_again()
    {
        var (_, first, _) = Run();
        var answers = first.Pending.Select(j => Answer(j, "none")).ToList();
        var (_, second, _) = Run(answers);
        Assert.Empty(second.Pending);
        Assert.Equal(3, second.Replayed);
        // A new zone on the step's map changes the zone question's candidates: same key, new input, asked again.
        var zones = Zones();
        zones["zone_five"] = [new GameZone(MapB, 9, 0, 9, [4563])];
        var (_, third, _) = Run(answers, zones: zones);
        var again = Assert.Single(third.Pending);
        Assert.Equal($"zone|7001|{C(6)}", again.Key);
        Assert.NotEqual(answers.Single(a => a.Key == again.Key).InputHash, again.InputHash);
        // An edited line is another question; the line above it moving does not change the key of the next.
        var page = Page("\n").Replace("Talk to", "Speak with", StringComparison.Ordinal);
        var (_, fourth, _) = Run(answers, page);
        Assert.StartsWith("Speak with", Assert.Single(fourth.Pending).Input["line"]!.GetValue<string>(), StringComparison.Ordinal);
    }

    [Fact]
    public void A_matched_line_is_compared_and_a_zone_answer_sets_an_inferred_place_in_the_facts_and_the_draft()
    {
        var (_, first, _) = Run();
        var answers = new List<JudgementAnswer> { Answer(Line(first, "Locate the radio tower"), C(7)) };
        var (facts, book, manifest) = Run(answers);
        // The line now describes C(7): one more agreeing objective, no wiki-only line left.
        Assert.Equal("agree", Fact(facts, Step1, QuestRunStory.Objective, C(7)).Relation);
        Assert.DoesNotContain(facts, f => f.Kind == QuestRunStory.Objective && f.Relation == "only the wiki");
        Assert.Equal(1, manifest.Counts["story lines matched by a model"]);
        // C(7) is a visit at a place no zone settles, and now with a line: a zone question of its own.
        var visitZone = Assert.Single(book.Pending, j => j.Key == $"zone|7001|{C(7)}");
        Assert.Equal(["zone_one", "none", "unsure"], visitZone.Allowed);

        answers.Add(Answer(Assert.Single(book.Pending, j => j.Key == $"zone|7001|{C(6)}"), "zone_four"));
        var story = QuestRunSpt.Parse(Templates(), MapIds);
        (facts, _, _) = Run(answers);
        var place = Fact(facts, Step1, QuestRunStory.Place, C(6));
        Assert.Equal(("R3 wiki", "model", "set"), (place.Rule, place.Result.By, place.Correction));
        Assert.Equal($"{{\"map\":\"{MapB}\",\"zone\":\"zone_four\",\"center\":[7,1,7]}}", place.Result.Value!.ToJsonString());
        Assert.Equal(("answered", "test-model"), (place.Values.Judgement!["state"]!.GetValue<string>(), place.Values.Judgement["model"]!.GetValue<string>()));
        var entries = QuestRunStory.Entries(story, facts, Zones(), new HashSet<string>());
        var objective = entries.Single(e => e["id"]!.GetValue<string>() == Step1)["objectives"]!.AsArray().Single(o => o!["id"]!.GetValue<string>() == C(6))!;
        Assert.Equal($"{{\"map\":\"{MapB}\",\"zone\":\"zone_four\",\"center\":[7,1,7],\"by\":\"model\"}}", objective["place"]!.ToJsonString());
        // The file still loads: the place becomes the objective's zone.
        var file = QuestRunCorrections.Build(1, facts, new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>(), quests: entries).Json;
        var loaded = QuestCorrections.Apply(QuestCorrectionsTests.Tasks(), file, Shturmap.Core.Logs.GameMode.Pve);
        Assert.Null(loaded.Problem);
        Assert.Equal("zone_four", Assert.Single(loaded.Tasks[Step1].Objectives![5].Zones!).Id);
    }

    [Fact]
    public void Unsure_and_none_reach_the_owners_open_items()
    {
        var (_, first, _) = Run();
        var answers = new List<JudgementAnswer>
        {
            Answer(Line(first, "Talk to"), "unsure"), Answer(Line(first, "Locate the radio tower"), "none"),
            Answer(Assert.Single(first.Pending, j => j.Type == "zone"), "none"),
        };
        var (facts, _, _) = Run(answers);
        var unsure = Assert.Single(facts, f => f.Values.Judgement?["type"]?.GetValue<string>() == "match");
        Assert.Equal(("R5 open", "judgement unsure"), (unsure.Rule, unsure.Relation));
        Assert.True(QuestRunReport.Open(unsure));
        Assert.Equal("A model was unsure", QuestRunReport.Reason(unsure));
        // A line no objective fits stays the wiki's alone, a mark.
        Assert.Equal(("only the wiki", "mark only"), (Fact(facts, Chapter, QuestRunStory.Objective, "wiki:7001:4").Relation,
            Fact(facts, Chapter, QuestRunStory.Objective, "wiki:7001:4").Correction));
        var place = Fact(facts, Step1, QuestRunStory.Place, C(6));
        Assert.Equal(("R5 open", "No game zone fits the place"), (place.Rule, QuestRunReport.Reason(place)));
        // No candidate at all: no question, and the owner places it.
        var (noZones, book, _) = Run(zones: new Dictionary<string, List<GameZone>>(StringComparer.Ordinal));
        Assert.DoesNotContain(book.Pending, j => j.Type == "zone");
        Assert.Equal("R5 open", Fact(noZones, Step1, QuestRunStory.Place, C(6)).Rule);
    }

    [Fact]
    public void A_zone_id_on_several_maps_is_placed_on_its_steps_map()
    {
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)
        {
            ["zone_two"] = [new GameZone(MapA, 0, 0, 0, [4563]), new GameZone(MapB, 5, 0, 5, [4563])],
        };
        var o = new SptObjective(C(6), "LeaveItemAtLocation", "plantItem", 1, [Gadget], false, [], ["zone_two"], null, MapB);
        Assert.Equal($"{{\"map\":\"{MapB}\",\"zone\":\"zone_two\",\"center\":[5,0,5]}}", QuestRunStory.PlaceOf(o, zones)!.ToJsonString());
        Assert.Null(QuestRunStory.PlaceOf(o with { Location = null }, zones));
        // As a candidate, such an id names its map.
        Assert.Equal(["zone_two@" + MapA, "zone_two@" + MapB],
            QuestRunJudge.ZoneCandidates("plantItem", [MapA, MapB], zones, new HashSet<string>()).Select(c => c["id"]!.GetValue<string>()));
        Assert.Equal(MapA, QuestRunJudge.PlaceOf("zone_two@" + MapA, [MapA, MapB], zones)!["map"]!.GetValue<string>());
    }

    [Fact]
    public void The_queue_and_the_known_questions_are_written_and_exported_in_batches()
    {
        var (_, book, _) = Run();
        QuestRunJudge.Write(_root, book);
        var pending = QuestRunJudge.ReadPending(QuestRunJudge.PendingPath(_root));
        Assert.Equal(book.Pending.Select(j => j.Key).Order(StringComparer.Ordinal), pending.Select(j => j.Key));
        Assert.Equal(book.Pending.Select(j => j.InputHash).Order(StringComparer.Ordinal), pending.Select(j => j.InputHash).Order(StringComparer.Ordinal));
        var known = QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root));
        Assert.Equal(QuestRunJudge.ChooseKnown(book.Known).Select(k => k.Question.Key), known.Select(k => k.Question.Key));

        var (files, bytes) = QuestRunJudge.Export(_root, 1, null);
        // One question a file, and known.txt.
        Assert.Equal(["batch-001.txt", "batch-002.txt", "batch-003.txt", "known.txt"], files.Select(Path.GetFileName));
        Assert.Equal(files.Sum(f => new FileInfo(f).Length), bytes);
        var first = File.ReadAllText(files[0]);
        Assert.Contains("{\"key\":\"<the question's key>\",\"answer\":", first, StringComparison.Ordinal);
        Assert.Contains(pending[0].Key, first, StringComparison.Ordinal);
        Assert.DoesNotContain(pending[1].Key, first, StringComparison.Ordinal);
        // The known questions carry no answer.
        Assert.DoesNotContain("\"answer\":\"" + known[0].Answer, File.ReadAllText(files[^1]), StringComparison.Ordinal);
        var exported = JsonNode.Parse(File.ReadAllText(Path.Combine(QuestRunJudge.PromptsFolder(_root), "export.json")))!["keys"]!.AsObject();
        Assert.Equal(pending.Count, exported.Count);
        // Two match questions share their candidates: shown once, above them.
        var (shared, _) = QuestRunJudge.Export(_root, 20, "match");
        var text = File.ReadAllText(shared[0]);
        Assert.Contains("## Candidates (for every question below)", text, StringComparison.Ordinal);
        Assert.Single(text.Split('\n'), l => l.StartsWith($"{{\"id\":\"{C(2)}\"", StringComparison.Ordinal));
    }

    private string Lines(params JsonObject[] lines)
    {
        var path = Path.Combine(_root, $"answers-{Guid.NewGuid():N}.jsonl");
        File.WriteAllLines(path, lines.Select(l => l.ToJsonString()));
        return path;
    }

    private static JsonObject Said(string key, string answer, string why = "made-up reason") => new() { ["key"] = key, ["answer"] = answer, ["why"] = why };

    [Fact]
    public void Import_appends_valid_answers_with_model_run_and_time_and_rejects_a_file_with_any_invalid_line()
    {
        var (_, book, _) = Run();
        QuestRunJudge.Write(_root, book);
        Directory.CreateDirectory(Path.Combine(_root, "runs", "4"));
        var visit = Line(book, "Locate the radio tower");
        var zone = Assert.Single(book.Pending, j => j.Type == "zone");
        var at = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);

        foreach (var (file, reason) in new[]
        {
            (Lines(Said(visit.Key, C(7)), Said("match|7001|unknown", "none")), "is no pending question"),
            (Lines(Said(visit.Key, C(1))), "is not allowed"),
            (Lines(Said(visit.Key, C(7)), Said(visit.Key, "none")), "answered twice"),
            (Lines(Said(zone.Key, "zone_four", "first\nsecond")), "one line"),
            (Lines(new JsonObject { ["key"] = visit.Key, ["answer"] = C(7) }), "key, answer and why"),
        })
        {
            var e = Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, file, "test-model", at));
            Assert.Contains(reason, e.Message, StringComparison.Ordinal);
            Assert.False(File.Exists(QuestRunJudge.AnswersPath(_root)));
        }
        var broken = Path.Combine(_root, "broken.jsonl");
        File.WriteAllText(broken, "{not json\n");
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, broken, "test-model", at));

        Assert.Equal(2, QuestRunJudge.Import(_root, Lines(Said(visit.Key, C(7)), Said(zone.Key, "zone_four")), "test-model", at));
        var saved = QuestRunJudge.ReadAnswers(QuestRunJudge.AnswersPath(_root));
        Assert.Equal(new[] { (visit.Key, visit.InputHash, C(7), "test-model", 4, At), (zone.Key, zone.InputHash, "zone_four", "test-model", 4, At) },
            saved.Select(a => (a.Key, a.InputHash, a.Word!, a.Model, a.Run, a.At)));
        Assert.Equal("made-up reason", saved[0].Why);

        // A question that changed after the export is refused until it is exported again.
        QuestRunJudge.Export(_root, 20, null);
        var zones = Zones();
        zones["zone_five"] = [new GameZone(MapB, 9, 0, 9, [4563])];
        QuestRunJudge.Write(_root, Run(zones: zones).Book);
        var stale = Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, Lines(Said(zone.Key, "zone_four")), "test-model", at));
        Assert.Contains("changed since the export", stale.Message, StringComparison.Ordinal);
        Assert.Equal(2, QuestRunJudge.ReadAnswers(QuestRunJudge.AnswersPath(_root)).Count);
    }

    [Fact]
    public void Check_scores_a_model_on_each_types_known_answers_and_records_each_score()
    {
        var (_, book, _) = Run();
        var cat = Cat();
        // Known zones: a tarkov.dev objective naming one zone the game's files hold, among enough others on its map.
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)
        {
            ["td_zone"] = [new GameZone(MapA, 1, 0, 1, [530])], ["other_1"] = [new GameZone(MapA, 2, 0, 2, [530])],
            ["other_2"] = [new GameZone(MapA, 3, 0, 3, [530])], ["other_3"] = [new GameZone(MapA, 5, 0, 5, [530])],
            ["plant_only"] = [new GameZone(MapA, 4, 0, 4, [4563])],
        };
        var tasks = JsonNode.Parse("""
            {"data":{"tasks":{"dddddddddddddddddddd0001":{"id":"dddddddddddddddddddd0001","name":"dddddddddddddddddddd0001 name","trader":"TRADER","objectives":[
              {"id":"dddddddddddddddddddd0101","type":"visit","description":"dddddddddddddddddddd0101 description","zones":[{"id":"td_zone","map":"MAP-A"}]},
              {"id":"dddddddddddddddddddd0103","type":"visit","optional":true,"description":"Do it quickly","zones":[{"id":"td_zone","map":"MAP-A"}]},
              {"id":"dddddddddddddddddddd0104","type":"visit","optional":true,"description":"Quickly find the made-up shed on Test Map A","zones":[{"id":"td_zone","map":"MAP-A"}]},
              {"id":"dddddddddddddddddddd0102","type":"visit","description":"Two zones","zones":[{"id":"td_zone","map":"MAP-A"},{"id":"other_1","map":"MAP-A"}]}]}}}}
            """.Replace("MAP-A", MapA, StringComparison.Ordinal).Replace("TRADER", Trader, StringComparison.Ordinal));
        var named = new HashSet<string> { MapA + "|td_zone", MapA + "|other_1" };
        // An optional objective whose text names no place is left out; one that names its map stays.
        var knownZones = QuestRunJudge.KnownZones(tasks, new Dictionary<string, string>
        {
            ["dddddddddddddddddddd0101 description"] = "Find the made-up hut", ["dddddddddddddddddddd0001 name"] = "Made-up Quest",
        }, cat, zones, named).ToList();
        Assert.Equal(["dddddddddddddddddddd0101", "dddddddddddddddddddd0104"], knownZones.Select(k => k.Question.Input["objective"]!["id"]!.GetValue<string>()));
        var knownZone = knownZones[0];
        Assert.Equal(("td_zone", "Find the made-up hut"), (knownZone.Answer, knownZone.Question.Input["line"]!.GetValue<string>()));
        Assert.Equal(("Made-up Quest", Trader), (knownZone.Question.Input["quest"]!.GetValue<string>(), knownZone.Question.Input["trader"]!.GetValue<string>()));
        // The tarkov.dev zone itself is offered; another zone it names, and the plant zone, are not.
        Assert.Equal(["other_2", "other_3", "td_zone", "none", "unsure"], knownZone.Question.Allowed);
        book.Known.Add(knownZone);

        QuestRunJudge.Write(_root, book);
        var known = QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root));
        Assert.Contains(known, k => k.Question.Type == "zone");
        // One match answer wrong: the match check scores it, the zone check does not see it.
        var first = known.First(k => k.Question.Type == "match");
        var answers = known.Select(k => Said(k.Question.Key, k == first ? "unsure" : k.Answer)).ToArray();
        var scores = QuestRunJudge.Check(_root, Lines(answers), "test-model", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal(["match", "zone"], scores.Select(c => c.Type));
        var (matches, zonesKnown) = (known.Count(k => k.Question.Type == "match"), known.Count(k => k.Question.Type == "zone"));
        Assert.Equal((matches - 1, matches), (scores[0].Right, scores[0].Total));
        Assert.StartsWith(first.Question.Key + ": unsure, right ", Assert.Single(scores[0].Wrong), StringComparison.Ordinal);
        Assert.Equal((zonesKnown, zonesKnown), (scores[1].Right, scores[1].Total));
        var records = File.ReadAllLines(Path.Combine(QuestRunJudge.Folder(_root), "checks.jsonl")).Select(l => JsonNode.Parse(l)!).ToList();
        Assert.Equal([("match", matches - 1), ("zone", zonesKnown)], records.Select(r => (r["type"]!.GetValue<string>(), r["right"]!.GetValue<int>())));
        Assert.All(records, r => Assert.Equal("test-model", r["model"]!.GetValue<string>()));
    }

    [Fact]
    public void A_check_scores_only_the_types_its_file_answers_and_a_file_answering_no_known_question_is_rejected()
    {
        var (_, book, _) = Run();
        book.Known.Add(new KnownJudgement(QuestRunJudge.Make(QuestRunJudge.ZoneJudgement, "7001", "made-up", new JsonObject { ["line"] = "Find the hut" },
            ["zone_one"]), "zone_one"));
        QuestRunJudge.Write(_root, book);
        var known = QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root));
        var zone = Assert.Single(known, k => k.Question.Type == "zone");
        Assert.Contains(known, k => k.Question.Type == "match");
        var scores = QuestRunJudge.Check(_root, Lines(Said(zone.Question.Key, "zone_one")), "test-model", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal([("zone", 1, 1)], scores.Select(c => (c.Type, c.Right, c.Total)));
        Assert.Equal(["zone"], File.ReadAllLines(QuestRunJudge.ChecksPath(_root)).Select(l => JsonNode.Parse(l)!["type"]!.GetValue<string>()));
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Check(_root, Lines(Said("match|7001|unknown", "none")), "test-model"));
        Assert.Single(File.ReadAllLines(QuestRunJudge.ChecksPath(_root)));
    }

    [Fact]
    public void A_doubted_sure_answer_is_asked_again_and_the_next_sure_answer_stands()
    {
        Directory.CreateDirectory(QuestRunJudge.Folder(_root));
        var (_, first, _) = Run();
        var visit = Line(first, "Locate the radio tower");
        var answers = QuestRunJudge.AnswersPath(_root);
        File.WriteAllLines(answers, [JsonSerializer.Serialize(Answer(visit, C(7), "strong-model"), QuestRunReader.Json)]);
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Reask(_root, ["match|7001|unknown"]));
        Assert.Equal(1, QuestRunJudge.Reask(_root, [visit.Key], "the line is the next part's", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        var doubt = QuestRunJudge.ReadAnswers(answers)[^1];
        // Its own source, not a person's answer: no person answered the question.
        Assert.Equal((QuestRunJudge.ReaskSource, "unsure", visit.InputHash), (doubt.Model, doubt.Word, doubt.InputHash));
        var doubted = Run(from: new JudgementBook(QuestRunJudge.ReadAnswers(answers))).Book;
        Assert.Equal([visit.Key], doubted.Unsure.Select(j => j.Key));
        Assert.Equal("unsure", doubted.Ask(visit)!.Word);
        // It counts without a check, as a person's answer does.
        var checks = Path.Combine(_root, "checks.jsonl");
        File.WriteAllLines(checks, [new JsonObject { ["model"] = "strong-model", ["type"] = QuestRunJudge.TypeOf(visit.Key), ["passed"] = true }.ToJsonString()]);
        var manifest = new QuestRunManifest { Run = 2 };
        manifest.Items.Add(new SourceItem("judgements", "answers", "h", "h", answers, DateTimeOffset.MinValue, 2));
        manifest.Items.Add(new SourceItem("judgements", "checks", "c", "c", checks, DateTimeOffset.MinValue, 2));
        Assert.Equal([visit.Key], Run(from: QuestRunJudge.Read(manifest)).Book.Unsure.Select(j => j.Key));
        // A later sure answer stands, the doubted one does not come back.
        var settled = Run(from: new JudgementBook([.. QuestRunJudge.ReadAnswers(answers), Answer(visit, C(8), "stronger-model")])).Book;
        Assert.Empty(settled.Unsure);
        Assert.Equal(C(8), settled.Ask(visit)!.Word);
    }

    [Fact]
    public void A_superseded_model_s_answers_of_that_type_no_longer_count()
    {
        Directory.CreateDirectory(_root);
        var (_, first, _) = Run();
        var (visit, zone) = (Line(first, "Locate the radio tower"), Assert.Single(first.Pending, j => j.Type == "zone"));
        var kept = Path.Combine(_root, "kept.jsonl");
        File.WriteAllLines(kept, new[] { Answer(visit, C(7), "test-model"), Answer(zone, "zone_four", "test-model") }
            .Select(a => JsonSerializer.Serialize(a, QuestRunReader.Json)));
        var checks = QuestRunJudge.ChecksPath(_root);
        Directory.CreateDirectory(QuestRunJudge.Folder(_root));
        File.WriteAllLines(checks, new[] { "match", "zone" }.Select(t => new JsonObject { ["model"] = "test-model", ["type"] = t, ["passed"] = true }.ToJsonString()));
        QuestRunJudge.Supersede(_root, "test-model", "match", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        var manifest = new QuestRunManifest { Run = 2 };
        manifest.Items.Add(new SourceItem("judgements", "answers", "h", "h", kept, DateTimeOffset.MinValue, 2));
        manifest.Items.Add(new SourceItem("judgements", "checks", "c", "c", checks, DateTimeOffset.MinValue, 2));
        var book = QuestRunJudge.Read(manifest);
        Assert.Null(book.Ask(visit));
        Assert.Equal("zone_four", book.Ask(zone)!.Word);
        Assert.Throws<ArgumentException>(() => QuestRunJudge.Supersede(_root, "test-model", "made-up", null));
    }

    [Fact]
    public void The_known_set_takes_lines_none_lines_and_zones_in_a_fixed_share_and_order()
    {
        static KnownJudgement K(string type, string target, string answer) =>
            new(QuestRunJudge.Make(type, "1", target, new JsonObject(), [answer]), answer);
        var pool = Enumerable.Range(0, 8).Select(i => K("match", "l" + i, "dddddddddddddddddddd0001"))
            .Concat(Enumerable.Range(0, 5).Select(i => K("match", "n" + i, "none")))
            .Concat(Enumerable.Range(0, 6).Select(i => K("zone", "z" + i, "zone"))).ToList();
        var chosen = QuestRunJudge.ChooseKnown(pool);
        Assert.Equal(QuestRunJudge.KnownCount, chosen.Count);
        Assert.Equal((4, 2, 4), (chosen.Count(k => k.Question.Type == "match" && k.Answer != "none"), chosen.Count(k => k.Answer == "none"),
            chosen.Count(k => k.Question.Type == "zone")));
        Assert.Equal(chosen.Select(k => k.Question.Key), QuestRunJudge.ChooseKnown(Enumerable.Reverse(pool)).Select(k => k.Question.Key));
    }

    [Fact]
    public void The_manifests_snapshot_of_the_answers_is_what_a_run_replays()
    {
        Directory.CreateDirectory(_root);
        var (_, first, _) = Run();
        var kept = Path.Combine(_root, "kept.jsonl");
        File.WriteAllLines(kept, first.Pending.Select(j => JsonSerializer.Serialize(Answer(j, "unsure"), QuestRunReader.Json)));
        var manifest = new QuestRunManifest { Run = 2 };
        manifest.Items.Add(new SourceItem("judgements", "answers", "h", "h", kept, DateTimeOffset.MinValue, 2));
        var book = QuestRunJudge.Read(manifest);
        foreach (var j in first.Pending)
            Assert.Equal("unsure", book.Ask(j)!.Word);
        Assert.Empty(book.Pending);
        Assert.Empty(QuestRunJudge.Read(new QuestRunManifest()).Pending);
    }

    [Fact]
    public void Answers_count_only_from_a_model_whose_latest_check_of_their_type_passed_and_a_sure_answer_supersedes_an_unsure_one()
    {
        Directory.CreateDirectory(_root);
        var (_, first, _) = Run();
        var (visit, talk, zone) = (Line(first, "Locate the radio tower"), Line(first, "Talk to"), Assert.Single(first.Pending, j => j.Type == "zone"));
        JudgementBook Read(params JudgementAnswer[] answers)
        {
            var kept = Path.Combine(_root, $"kept-{Guid.NewGuid():N}.jsonl");
            File.WriteAllLines(kept, answers.Select(a => JsonSerializer.Serialize(a, QuestRunReader.Json)));
            var checks = Path.Combine(_root, "checks.jsonl");
            File.WriteAllLines(checks, new[]
                {
                    ("weak-model", "match", true), ("strong-model", "match", true), ("strong-model", "zone", true), ("weak-model", "match", false),
                    ("stronger-model", "match", true), ("stronger-model", "zone", true),
                    // Passed for zones only, and a check of no type (scored before checks went by type): neither counts for a match.
                    ("zone-model", "zone", true), ("untyped-model", null, true),
                }
                .Select(c => new JsonObject { ["model"] = c.Item1, ["type"] = c.Item2, ["run"] = 1, ["right"] = c.Item3 ? 9 : 7, ["total"] = 10, ["passed"] = c.Item3 }
                    .ToJsonString()));
            var manifest = new QuestRunManifest { Run = 2 };
            manifest.Items.Add(new SourceItem("judgements", "answers", "h", "h", kept, DateTimeOffset.MinValue, 2));
            manifest.Items.Add(new SourceItem("judgements", "checks", "c", "c", checks, DateTimeOffset.MinValue, 2));
            return QuestRunJudge.Read(manifest);
        }

        // The weak model's latest check failed: its answers do not count, so its questions stay pending.
        var book = Run(from: Read(Answer(visit, C(7), "weak-model"), Answer(talk, "none", "weak-model"), Answer(visit, "unsure", "strong-model"),
            Answer(zone, "zone_four", "strong-model"), Answer(zone, "unsure", "stronger-model"), Answer(talk, "none", "zone-model"),
            Answer(talk, "none", "untyped-model"))).Book;
        Assert.Equal([talk.Key], book.Pending.Select(j => j.Key));
        // Unsure is asked again; a later unsure does not undo a sure answer.
        Assert.Equal([visit.Key], book.Unsure.Select(j => j.Key));
        Assert.Equal("zone_four", book.Ask(zone)!.Word);
        QuestRunJudge.Write(_root, book);
        Assert.Equal([visit.Key], QuestRunJudge.ReadPending(QuestRunJudge.ReaskPath(_root)).Select(j => j.Key));
        string[] Exported() => [.. JsonNode.Parse(File.ReadAllText(Path.Combine(QuestRunJudge.PromptsFolder(_root), "export.json")))!["keys"]!.AsObject()
            .Select(k => k.Key)];
        QuestRunJudge.Export(_root, 20, null);
        Assert.Equal([talk.Key], Exported());
        QuestRunJudge.Export(_root, 20, null, reask: true);
        Assert.Equal(new[] { talk.Key, visit.Key }.Order(StringComparer.Ordinal), Exported());
        Assert.Equal(1, QuestRunJudge.Import(_root, Lines(Said(visit.Key, C(7))), "stronger-model"));

        // The stronger model's sure answer supersedes the strong model's unsure one.
        var settled = Run(from: Read(Answer(visit, "unsure", "strong-model"), Answer(visit, C(7), "stronger-model"))).Book;
        Assert.Empty(settled.Unsure);
        Assert.Equal(C(7), settled.Ask(visit)!.Word);
    }

    [Fact]
    public void A_match_question_tells_steps_and_branches_apart_and_names_quest_items()
    {
        var page = Page("\n").Replace("* Locate the radio tower", "===If you take the made-up branch===\n* Locate the radio tower", StringComparison.Ordinal);
        var visit = Line(Run(page: page).Book, "Locate the radio tower");
        // Its place among the page's objective lines (headings are not lines) and the branch heading above it.
        Assert.Equal(5, visit.Input["position"]!.GetValue<int>());
        Assert.Equal("If you take the made-up branch", visit.Input["section"]!.GetValue<string>());
        JsonNode Candidate(string id) => visit.Input["candidates"]!.AsArray().Single(c => c!["id"]!.GetValue<string>() == id)!;
        // The step's part in the chapter, its trader, the parts it follows, and the objective's place in its step.
        Assert.Equal((1, 2, Trader), (Candidate(C(2))["part"]!.GetValue<int>(), Candidate(C(2))["order"]!.GetValue<int>(),
            Candidate(C(2))["stepTrader"]!.GetValue<string>()));
        Assert.Null(Candidate(C(2))["after"]);
        Assert.Equal("[{\"part\":1,\"state\":\"completed\"}]", Candidate(C(40))["after"]!.ToJsonString());
        Assert.Equal((2, 1), (Candidate(C(40))["part"]!.GetValue<int>(), Candidate(C(40))["order"]!.GetValue<int>()));

        // A quest item has its English name from tarkov.dev's quest items; an id unknown to both stays as it is.
        var cat = new Catalogue([], [], new Dictionary<string, string>(), null, new Dictionary<string, string> { [C(90)] = "Made-up quest thing" });
        Assert.Equal(("Made-up quest thing", C(91)), (cat.ItemName(C(90)), cat.ItemName(C(91))));
    }

    private static JsonObject Alike(string id, int part, string zone, int? after = null)
    {
        var c = new JsonObject { ["id"] = id, ["step"] = "s" + part, ["part"] = part, ["type"] = "visit", ["count"] = 1, ["zones"] = new JsonArray(zone), ["order"] = 1 };
        if (after is { } a)
            c["after"] = new JsonArray(new JsonObject { ["part"] = a, ["state"] = "completed" });
        return c;
    }

    [Fact]
    public void A_line_may_match_a_set_of_alternatives_only_when_they_are_alike_and_none_follows_another()
    {
        // Parts 36, 42 and 45 repeat one visit; part 50 follows 36, so neither stays; part 2's zone differs.
        var input = new JsonObject
        {
            ["chapter"] = Chapter, ["line"] = "The made-up shared exit",
            ["candidates"] = new JsonArray(Alike(C(71), 36, "zone_x"), Alike(C(72), 42, "zone_x"), Alike(C(73), 45, "zone_x"), Alike(C(74), 50, "zone_x", 36),
                Alike(C(75), 2, "zone_y")),
        };
        var question = QuestRunJudge.Make("match", "7001", "shared", input, [C(71), C(72), C(73), C(74), C(75)]);
        Assert.Equal([[C(72), C(73)]], QuestRunJudge.Alternatives(question));
        var book = new JudgementBook([]);
        book.Pending.Add(question);
        QuestRunJudge.Write(_root, book);
        Assert.Contains($"\"alternatives\":[[\"{C(72)}\",\"{C(73)}\"]]", File.ReadAllText(QuestRunJudge.Export(_root, 20, null).Files[0]), StringComparison.Ordinal);
        JsonObject Set(params string[] ids) => new() { ["key"] = question.Key, ["answer"] = new JsonArray([.. ids.Select(i => (JsonNode)i)]), ["why"] = "made-up reason" };
        foreach (var bad in new[] { Set(C(71), C(72)), Set(C(72)), Set(C(72), C(72)), Set(C(72), C(75)) })
            Assert.Contains("alternatives group", Assert.Throws<ArgumentException>(() => QuestRunJudge.Import(_root, Lines(bad), "test-model")).Message,
                StringComparison.Ordinal);
        Assert.Equal(1, QuestRunJudge.Import(_root, Lines(Set(C(73), C(72))), "test-model"));
    }

    [Fact]
    public void A_set_answer_matches_the_line_to_each_alternative()
    {
        const string chapter = "bbbbbbbbbbbbbbbbbbbb0051", stepA = "bbbbbbbbbbbbbbbbbbbb0052", stepB = "bbbbbbbbbbbbbbbbbbbb0053";
        static JsonObject Quest(string id, string name, JsonArray finish) => new()
        {
            ["_id"] = id, ["isStoryQuest"] = true, ["location"] = "any", ["traderId"] = "",
            ["localization"] = new JsonObject { ["en"] = new JsonObject { [id + " name"] = name } },
            ["conditions"] = new JsonObject { ["AvailableForStart"] = new JsonArray(), ["AvailableForFinish"] = finish, ["Fail"] = new JsonArray() },
        };
        static JsonObject Step(string id, int index) => new() { ["id"] = C(80 + index), ["conditionType"] = "Quest", ["target"] = id, ["status"] = new JsonArray(4), ["index"] = index };
        static JsonObject Visit(int n) => new() { ["id"] = C(n), ["conditionType"] = "VisitPlace", ["target"] = "zone_alt", ["value"] = 1, ["index"] = 0, ["parentId"] = "" };
        var templates = new JsonObject
        {
            [chapter] = Quest(chapter, "Alt Chapter", new JsonArray(Step(stepA, 0), Step(stepB, 1))),
            [stepA] = Quest(stepA, "", new JsonArray(Visit(61))), [stepB] = Quest(stepB, "", new JsonArray(Visit(62))),
        }.ToJsonString();
        List<QuestFact> Facts(JudgementBook book) => QuestRunStory.Facts(QuestRunSpt.Parse(templates, MapIds), Spt,
            [new StoryPage(7002, 7102, "Alt Chapter (story chapter)", "==Objectives==\n* The made-up shared gate\n")], Cat(), Zones(), new QuestRunManifest { Run = 1 }, book)
            .Select(QuestRunRules.Decide).ToList();
        var asked = new JudgementBook([]);
        Facts(asked);
        var question = Assert.Single(asked.Pending);
        Assert.Equal([[C(61), C(62)]], QuestRunJudge.Alternatives(question));

        var facts = Facts(new JudgementBook([new(question.Key, question.InputHash, new JsonArray(C(61), C(62)), "made-up reason", "test-model", 1, At)]));
        Assert.Equal(["line 1", "line 1"], new[] { (stepA, C(61)), (stepB, C(62)) }.Select(x => Fact(facts, x.Item1, QuestRunStory.Objective, x.Item2).Values.Wiki?.Display));
    }

    [Theory]
    [InlineData(18, 20, true)]
    [InlineData(17, 20, false)]
    [InlineData(9, 10, true)]
    [InlineData(8, 10, false)]
    [InlineData(0, 0, false)]
    public void A_model_passes_with_nine_in_ten_known_answers_right(int right, int total, bool passes)
    {
        Assert.Equal(passes, QuestRunJudge.Passes(right, total));
        if (total > 0)
            Assert.Equal(passes, right >= QuestRunJudge.Needed(total));
    }

    [Fact]
    public void A_curated_known_set_is_never_rewritten_and_a_changed_or_pending_question_is_left_out_of_the_check()
    {
        var (_, book, _) = Run();
        // Without a curated set the run chooses its own.
        Assert.Empty(QuestRunJudge.Write(_root, book));
        Assert.Equal(QuestRunJudge.ChooseKnown(book.Known).Select(k => k.Question.Key), QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root)).Select(k => k.Question.Key));

        var visit = Line(book, "Locate the radio tower");
        var talk = Line(book, "Talk to");
        var settled = book.Known.First(k => k.Question.Type == "match");
        var curated = new[]
        {
            new CuratedKnown(settled.Question.Key, settled.Question.InputHash, settled.Answer), new CuratedKnown(talk.Key, "made-up old hash", "none"),
            new CuratedKnown("match|7001|gone", "made-up hash", "none"), new CuratedKnown(visit.Key, visit.InputHash, C(7)),
        };
        var text = string.Join("\n", curated.Select(c => JsonSerializer.Serialize(c, QuestRunReader.Json))) + "\n";
        File.WriteAllText(QuestRunJudge.CuratedPath(_root), text);
        var stale = QuestRunJudge.Write(_root, Run().Book);
        // The curated answer stands where code settles the question unchanged; one that waits for its answer (visit) is
        // never a known one; the others are listed, not rewritten.
        var known = Assert.Single(QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root)));
        Assert.Equal((settled.Question.Key, settled.Question.InputHash, settled.Answer), (known.Question.Key, known.Question.InputHash, known.Answer));
        Assert.Equal([(talk.Key, talk.InputHash), ("match|7001|gone", null), (visit.Key, visit.InputHash)], stale.Select(k => (k.Key, k.Current)));
        Assert.Equal(3, File.ReadAllLines(QuestRunJudge.StalePath(_root)).Length);
        Assert.Equal(book.Known.Select(k => k.Question.Key).Distinct().Order(StringComparer.Ordinal),
            QuestRunJudge.ReadKnown(QuestRunJudge.CandidatesPath(_root)).Select(k => k.Question.Key));
        Assert.Equal(text, File.ReadAllText(QuestRunJudge.CuratedPath(_root)));
    }

    [Fact]
    public void A_line_its_maps_leave_several_objectives_for_is_asked_and_the_page_order_decides_nothing()
    {
        // A chapter that visits one map in its first and its third part, each unlocking the next, with an item line
        // between them, and no objective texts: the line naming the map fits all three visits, so code pairs none.
        const string chapter = "bbbbbbbbbbbbbbbbbbbb0061", stepA = "bbbbbbbbbbbbbbbbbbbb0062", stepB = "bbbbbbbbbbbbbbbbbbbb0063", stepC = "bbbbbbbbbbbbbbbbbbbb0064";
        static JsonObject Quest(string id, string name, JsonArray finish, string? after = null) => new()
        {
            ["_id"] = id, ["isStoryQuest"] = true, ["location"] = "any", ["traderId"] = "",
            ["localization"] = new JsonObject { ["en"] = new JsonObject { [id + " name"] = name } },
            ["conditions"] = new JsonObject
            {
                ["AvailableForStart"] = after is null ? new JsonArray()
                    : new JsonArray(new JsonObject { ["id"] = C(89), ["conditionType"] = "Quest", ["target"] = after, ["status"] = new JsonArray(4) }),
                ["AvailableForFinish"] = finish, ["Fail"] = new JsonArray(),
            },
        };
        static JsonObject Step(string id, int index) => new() { ["id"] = C(80 + index), ["conditionType"] = "Quest", ["target"] = id, ["status"] = new JsonArray(4), ["index"] = index };
        static JsonObject Visit(int n, string zone) => new() { ["id"] = C(n), ["conditionType"] = "VisitPlace", ["target"] = zone, ["value"] = 1, ["index"] = n, ["parentId"] = "" };
        var templates = new JsonObject
        {
            [chapter] = Quest(chapter, "Map Chapter", new JsonArray(Step(stepA, 0), Step(stepB, 1), Step(stepC, 2))),
            [stepA] = Quest(stepA, "", new JsonArray(Visit(91, "zone_house"))),
            [stepB] = Quest(stepB, "", new JsonArray(new JsonObject
            {
                ["id"] = C(92), ["conditionType"] = "FindItem", ["target"] = new JsonArray(Widget), ["value"] = 1, ["index"] = 0, ["parentId"] = "",
            }), stepA),
            [stepC] = Quest(stepC, "", new JsonArray(Visit(93, "zone_mark"), Visit(94, "zone_inside")), stepB),
        }.ToJsonString();
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)
        {
            ["zone_house"] = [new GameZone(MapA, 0, 0, 0, [530])], ["zone_mark"] = [new GameZone(MapA, 300, 20, 300, [530])],
            ["zone_inside"] = [new GameZone(MapA, 301, 20, 300, [530])],
        };
        var book = new JudgementBook([]);
        var facts = QuestRunStory.Facts(QuestRunSpt.Parse(templates, MapIds), Spt, [new StoryPage(7003, 7103, "Map Chapter (story chapter)",
            "==Objectives==\n* Locate a made-up house\n* Obtain the [[Test Widget]]\n* Locate the made-up mark on [[Test Map A]]\n")], Cat(), zones,
            new QuestRunManifest { Run = 1 }, book).Select(QuestRunRules.Decide).ToList();
        Assert.All(new[] { (stepA, C(91)), (stepC, C(93)), (stepC, C(94)) }, x => Assert.Null(Fact(facts, x.Item1, QuestRunStory.Objective, x.Item2).Values.Wiki?.Display));
        Assert.Equal("line 2", Fact(facts, stepB, QuestRunStory.Objective, C(92)).Values.Wiki?.Display);
        Assert.Equal([C(91), C(93), C(94), "none", "unsure"], Line(book, "Locate the made-up mark").Allowed);
        Assert.Equal([C(91), C(93), C(94), "none", "unsure"], Line(book, "Locate a made-up house").Allowed);
    }

    // A made-up chapter of one step and alternatives after it, each objective with an English text as SPT's file gives one.
    private static string TextTemplates(params (string Step, string? After, JsonObject[] Objectives)[] steps)
    {
        const string chapter = "bbbbbbbbbbbbbbbbbbbb0071";
        static JsonObject Quest(string id, string name, JsonArray finish, JsonObject texts, string? after = null)
        {
            texts[id + " name"] = name;
            return new()
            {
                ["_id"] = id, ["isStoryQuest"] = true, ["location"] = "any", ["traderId"] = "",
                ["localization"] = new JsonObject { ["en"] = texts },
                ["conditions"] = new JsonObject
                {
                    ["AvailableForStart"] = after is null ? new JsonArray()
                        : new JsonArray(new JsonObject { ["id"] = C(189), ["conditionType"] = "Quest", ["target"] = after, ["status"] = new JsonArray(4) }),
                    ["AvailableForFinish"] = finish, ["Fail"] = new JsonArray(),
                },
            };
        }
        var templates = new JsonObject
        {
            [chapter] = Quest(chapter, "Text Chapter", new JsonArray([.. steps.Select((s, i) => (JsonNode)new JsonObject
            {
                ["id"] = C(180 + i), ["conditionType"] = "Quest", ["target"] = s.Step, ["status"] = new JsonArray(4), ["index"] = i,
            })]), new JsonObject()),
        };
        foreach (var (step, after, objectives) in steps)
        {
            var texts = new JsonObject();
            foreach (var o in objectives)
            {
                texts[o["id"]!.GetValue<string>()] = o["text"]!.GetValue<string>();
                o.Remove("text");
            }
            templates[step] = Quest(step, "", new JsonArray([.. objectives]), texts, after);
        }
        return templates.ToJsonString();
    }

    private static JsonObject TextVisit(int n, string zone, string text) =>
        new() { ["id"] = C(n), ["conditionType"] = "VisitPlace", ["target"] = zone, ["value"] = 1, ["index"] = 0, ["parentId"] = "", ["text"] = text };

    private static JsonObject TextFind(int n, string text, params string[] items) => new()
    {
        ["id"] = C(n), ["conditionType"] = "FindItem", ["target"] = new JsonArray([.. items.Select(i => (JsonNode)i)]), ["value"] = 1, ["index"] = 0,
        ["parentId"] = "", ["text"] = text,
    };

    private static JsonObject TextExtract(int n, string text) => new()
    {
        ["id"] = C(n), ["conditionType"] = "CounterCreator", ["value"] = 1, ["index"] = 0, ["parentId"] = "", ["text"] = text,
        ["counter"] = new JsonObject
        {
            ["conditions"] = new JsonArray(new JsonObject { ["conditionType"] = "ExitStatus", ["status"] = new JsonArray("Survived") },
                new JsonObject { ["conditionType"] = "Location", ["target"] = new JsonArray("testmap_b") }),
        },
    };

    private static (List<QuestFact> Facts, JudgementBook Book, QuestRunManifest Manifest) RunText(string templates, string page,
        Dictionary<string, List<GameZone>> zones)
    {
        var book = new JudgementBook([]);
        var manifest = new QuestRunManifest { Run = 1 };
        var facts = QuestRunStory.Facts(QuestRunSpt.Parse(templates, MapIds), Spt, [new StoryPage(7004, 7104, "Text Chapter (story chapter)", page)], Cat(), zones,
            manifest, book).Select(QuestRunRules.Decide).ToList();
        return (facts, book, manifest);
    }

    [Fact]
    public void A_line_goes_to_the_objective_whose_text_it_repeats_whatever_the_page_order()
    {
        // Two parts, one after the other, each visiting the same map: the page lists the second part's visit first, and
        // words a little apart from SPT's for the first part's. Order would pair them the other way round.
        const string first = "bbbbbbbbbbbbbbbbbbbb0072", second = "bbbbbbbbbbbbbbbbbbbb0073";
        var templates = TextTemplates((first, null, [TextVisit(101, "zone_pump", "Reach the made-up pump room on Test Map A")]),
            (second, first, [TextVisit(102, "zone_fan", "Turn on the made-up fan")]));
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal)
        {
            ["zone_pump"] = [new GameZone(MapA, 0, 0, 0, [530])], ["zone_fan"] = [new GameZone(MapA, 50, 0, 50, [530])],
        };
        var (facts, book, manifest) = RunText(templates,
            "==Objectives==\n* Reach the made-up fan room on [[Test Map A]]\n* (Optional) Reach the made-up pump room at [[Test Map A]]\n", zones);
        // The second line is near SPT's words ("at" for "on"); the first is like no text, so it is matched by its map, to
        // the only visit there no line's words match.
        Assert.Equal("line 2", Fact(facts, first, QuestRunStory.Objective, C(101)).Values.Wiki?.Display);
        Assert.Equal("line 1", Fact(facts, second, QuestRunStory.Objective, C(102)).Values.Wiki?.Display);
        Assert.Empty(book.Pending);
        Assert.Equal(1, manifest.Counts["story lines matched by text"]);

        // A line whose words match no objective never takes one another line's words match.
        var (other, otherBook, _) = RunText(templates,
            "==Objectives==\n* Locate the made-up shed on [[Test Map A]]\n* Reach the made-up pump room on Test Map A\n", zones);
        Assert.Equal("line 2", Fact(other, first, QuestRunStory.Objective, C(101)).Values.Wiki?.Display);
        Assert.Equal("line 1", Fact(other, second, QuestRunStory.Objective, C(102)).Values.Wiki?.Display);
        Assert.Empty(otherBook.Pending);
    }

    [Fact]
    public void A_line_matched_by_its_words_has_its_objective_s_type_whatever_its_verb()
    {
        // "Unlock" tells no type; the line repeats the visit's words, so the wiki gives a visit and the two agree.
        const string step = "bbbbbbbbbbbbbbbbbbbb0078";
        var templates = TextTemplates((step, null, [TextVisit(160, "zone_door", "Unlock the made-up door")]));
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal) { ["zone_door"] = [new GameZone(MapA, 0, 0, 0, [530])] };
        var (facts, _, _) = RunText(templates, "==Objectives==\n* Unlock the made-up door\n", zones);
        var objective = Fact(facts, step, QuestRunStory.Objective, C(160));
        Assert.Equal(("agree", "visit"), (objective.Relation, objective.Values.Wiki?.Value?.GetValue<string>()));
    }

    [Fact]
    public void A_line_repeating_alternatives_words_matches_each_ending_and_a_tie_in_parts_that_follow_one_another_is_asked()
    {
        // One part, then three endings after it, none after another: each ends with the same extract and the same find,
        // the second ending's find listing one item more. The first part and the first ending repeat a visit's words.
        const string start = "bbbbbbbbbbbbbbbbbbbb0074", endA = "bbbbbbbbbbbbbbbbbbbb0075", endB = "bbbbbbbbbbbbbbbbbbbb0076", endC = "bbbbbbbbbbbbbbbbbbbb0077";
        var templates = TextTemplates((start, null, [TextVisit(110, "zone_gate", "Arrive at the made-up gate")]),
            (endA, start, [TextVisit(111, "zone_gate", "Arrive at the made-up gate"), TextExtract(112, "Escape from the made-up port"),
                TextFind(113, "Obtain the made-up diagram", Widget)]),
            (endB, start, [TextExtract(122, "Escape from the made-up port"), TextFind(123, "Obtain the made-up diagram", Widget, Gadget)]),
            (endC, start, [TextExtract(132, "Escape from the made-up port"), TextFind(133, "Obtain the made-up diagram", Widget)]));
        var zones = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal) { ["zone_gate"] = [new GameZone(MapA, 0, 0, 0, [530])] };
        var (facts, book, manifest) = RunText(templates,
            "==Objectives==\n* Arrive at the made-up gate\n* Escape from the made-up port\n* (Optional) Obtain the made-up diagram\n", zones);
        Assert.All(new[] { (endA, C(112)), (endB, C(122)), (endC, C(132)) },
            x => Assert.Equal("line 2", Fact(facts, x.Item1, QuestRunStory.Objective, x.Item2).Values.Wiki?.Display));
        Assert.All(new[] { (endA, C(113)), (endB, C(123)), (endC, C(133)) },
            x => Assert.Equal("line 3", Fact(facts, x.Item1, QuestRunStory.Objective, x.Item2).Values.Wiki?.Display));
        // The visit's two objectives lie in parts one after the other: a model's question, with only those two.
        var gate = Assert.Single(book.Pending);
        Assert.Equal([C(110), C(111), "none", "unsure"], gate.Allowed);
        Assert.Null(Fact(facts, start, QuestRunStory.Objective, C(110)).Values.Wiki?.Display);
        Assert.Equal((2, 1), (manifest.Counts["story lines matched by text"], manifest.Counts["story lines tied by text"]));
    }

    [Fact]
    public void An_ending_find_that_lists_one_item_more_joins_its_alternatives()
    {
        static JsonObject Find(string id, int part, params string[] items) => new()
        {
            ["id"] = id, ["step"] = "s" + part, ["part"] = part, ["type"] = "findItem", ["count"] = 1, ["order"] = 1,
            ["items"] = new JsonArray([.. items.Select(i => (JsonNode)QuestRunJudge.Named(i, "made-up item"))]),
        };
        // Three endings each find X; the first and the third find Y, the second X and Y.
        var input = new JsonObject
        {
            ["chapter"] = Chapter, ["line"] = "Obtain the made-up diagram",
            ["candidates"] = new JsonArray(Find(C(141), 10, Widget), Find(C(142), 20, Widget), Find(C(143), 30, Widget),
                Find(C(151), 10, Gadget), Find(C(152), 20, Widget, Gadget), Find(C(153), 30, Gadget)),
        };
        var question = QuestRunJudge.Make("match", "7001", "diagram", input, [C(141), C(142), C(143), C(151), C(152), C(153)]);
        Assert.Equal([[C(141), C(142), C(143)], [C(151), C(153), C(152)]], QuestRunJudge.Alternatives(question));
    }
}
