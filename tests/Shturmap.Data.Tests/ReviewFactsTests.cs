#if DEVTOOLS
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.App.Dev.Review;
using Shturmap.Cli.QuestRun;

namespace Shturmap.Data.Tests;

// The CLI's serialized shape, made-up sources only; no Windows window or player data.
public sealed class ReviewFactsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("shturmap-review-facts-").FullName;
    public void Dispose() => Directory.Delete(_root, true);

    private ReviewPlace Place => ReviewPlace.For(_root, Path.Combine(_root, "cache"));

    private static QuestFact Fact(string quest = "test-q1", string kind = "min level", int index = 0) => new()
    {
        Fact = $"{quest}|{kind}|test-objective|pve", Quest = quest, QuestName = "Test Quest " + quest, Trader = "Test Trader",
        Kind = kind, Target = "test-objective", FactIndex = index, Modes = ["pve"],
        Values = new FactValues
        {
            TarkovDev = new FactSource(JsonValue.Create(10), new JsonObject { ["file"] = "pve/tasks", ["fingerprint"] = "test-f0" }) { Display = "10" },
            Wiki = new FactSource(JsonValue.Create(12), new JsonObject { ["page"] = 7, ["rev"] = 101 }) { Display = "12" },
        },
        Rule = "R5 open", Result = new FactResult(JsonValue.Create(10), "open"), Relation = "differ", Differ = true,
        Correction = "open", Run = 5, Since = 2,
        Previous = new FactPrevious("R3 wiki", new FactResult(JsonValue.Create(12), "wiki"), 4),
    };

    private List<ReviewClaim> Read(params QuestFact[] facts)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Place.FactsFile)!);
        File.WriteAllLines(Place.FactsFile, facts.Select(f => JsonSerializer.Serialize(f, QuestRunReader.Json)));
        return ReviewClaim.Read(Place);
    }

    [Fact]
    public void Facts_keep_the_answer_index_sources_and_decision_and_make_one_row_per_quest()
    {
        Directory.CreateDirectory(Place.WikiCache);
        File.WriteAllText(Place.PageFile(7, 101), new JsonObject
        {
            ["Title"] = "Test Quest page", ["Timestamp"] = "2026-01-01T00:00:00+00:00", ["Content"] = "made up",
        }.ToJsonString());
        var first = Fact(index: 3);
        first.Values.History = new FactHistory(true, true, ["made-up history basis"]);
        var second = Fact(kind: "hand-over count", index: 1);
        second.Rule = "R3 wiki";
        second.Result = new FactResult(JsonValue.Create(12), "wiki");
        second.Run = 7;
        second.Correction = "set";
        var claims = Read(first, second);
        Assert.Equal(2, claims.Count);
        Assert.Equal(new FactKey(first.Quest, first.Kind, 3), claims[0].Key);
        Assert.Equal(("10", "12", "differ", "open"), (claims[0].TarkovDevValue, claims[0].WikiValue, claims[0].Verdict, claims[0].SettledBy));
        Assert.Equal(("Test Quest page", 7L, 101L, "test-f0"), (claims[0].WikiTitle, claims[0].WikiPageId, claims[0].WikiRevId, claims[0].Fingerprint));
        Assert.Contains("made-up history basis", claims[0].Notes);
        Assert.Equal("pve/tasks", claims[0].TarkovDevFile!["name"]!.GetValue<string>());
        var session = new ReviewSession(claims, [], _ => { });
        var row = Assert.Single(ReviewList.Rows(session));
        Assert.Equal((1, 0, 1, 7), (row.Open, row.Answered, row.Agree, row.ChangedInRun));
        Assert.Equal("R3 wiki · R5 open", row.Rule);
        Assert.Contains("min level: 10 (open)", row.Result);
        Assert.Contains("hand-over count: 12 (wiki)", row.Result);
        Assert.Single(ReviewList.Filter([row], null, null, null, first.QuestName));
        Assert.Single(session.Quests[0].Settled);
    }

    [Fact]
    public void Open_by_reason_uses_fact_counts_and_combines_with_the_existing_filters()
    {
        var history = Fact("history");
        history.Values.History = new FactHistory(true, true, ["test"]);
        var pages = Fact("pages");
        pages.PagesContradict = true;
        var marked = Fact("marked");
        marked.Rule = "R4 tarkov.dev";
        marked.Correction = "mark only";
        marked.Values.Wiki = marked.Values.Wiki! with { Usable = false };
        var changed = Fact("changed");
        changed.Rule = "R0 owner";
        changed.Values.Owner = new FactOwner(JsonValue.Create(10), false, true);
        var settled = Fact("settled");
        settled.Rule = "R3 wiki";
        settled.Correction = "set";
        var session = new ReviewSession(Read(history, pages, marked, changed, settled), [], _ => { });
        var rows = ReviewList.Rows(session);
        foreach (var (reason, quest) in new[]
        {
            (ReviewOpenReason.HistoryBoth, "history"), (ReviewOpenReason.PagesContradict, "pages"),
            (ReviewOpenReason.MarkOnly, "marked"), (ReviewOpenReason.Changed, "changed"),
        })
        {
            var row = Assert.Single(ReviewList.Filter(rows, null, "Test Trader", null, "", reason));
            Assert.Equal(quest, row.QuestId);
            Assert.Equal(1, row.Reasons[reason]);
            Assert.Empty(ReviewList.Filter(rows, null, "Other Trader", null, "", reason));
        }
        Assert.Equal(QuestStatus.Changed, rows.Single(r => r.QuestId == "changed").Status);
        Assert.True(rows.Single(r => r.QuestId == "marked").HasCard);
        Assert.True(session.OpenQuest("marked"));
    }

    [Fact]
    public void Answered_pairs_stay_decided_when_only_provenance_moves_and_change_when_either_value_moves()
    {
        var fact = Fact();
        var original = Assert.Single(Read(fact));
        var answer = ReviewAnswer.For(original, ReviewAnswer.Wiki, original.WikiValue, DateTimeOffset.UtcNow);
        fact.Values.Wiki = fact.Values.Wiki! with { From = new JsonObject { ["page"] = 7, ["rev"] = 102 } };
        fact.Values.TarkovDev = fact.Values.TarkovDev! with { From = new JsonObject { ["fingerprint"] = "test-f1" } };
        var same = Assert.Single(Read(fact));
        var session = new ReviewSession([same], [answer], _ => { });
        Assert.Equal(FactState.Decided, session.StateOf(same));
        Assert.Empty(ReviewList.Filter(ReviewList.Rows(session), null, null, null, "", ReviewOpenReason.Changed));
        foreach (var moved in new[] { same with { TarkovDevValue = "11" }, same with { WikiValue = "13" } })
        {
            var changed = new ReviewSession([moved], [answer], _ => { });
            Assert.Equal(FactState.Changed, changed.StateOf(moved));
            Assert.Single(ReviewList.Filter(ReviewList.Rows(changed), null, null, null, "", ReviewOpenReason.Changed));
        }
        // A fresh answer overrides the snapshot's changed owner flag until the next run.
        fact.Values.Owner = new FactOwner(JsonValue.Create(10), false, true);
        var ownerChanged = Assert.Single(Read(fact));
        var fresh = ReviewAnswer.For(ownerChanged, ReviewAnswer.Wiki, ownerChanged.WikiValue, DateTimeOffset.UtcNow);
        Assert.Equal(FactState.Decided, new ReviewSession([ownerChanged], [fresh], _ => { }).StateOf(ownerChanged));
    }

    [Fact]
    public void Review_answers_keep_the_existing_format_and_are_read_by_quest_run()
    {
        var fact = Fact(index: 2);
        var claim = Assert.Single(Read(fact));
        var session = new ReviewSession([claim], [], a => ReviewAnswers.Append(Place.AnswersFile, a));
        session.Answer(ReviewAnswer.Wiki);
        var line = Assert.Single(File.ReadLines(Place.AnswersFile));
        var answer = JsonNode.Parse(line)!.AsObject();
        Assert.Equal(2, answer["factIndex"]!.GetValue<int>());
        Assert.Equal(fact.Target, answer["target"]!.GetValue<string>());
        Assert.Equal("12", answer["wikiValue"]!.GetValue<string>());
        Assert.Null(answer["fact"]);
        QuestRunOwner.Apply(fact, [answer], null, new Shturmap.Cli.Wiki.Catalogue([], [], new Dictionary<string, string>()));
        Assert.NotNull(fact.Values.Owner);
        Assert.True(JsonNode.DeepEquals(JsonValue.Create(12), fact.Values.Owner!.Value));
        Assert.False(fact.Values.Owner.Changed);
        Assert.Equal(Path.Combine(_root, "wiki-check", "answers.jsonl"), Place.AnswersFile);
    }

    [Fact]
    public void Two_zones_of_one_quest_take_separate_answers_by_target_and_keep_indexes_when_reordered()
    {
        var tasks = JsonNode.Parse("""
            {"data":{"tasks":{"test-q1":{"id":"test-q1","objectives":[{"id":"test-place","zones":[
              {"id":"test-zone-b","map":"test-map","position":{"x":0,"y":0,"z":0},"outline":[{"x":0,"z":0},{"x":1,"z":1}],"top":1,"bottom":0},
              {"id":"test-zone-a","map":"test-map","position":{"x":0,"y":0,"z":0},"outline":[{"x":0,"z":0},{"x":1,"z":1}],"top":1,"bottom":0}]}]}}}}
            """)!;
        var gameFile = Path.Combine(_root, "zones.jsonl");
        File.WriteAllLines(gameFile, new[] { "test-zone-b", "test-zone-a" }.Select(id => new JsonObject
        {
            ["id"] = id, ["mapId"] = "test-map", ["corners"] = new JsonArray(new JsonArray(0, 0, 0), new JsonArray(1, 1, 1)),
            ["top"] = 1.1, ["bottom"] = 0,
        }.ToJsonString()));
        var manifest = new QuestRunManifest
        {
            Items = [new SourceItem("tarkov.dev", "pve/tasks", "test", "test", "", DateTimeOffset.MinValue, 1),
                new SourceItem("game", "zones", "test", "test", gameFile, DateTimeOffset.MinValue, 1) { DataPath = gameFile }],
        };
        var cat = new Shturmap.Cli.Wiki.Catalogue([], [], new Dictionary<string, string>());
        List<QuestFact> Extract() => QuestRunGame.Facts(manifest, "pve", tasks, cat, [], new Dictionary<string, QuestFact>());
        var facts = Extract();
        Assert.Equal(["test-zone-a", "test-zone-b"], facts.OrderBy(f => f.FactIndex).Select(f => f.Target));
        Assert.Equal([0, 1], facts.OrderBy(f => f.Target).Select(f => f.FactIndex));
        var zones = tasks["data"]!["tasks"]!["test-q1"]!["objectives"]![0]!["zones"]!.AsArray();
        var first = zones[0]!;
        zones.RemoveAt(0);
        zones.Add(first);
        Assert.Equal(facts.Select(f => (f.Target, f.FactIndex)), Extract().Select(f => (f.Target, f.FactIndex)));

        var claims = Read(facts.ToArray());
        var written = new List<ReviewAnswer>();
        var session = new ReviewSession(claims, [], a => written.AddRange(a));
        Assert.Equal(2, session.OpenFacts);
        session.Answer(ReviewAnswer.TarkovDev);
        Assert.Equal(FactState.Decided, session.StateOf(claims[0]));
        Assert.Equal(FactState.Unanswered, session.StateOf(claims[1]));
        var answers = written.Select(a => JsonNode.Parse(a.ToLine())!.AsObject()).ToList();
        // The target wins over the positional index when quest-run reads the answer.
        answers[0]["factIndex"] = 99;
        QuestRunOwner.Apply(facts[0], answers, null, cat);
        QuestRunOwner.Apply(facts[1], answers, null, cat);
        Assert.NotNull(facts[0].Values.Owner);
        Assert.Null(facts[1].Values.Owner);
        Assert.False(facts[0].Values.Owner!.Changed);
        Assert.True(JsonNode.DeepEquals(facts[0].Values.TarkovDev!.Value, facts[0].Values.Owner!.Value));

        session.Answer(ReviewAnswer.Fixed, facts[1].Values.Game!.Value!.ToJsonString());
        Assert.Equal(2, written.Count);
        Assert.Equal(2, written.Select(a => ReviewAnswer.Parse(a.ToLine())!.Target).Distinct().Count());
        answers.Add(JsonNode.Parse(written[1].ToLine())!.AsObject());
        QuestRunOwner.Apply(facts[1], answers, null, cat);
        Assert.False(facts[1].Values.Owner!.Changed);
        Assert.True(JsonNode.DeepEquals(facts[1].Values.Game!.Value, facts[1].Values.Owner!.Value));
        Assert.Equal(FactState.Decided, session.StateOf(claims[1]));
    }

    [Fact]
    public void Claims_are_the_fallback_only_until_a_facts_file_exists()
    {
        var trader = Path.Combine(Place.RunsFolder, "test-trader");
        Directory.CreateDirectory(trader);
        File.WriteAllText(Path.Combine(trader, "claims.jsonl"), new JsonObject
        {
            ["questId"] = "legacy", ["questName"] = "Test legacy quest", ["factKind"] = "kappa", ["settledBy"] = "open",
        }.ToJsonString());
        Assert.Equal("legacy", Assert.Single(ReviewClaim.Read(Place)).QuestId);
        Assert.Equal("current", Assert.Single(Read(Fact("current"))).QuestId);
        File.WriteAllText(Place.FactsFile, "");
        Assert.Empty(ReviewClaim.Read(Place));
    }

    [Fact]
    public void New_columns_sort_and_reason_counts_come_from_all_of_a_quests_facts()
    {
        var a = Fact("a");
        a.Values.History = new FactHistory(true, true, ["test"]);
        var b = Fact("a", "hand-over count");
        b.Values.History = new FactHistory(true, true, ["test"]);
        var c = Fact("c");
        c.Rule = "R3 wiki";
        c.Result = new FactResult(JsonValue.Create(12), "wiki");
        c.Run = 9;
        var rows = ReviewList.Rows(new ReviewSession(Read(a, b, c), [], _ => { }));
        Assert.Equal(2, rows.Count);
        Assert.Equal(2, rows.Single(r => r.QuestId == "a").Reasons[ReviewOpenReason.HistoryBoth]);
        Assert.Equal("c", ReviewList.Sort(rows, ListColumn.ChangedInRun, true)[0].QuestId);
        Assert.Equal("c", ReviewList.Sort(rows, ListColumn.Rule, false)[0].QuestId);
        Assert.Equal(["a", "c"], ReviewList.Sort(rows, ListColumn.Result, false).Select(r => r.QuestId));
    }

    [Fact]
    public void The_facts_replay_has_all_four_reasons_and_keeps_the_claims_demo_as_a_fallback()
    {
        var claimsPlace = ReviewDemo.Write(_root);
        Assert.False(File.Exists(claimsPlace.FactsFile));
        Assert.Equal(36, ReviewList.Rows(new ReviewSession(ReviewClaim.Read(claimsPlace), ReviewAnswers.Read(claimsPlace.AnswersFile), _ => { })).Count);
        var place = ReviewPlace.For(Path.Combine(_root, ReviewDemo.FolderName, "facts-demo"), "unused-cache");
        var claims = ReviewClaim.Read(place);
        Assert.Equal(7, claims.Count);
        var session = new ReviewSession(claims, ReviewAnswers.Read(place.AnswersFile), _ => { });
        var rows = ReviewList.Rows(session);
        Assert.Equal("6 quests · 3 open · 1 changed since your answer · 1 answered · 1 all agree", ReviewList.Summary(rows));
        foreach (var reason in Enum.GetValues<ReviewOpenReason>())
            Assert.Single(ReviewList.Filter(rows, null, null, null, "", reason));
        Assert.Equal(2, rows.Single(r => r.Name == "Test Fact History").Reasons[ReviewOpenReason.HistoryBoth]);
        Assert.Single(ReviewList.Filter(rows, null, null, null, "Test Fact Pages"));
    }
}
#endif
