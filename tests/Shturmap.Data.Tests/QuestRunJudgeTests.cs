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
    public void Check_scores_a_model_on_the_known_answers_and_records_the_score()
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
            {"data":{"tasks":{"dddddddddddddddddddd0001":{"id":"dddddddddddddddddddd0001","objectives":[
              {"id":"dddddddddddddddddddd0101","type":"visit","description":"dddddddddddddddddddd0101 description","zones":[{"id":"td_zone","map":"MAP-A"}]},
              {"id":"dddddddddddddddddddd0102","type":"visit","description":"Two zones","zones":[{"id":"td_zone","map":"MAP-A"},{"id":"other_1","map":"MAP-A"}]}]}}}}
            """.Replace("MAP-A", MapA, StringComparison.Ordinal));
        var named = new HashSet<string> { MapA + "|td_zone", MapA + "|other_1" };
        var knownZone = Assert.Single(QuestRunJudge.KnownZones(tasks, new Dictionary<string, string> { ["dddddddddddddddddddd0101 description"] = "Find the made-up hut" },
            cat, zones, named));
        Assert.Equal(("td_zone", "Find the made-up hut"), (knownZone.Answer, knownZone.Question.Input["line"]!.GetValue<string>()));
        // The tarkov.dev zone itself is offered; another zone it names, and the plant zone, are not.
        Assert.Equal(["other_2", "other_3", "td_zone", "none", "unsure"], knownZone.Question.Allowed);
        book.Known.Add(knownZone);

        QuestRunJudge.Write(_root, book);
        var known = QuestRunJudge.ReadKnown(QuestRunJudge.KnownPath(_root));
        Assert.Contains(known, k => k.Question.Type == "zone");
        var answers = known.Select((k, i) => Said(k.Question.Key, i == 0 ? "unsure" : k.Answer)).ToArray();
        var (right, total, wrong) = QuestRunJudge.Check(_root, Lines(answers), "test-model", new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero));
        Assert.Equal((known.Count - 1, known.Count), (right, total));
        Assert.StartsWith(known[0].Question.Key + ": unsure, right ", Assert.Single(wrong), StringComparison.Ordinal);
        var record = JsonNode.Parse(File.ReadAllLines(Path.Combine(QuestRunJudge.Folder(_root), "checks.jsonl")).Single())!;
        Assert.Equal(("test-model", known.Count - 1), (record["model"]!.GetValue<string>(), record["right"]!.GetValue<int>()));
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
    public void Answers_count_only_from_a_model_whose_latest_check_passed_and_a_sure_answer_supersedes_an_unsure_one()
    {
        Directory.CreateDirectory(_root);
        var (_, first, _) = Run();
        var (visit, talk, zone) = (Line(first, "Locate the radio tower"), Line(first, "Talk to"), Assert.Single(first.Pending, j => j.Type == "zone"));
        JudgementBook Read(params JudgementAnswer[] answers)
        {
            var kept = Path.Combine(_root, $"kept-{Guid.NewGuid():N}.jsonl");
            File.WriteAllLines(kept, answers.Select(a => JsonSerializer.Serialize(a, QuestRunReader.Json)));
            var checks = Path.Combine(_root, "checks.jsonl");
            File.WriteAllLines(checks, new[] { ("weak-model", true), ("strong-model", true), ("weak-model", false), ("stronger-model", true) }
                .Select(c => new JsonObject { ["model"] = c.Item1, ["run"] = 1, ["right"] = c.Item2 ? 9 : 7, ["total"] = 10, ["passed"] = c.Item2 }.ToJsonString()));
            var manifest = new QuestRunManifest { Run = 2 };
            manifest.Items.Add(new SourceItem("judgements", "answers", "h", "h", kept, DateTimeOffset.MinValue, 2));
            manifest.Items.Add(new SourceItem("judgements", "checks", "c", "c", checks, DateTimeOffset.MinValue, 2));
            return QuestRunJudge.Read(manifest);
        }

        // The weak model's latest check failed: its answers do not count, so its questions stay pending.
        var book = Run(from: Read(Answer(visit, C(7), "weak-model"), Answer(talk, "none", "weak-model"), Answer(visit, "unsure", "strong-model"),
            Answer(zone, "zone_four", "strong-model"), Answer(zone, "unsure", "stronger-model"))).Book;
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
}
