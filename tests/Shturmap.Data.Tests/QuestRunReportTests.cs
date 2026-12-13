using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
#if DEVTOOLS
using Shturmap.App.Dev.Review;
#endif

namespace Shturmap.Data.Tests;

// Invented names, values, revisions and local files only.
public sealed class QuestRunReportTests
{
    [Fact]
    public void Report_answers_use_distinct_facts_and_only_recorded_evidence()
    {
        using var f = new Fixture();
        var a = f.Fact("a", 1, 2);
        var b = f.Fact("b", 3, 4);
        b.Values.History = new FactHistory(true, true, ["history: Test Beta completed after Test Alpha started"]);
        QuestRunRules.Decide(b);
        var c = f.Fact("c", 5, 6);
        c.Values.Owner = new FactOwner(JsonValue.Create(9), false, true);
        QuestRunRules.Decide(c);
        var old = f.Fact("a", 1, 1);
        old.Run = 1;
        var unchanged = f.Fact("unchanged", 1, 1);
        unchanged.Run = 1;
        f.Save([a, b, c, unchanged], [old, a, a, b, c, unchanged]);
        f.Manifest.PreviousFactsPath = Path.Combine(f.Root, "previous.jsonl");
        File.WriteAllText(f.Manifest.PreviousFactsPath, JsonSerializer.Serialize(old, QuestRunReader.Json));
        f.Manifest.Notes.Add("wiki page:99 revision 102: source not cached or returned; could not refresh");

        QuestRunReport.Write(f.Root, f.Manifest);

        var html = File.ReadAllText(f.Report);
        Assert.Contains("Did anything change?", html);
        Assert.Contains("Waiting for me?", html);
        Assert.Contains("Anything broken?", html);
        Assert.Contains("Can I publish?", html);
        Assert.Contains("3 changed · 2 waiting · 1 source warning · publishing not produced yet", System.Net.WebUtility.HtmlDecode(html));
        Assert.Contains("not produced by this run yet", html);
        Assert.Single(Directory.GetFiles(Path.GetDirectoryName(f.Report)!, "*", SearchOption.AllDirectories));
        var data = Data(html);
        Assert.Equal(4, data["current"]!.AsArray().Count);
        Assert.Equal(5, data["records"]!.AsArray().Count); // A decision appears once, including duplicate log lines.
        var ownerFact = data["records"]!.AsArray().Single(r => r!["quest"]!.GetValue<string>() == "c")!;
        Assert.Equal("open", ownerFact["outcome"]!.GetValue<string>());
        Assert.Equal("Changed since your answer", ownerFact["reason"]!.GetValue<string>());
        Assert.DoesNotContain("RAW_WIKI_BODY", html);
        Assert.DoesNotContain("RAW_DEV_DESCRIPTION", html);
        Assert.DoesNotContain("2099-12-31", html); // A raw play time, never read by the report.
        Assert.DoesNotContain("UNTRUSTED_PROVENANCE", html);
        Assert.DoesNotContain("UNTRUSTED_DISPLAY", html);
        Assert.DoesNotContain("fetch(", html);
        Assert.DoesNotContain("XMLHttpRequest", html);
        Assert.DoesNotContain("<script src", html);
        Assert.DoesNotContain("<link ", html);
        Assert.All(Regex.Matches(html, @"https?://[^\s""<>]+").Cast<Match>(), m =>
            Assert.StartsWith("https://escapefromtarkov.fandom.com/", m.Value));
    }

    [Fact]
    public void A_source_value_change_counts_even_when_the_result_does_not_move()
    {
        using var f = new Fixture();
        var before = f.Fact("a", 1, 2);
        before.Run = 1;
        var after = f.Fact("a", 3, 2);
        f.Save([after], [before, after]);
        f.Manifest.PreviousFactsPath = Path.Combine(f.Root, "previous.jsonl");
        File.WriteAllText(f.Manifest.PreviousFactsPath, JsonSerializer.Serialize(before, QuestRunReader.Json));
        QuestRunReport.Write(f.Root, f.Manifest);
        var html = File.ReadAllText(f.Report);
        Assert.Contains("1 changed", html);
        var data = Data(html);
        var records = data["records"]!.AsArray();
        var a = records[data["previous"]![0]!.GetValue<int>()]!;
        var b = records[data["current"]![0]!.GetValue<int>()]!;
        Assert.True(JsonNode.DeepEquals(a["result"], b["result"]));
        Assert.False(JsonNode.DeepEquals(a["values"]!["tarkovDev"]!["value"], b["values"]!["tarkovDev"]!["value"]));
    }

    [Fact]
    public void Removed_facts_count_as_changes_without_becoming_current_facts()
    {
        using var f = new Fixture();
        var before = f.Fact("a", 1, 2);
        before.Run = 1;
        f.Save([], [before]);
        f.Manifest.PreviousFactsPath = Path.Combine(f.Root, "previous.jsonl");
        File.WriteAllText(f.Manifest.PreviousFactsPath, JsonSerializer.Serialize(before, QuestRunReader.Json));
        QuestRunReport.Write(f.Root, f.Manifest);
        var html = File.ReadAllText(f.Report);
        Assert.Contains("1 changed", html);
        Assert.Empty(Data(html)["current"]!.AsArray());
        Assert.Single(Data(html)["previous"]!.AsArray());
    }

    [Fact]
    public void Report_keeps_script_breaking_names_in_json_and_scales_without_repeating_fact_markup()
    {
        using var f = new Fixture();
        var facts = Enumerable.Range(0, 10000).Select(i => f.Fact("q" + i, 1, 2)).ToList();
        facts[0] = new QuestFact { Fact = "special", Quest = "special", QuestName = "</script><img src=x onerror=alert(1)>" };
        f.Save(facts, facts);
        QuestRunReport.Write(f.Root, f.Manifest);
        var html = File.ReadAllText(f.Report);
        Assert.Equal(10000, Data(html)["current"]!.AsArray().Count);
        Assert.DoesNotContain("</script><img", html);
        Assert.DoesNotContain("<td>Test q", html); // Lists are paginated by the inline script.
        Assert.True(new FileInfo(f.Report).Length < 20_000_000);
    }

    [Theory]
    [InlineData("tarkovDev", "tarkovDev", "1")]
    [InlineData("wiki", "wiki", "2")]
    [InlineData("7", "fixed", "7")]
    [InlineData("Test token; Test badge", "fixed", "Test token; Test badge")]
    [InlineData("skip", "skip", null)]
    public void Answer_appends_the_review_windows_exact_line_format(string input, string choice, string? value)
    {
        using var f = new Fixture();
        var fact = f.Fact("a", 1, 2);
        fact.Values.Wiki = fact.Values.Wiki! with { Display = "2" };
        f.Save([fact], [fact]);
        var at = new DateTimeOffset(2026, 1, 2, 3, 4, 5, TimeSpan.Zero);
        var path = Path.Combine(f.DataRoot, "wiki-check", "answers.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, "{\"answer\":\"skip\"}\n");
        var written = QuestRunAnswer.Append(f.DataRoot, fact.Fact, input, at);
        Assert.Equal(path, written);
        var lines = File.ReadAllLines(path);
        Assert.Equal(2, lines.Length);
        var o = JsonNode.Parse(lines[1])!;
        Assert.Equal(16, o.AsObject().Count);
        Assert.Equal(at.ToString("O"), o["answeredAt"]!.GetValue<string>());
        Assert.Equal("pve_tasks.json", o["tarkovDevFile"]!["name"]!.GetValue<string>());
        Assert.Equal(f.Manifest.StartedAt.ToString("O"), o["tarkovDevFile"]!["downloadedAt"]!.GetValue<string>());
        Assert.Null(o["tarkovDevFile"]!["etag"]);
        Assert.Equal(choice, o["answer"]!.GetValue<string>());
        Assert.Equal(value, o["value"]?.GetValue<string>());
        Assert.Equal("a", o["questId"]!.GetValue<string>());
        Assert.Equal(fact.FactIndex, o["factIndex"]!.GetValue<int>());
        Assert.Equal("Test a", o["questName"]!.GetValue<string>());
        Assert.Equal("min level", o["factKind"]!.GetValue<string>());
        Assert.Equal(101, o["wikiRevId"]!.GetValue<long>());
        Assert.Equal("Test Alpha", o["wikiTitle"]!.GetValue<string>());
        Assert.Equal("fingerprint-a", o["tarkovDevQuestFingerprint"]!.GetValue<string>());
        Assert.Equal("R3 wiki", o["settledBy"]!.GetValue<string>());
        Assert.Equal("1", o["tarkovDevValue"]!.GetValue<string>());
        Assert.Equal("2", o["wikiValue"]!.GetValue<string>());
        Assert.Null(o["group"]);
        Assert.Null(o["wikiRevTimestamp"]);
        Assert.False(o.AsObject().ContainsKey("fact"));
#if DEVTOOLS
        var parsed = ReviewAnswer.Parse(lines[1]);
        Assert.NotNull(parsed);
        var claim = new ReviewClaim("a", "Test a", "Test trader", "min level", fact.FactIndex, "1", "2", "different",
            "R3 wiki", "Test Alpha", 1, 101, null, o["tarkovDevFile"]!.DeepClone(), "fingerprint-a", [], null);
        Assert.Equal(JsonNode.Parse(ReviewAnswer.For(claim, choice, value, at).ToLine())!.ToJsonString(), o.ToJsonString());
        Assert.Equal(new FactKey("a", "min level", fact.FactIndex), parsed.Key);
#endif
        var manifest = new QuestRunManifest { Items = [new SourceItem("owner", "review answers", "", "", path, at, 2)] };
        var answers = QuestRunOwner.Read(manifest);
        QuestRunOwner.Apply(fact, answers, null, new Catalogue([], [], new Dictionary<string, string>()));
        if (choice == "skip")
            Assert.Null(fact.Values.Owner);
        else if (int.TryParse(value, out var number))
            Assert.Equal(number, fact.Values.Owner!.Value!.GetValue<int>());
        else
            Assert.NotNull(fact.Values.Owner);
    }

    [Fact]
    public async Task Offline_run_and_as_of_replay_both_write_the_report()
    {
        using var f = new Fixture();
        using var client = new HttpClient();
        var reader = new QuestRunReader(f.DataRoot, Path.Combine(f.DataRoot, "absent-cache"),
            new WikiApi(client, Path.Combine(f.DataRoot, "wiki-cache")),
            () => throw new InvalidOperationException("Offline must not refresh"),
            () => throw new InvalidOperationException("Offline must not read the game"), new Dictionary<string, string>());
        var first = await reader.RunAsync(offline: true);
        Assert.True(File.Exists(f.Report));
        var html = File.ReadAllText(f.Report);
        Assert.Contains("0 changed", html);
        Assert.Equal(0, first.Requests);
        File.Delete(f.Report);
        await reader.RunAsync(offline: true, asOf: first.Run);
        Assert.True(File.Exists(f.Report));
        Assert.Equal(first.Run, Data(File.ReadAllText(f.Report))["run"]!.GetValue<int>());
    }

    [Fact]
    public void Unknown_fact_and_unsupported_action_leave_answers_untouched()
    {
        using var f = new Fixture();
        var fact = f.Fact("a", 1, 2);
        f.Save([fact], [fact]);
        Assert.Throws<ArgumentException>(() => QuestRunAnswer.Append(f.DataRoot, "missing", "wiki"));
        Assert.Throws<ArgumentException>(() => QuestRunAnswer.Append(f.DataRoot, fact.Fact, "do-not-ship"));
        Assert.Throws<ArgumentException>(() => QuestRunAnswer.Append(f.DataRoot, fact.Fact, "undo"));
        Assert.False(File.Exists(Path.Combine(f.DataRoot, "wiki-check", "answers.jsonl")));
    }

    private static JsonNode Data(string html)
    {
        const string marker = "<script id=\"run-data\" type=\"application/json\">";
        var start = html.IndexOf(marker, StringComparison.Ordinal) + marker.Length;
        return JsonNode.Parse(html[start..html.IndexOf("</script>", start, StringComparison.Ordinal)])!;
    }

    private sealed class Fixture : IDisposable
    {
        public string DataRoot { get; } = Path.Combine(Path.GetTempPath(), "quest-report-" + Guid.NewGuid().ToString("N"));
        public string Root => Path.Combine(DataRoot, "quest-run");
        public string Report => Path.Combine(Root, "report", "index.html");
        public QuestRunManifest Manifest { get; } = new() { Run = 2, StartedAt = new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero) };

        public Fixture()
        {
            Directory.CreateDirectory(Root);
            foreach (var (source, key, revision, text) in new[]
            {
                ("wiki", "page:1", "101", "RAW_WIKI_BODY that must never appear in the report"),
                ("tarkov.dev", "pve/tasks", "dev-hash", "RAW_DEV_DESCRIPTION that must never appear in the report"),
                ("history", "db:test", "1:1", "{\"at\":\"2099-12-31T23:59:59Z\"}"),
            })
            {
                var path = Path.Combine(Root, source + ".json");
                File.WriteAllText(path, text);
                Manifest.Items.Add(new SourceItem(source, key, revision, "hash", path, Manifest.StartedAt, 2) { Title = "Test Alpha" });
            }
        }

        public QuestFact Fact(string id, int dev, int wiki) => QuestRunRules.Decide(new QuestFact
        {
            Fact = id + "|min level||pve", Quest = id, QuestName = "Test " + id, Trader = "Test trader",
            Modes = ["pve"], Kind = WikiCompare.MinLevel, FactIndex = 0, Run = 2, Since = 1,
            Values = new FactValues
            {
                TarkovDev = new FactSource(JsonValue.Create(dev), new JsonObject { ["file"] = "pve/tasks", ["fingerprint"] = "fingerprint-" + id })
                    { Display = dev.ToString() },
                Wiki = new FactSource(JsonValue.Create(wiki), new JsonObject { ["page"] = 1L, ["rev"] = 101L, ["raw"] = "UNTRUSTED_PROVENANCE" })
                    { Display = "UNTRUSTED_DISPLAY", Notes = ["RAW_WIKI_BODY"] },
            },
        });

        public void Save(IReadOnlyList<QuestFact> facts, IReadOnlyList<QuestFact> decisions)
        {
            Manifest.FactsPath = Path.Combine(Root, "facts.jsonl");
            File.WriteAllLines(Manifest.FactsPath, facts.Select(x => JsonSerializer.Serialize(x, QuestRunReader.Json)));
            File.WriteAllLines(Path.Combine(Root, "decisions.jsonl"), decisions.Select(x => JsonSerializer.Serialize(x, QuestRunReader.Json)));
            File.WriteAllText(Path.Combine(Root, "sources.jsonl"), "");
            var run = Path.Combine(Root, "runs", "2");
            Directory.CreateDirectory(run);
            File.WriteAllText(Path.Combine(run, "manifest.json"), JsonSerializer.Serialize(Manifest, QuestRunReader.Json));
        }

        public void Dispose() => Directory.Delete(DataRoot, true);
    }
}
