using System.IO.Compression;
using System.Net;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;
using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.Data.Sqlite;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Data.Http;

namespace Shturmap.Data.Tests;

// Only invented quests, pages, revisions and observations. No installed game or personal database is read.
public sealed class QuestRunTests
{
    [Fact]
    public async Task First_run_records_every_item_and_an_unchanged_run_requests_no_page()
    {
        using var f = new Fixture();
        var first = await f.Run();
        Assert.Equal(15, first.Items.Count(i => i.Source == "tarkov.dev" && !i.Key.Contains("task:")));
        Assert.Equal(4, first.Items.Count(i => i.Key.Contains("task:")));
        Assert.Equal(5, first.Items.Count(i => i.Source == "wiki"));
        Assert.Equal(2, first.Items.Count(i => i.Source == "history"));
        Assert.Single(first.Items, i => i.Source == "game");
        Assert.Equal(first.Items.Count, f.Lines().Count);
        Assert.Equal(1, f.Wiki.PageRequests);
        Assert.Equal(1, f.Wiki.IndexRequests);
        Assert.Equal(1, f.Wiki.CategoryRequests);
        Assert.Equal(1, f.Wiki.StoryRequests);
        foreach (var file in QuestRunFiles.All)
        {
            var item = first.Items.Single(i => i.Source == "tarkov.dev" && i.Key == file.Key);
            using var gzip = new GZipStream(File.OpenRead(item.Path), CompressionMode.Decompress);
            using var reader = new StreamReader(gzip);
            var body = await reader.ReadToEndAsync();
            Assert.Equal(File.ReadAllText(Path.Combine(f.DataCache, file.CacheName)), body);
            Assert.Equal(QuestRunReader.Hash(body), item.Hash);
        }
        var count = f.Lines().Count;
        var second = await f.Run();
        Assert.Equal(count, f.Lines().Count);
        Assert.Equal(1, f.Wiki.PageRequests);
        Assert.Equal(first.Items.Count, second.Items.Count);
        Assert.Equal(0, second.Changed);
        Assert.False(File.Exists(Path.Combine(f.Root, "quest-run", "runs", "2", "history.jsonl")));
        Assert.All(second.Items, item => Assert.True(File.Exists(item.Path)));
    }

    [Fact]
    public async Task The_story_templates_are_a_source_and_their_chapters_reach_the_draft()
    {
        using var f = new Fixture();
        var path = Path.Combine(f.Root, "cache", "spt", "quests.json");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, QuestRunStoryTests.Templates());
        var hash = QuestRunSpt.Hash(File.ReadAllBytes(path));
        var asked = new List<bool>();
        f.ReadSpt = offline =>
        {
            asked.Add(offline);
            return Task.FromResult(new SptFile(path, "0123456789abcdef", hash, new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero), 0, "spt: invented"));
        };
        var first = await f.Run();
        var item = Assert.Single(first.Items, i => i.Source == "spt");
        Assert.Equal((QuestRunSpt.Key, "0123456789abcdef", hash), (item.Key, item.Revision, item.Hash));
        Assert.Single(f.Lines(), l => l.Source == "spt");
        Assert.Equal(2, first.Counts["story chapters"]);
        var draft = QuestCorrections.Parse(File.ReadAllText(Path.Combine(f.Root, "quest-run", "runs", "1", "corrections.draft.json")));
        Assert.Equal(5, draft.Quests.Count);
        Assert.Contains(File.ReadAllLines(Path.Combine(f.Root, "quest-run", "facts.jsonl")), l => l.Contains("\"kind\":\"story objective\"", StringComparison.Ordinal));
        // The judgement queue is written each run, and the answers are a source the manifest keeps.
        Assert.True(File.Exists(QuestRunJudge.PendingPath(Path.Combine(f.Root, "quest-run"))));
        Assert.True(File.Exists(QuestRunJudge.KnownPath(Path.Combine(f.Root, "quest-run"))));
        Assert.Single(first.Items, i => i.Source == "judgements" && i.Key == "answers");
        var second = await f.Run(offline: true);
        Assert.Equal(0, second.Changed);
        Assert.Single(f.Lines(), l => l.Source == "spt");
        Assert.Equal([false, true], asked);
    }

    [Fact]
    public async Task A_new_wiki_revision_fetches_only_that_page_and_names_the_previous_revision()
    {
        using var f = new Fixture();
        await f.Run();
        f.Wiki.Revision = 102;
        var count = f.Lines().Count;
        await f.Run();
        var change = Assert.Single(f.Lines().Skip(count));
        Assert.Equal("page:1", change.Key);
        Assert.Equal("101", change.Previous);
        Assert.Equal("102", change.Revision);
        Assert.Equal("101", change.Parent);
        Assert.Equal(["101|201|301", "102"], f.Wiki.RequestedPages);
    }

    [Fact]
    public async Task A_changed_tasks_file_logs_only_the_quest_whose_fingerprint_moved()
    {
        using var f = new Fixture();
        await f.Run();
        var count = f.Lines().Count;
        var path = Path.Combine(f.DataCache, "pve_tasks.json");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["data"]!["tasks"]!["quest-a"]!["minPlayerLevel"] = 8;
        File.WriteAllText(path, json.ToJsonString());
        await f.Run();
        var changes = f.Lines().Skip(count).ToList();
        Assert.Equal(["pve/task:quest-a", "pve/tasks"], changes.Select(i => i.Key).Order(StringComparer.Ordinal));
        Assert.All(changes, c => Assert.NotNull(c.Previous));
        Assert.Equal(2, Directory.GetFiles(Path.Combine(f.Root, "quest-run", "tarkov-dev"), "pve_tasks.*.json.gz").Length);
    }

    [Fact]
    public async Task History_hash_skips_unchanged_log_rows_and_ignores_other_sources()
    {
        using var f = new Fixture();
        await f.Run();
        var count = f.Lines().Count;
        f.AddObservation("dev", 2, "quest-b", "Active", "Screen");
        await f.Run();
        Assert.Equal(count, f.Lines().Count);
        f.AddObservation("dev", 3, "quest-b", "Active", "Log");
        var run = await f.Run();
        var changed = Assert.Single(f.Lines().Skip(count));
        Assert.Equal("db:dev", changed.Key);
        Assert.Equal(2, changed.Count);
        Assert.NotNull(changed.Previous);
        var rows = File.ReadAllLines(Path.Combine(f.Root, "quest-run", "runs", "3", "history.jsonl"));
        Assert.Equal(2, rows.Length);
        Assert.All(rows, row => Assert.Equal("dev", JsonNode.Parse(row)!["database"]!.GetValue<string>()));
        Assert.Equal(1, run.Items.Single(i => i.Key == "db:release").Run);
    }

    [Fact]
    public async Task Offline_makes_no_request_and_reports_sources_it_could_not_refresh()
    {
        using var f = new Fixture();
        await f.Run();
        var requests = f.Wiki.Total;
        var refreshes = f.Refreshes;
        var zones = f.ZoneReads;
        var run = await f.Run(offline: true);
        Assert.Equal(requests, f.Wiki.Total);
        Assert.Equal(refreshes, f.Refreshes);
        Assert.Equal(zones, f.ZoneReads);
        Assert.Equal(0, run.Requests);
        Assert.Equal(0, run.Changed);
        Assert.Contains(run.Notes, n => n.Contains("wiki index not refreshed"));
        Assert.Contains(run.Notes, n => n.Contains("tarkov.dev not refreshed"));
    }

    [Fact]
    public async Task Offline_without_a_cache_lists_missing_files_and_never_asks_the_network()
    {
        using var f = new Fixture();
        Directory.Delete(f.DataCache, true);
        var run = await f.Run(offline: true);
        Assert.Equal(0, f.Wiki.Total);
        Assert.Equal(0, f.Refreshes);
        Assert.Contains(run.Notes, n => n.Contains("pve/tasks: not cached"));
        Assert.Contains(run.Notes, n => n.Contains("no cached wiki index"));
    }

    [Fact]
    public async Task The_repository_guard_runs_before_any_source_is_read()
    {
        using var f = new Fixture();
        File.WriteAllText(Path.Combine(f.Root, "Shturmap.slnx"), "");
        await Assert.ThrowsAsync<InvalidOperationException>(() => f.Run());
        Assert.Equal(0, f.Refreshes);
        Assert.Equal(0, f.Wiki.Total);
    }

    [Fact]
    public async Task The_existing_loader_and_cache_fetch_all_files_once_and_revalidate_with_ETags()
    {
        using var f = new Fixture();
        using var handler = new FakeData(f.DataCache);
        using var client = CachedHttp.CreateClient(handler);
        var loader = new GameDataLoader(new CachedHttp(client, f.DataCache));
        f.RefreshData = async () =>
        {
            var start = handler.Requests;
            await loader.LoadAsync(GameMode.Pve, "en");
            await loader.LoadAsync(GameMode.Pvp, "en");
            return handler.Requests - start;
        };
        var first = await f.Run();
        // Seven files per mode, the map definitions and Shturmap's corrections file.
        Assert.Equal(16, first.DataRequests);
        var second = await f.Run();
        Assert.Equal(0, second.DataRequests);
        var metaPath = Path.Combine(f.DataCache, "pve_tasks.json.meta.json");
        var meta = JsonNode.Parse(File.ReadAllText(metaPath))!;
        meta["FetchedAt"] = DateTimeOffset.UtcNow.AddHours(-2);
        File.WriteAllText(metaPath, meta.ToJsonString());
        var third = await f.Run();
        Assert.Equal(1, third.DataRequests);
        Assert.Equal(1, handler.ConditionalRequests);
        Assert.Equal(0, third.Changed);
        Assert.Equal("\"invented\"", third.Items.Single(i => i.Key == "pve/tasks").ETag);
    }

    [Fact]
    public async Task A_new_zone_comparison_time_does_not_change_the_game_source()
    {
        using var f = new Fixture();
        await f.Run();
        var path = Path.Combine(f.Root, "zones", "manifest.json");
        var json = JsonNode.Parse(File.ReadAllText(path))!;
        json["comparedAt"] = "2026-01-02T00:00:00Z";
        json["reused"] = true;
        File.WriteAllText(path, json.ToJsonString());
        var count = f.Lines().Count;
        var run = await f.Run();
        Assert.Equal(count, f.Lines().Count);
        Assert.Equal(1, run.Items.Single(i => i.Source == "game").Run);
        json["gameVersion"] = "test-update";
        File.WriteAllText(path, json.ToJsonString());
        await f.Run();
        Assert.Equal("game", Assert.Single(f.Lines().Skip(count)).Source);
    }

    [Fact]
    public async Task Corrections_use_all_current_facts_when_a_run_appends_no_decisions()
    {
        using var f = new Fixture();
        foreach (var mode in new[] { "pve", "regular" })
        {
            var path = Path.Combine(f.DataCache, mode + "_tasks.json");
            File.WriteAllText(path, File.ReadAllText(path).Replace("quest-a", QuestCorrectionsTests.Quest)
                .Replace("quest-b", QuestCorrectionsTests.Previous));
        }
        f.Wiki.ContentA = "{{Infobox quest\n|previous =\n}}\n==Requirements==\n* Must be level 7\n==Objectives==\n* Test\n";
        var first = await f.Run();
        Assert.True(first.Finished);
        var run1 = Path.Combine(f.Root, "quest-run", "runs", "1");
        var initial = QuestCorrections.Parse(File.ReadAllText(Path.Combine(run1, "corrections.draft.json")));
        Assert.Equal(7, Assert.Single(initial.Facts)["value"]!.GetValue<int>());
        Assert.True(File.Exists(Path.Combine(run1, "corrections.diff.txt")));
        var decisions = File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "decisions.jsonl"));
        var second = await f.Run();
        Assert.Equal(0, second.FactsChanged);
        Assert.Equal(decisions, File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "decisions.jsonl")));
        var next = QuestCorrections.Parse(File.ReadAllText(Path.Combine(f.Root, "quest-run", "runs", "2", "corrections.draft.json")));
        Assert.Equal(2, next.Run);
        Assert.Equal(initial.Facts.Select(e => e.ToJsonString()), next.Facts.Select(e => e.ToJsonString()));
        var destination = Path.Combine(f.Root, "published.json");
        Assert.Equal(1, QuestRunCorrections.Publish(f.Root, destination).Added);
        Assert.Equal(2, QuestCorrections.Parse(File.ReadAllText(destination)).Run);
        await f.Run(offline: true, asOf: 1);
        QuestRunCorrections.Publish(f.Root, destination);
        Assert.Equal(2, QuestCorrections.Parse(File.ReadAllText(destination)).Run);
    }

    [Fact]
    public async Task Unchanged_facts_are_carried_without_appending_a_decision()
    {
        using var f = new Fixture();
        var first = await f.Run();
        var facts = File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "facts.jsonl"));
        var decisions = File.ReadAllLines(Path.Combine(f.Root, "quest-run", "decisions.jsonl")).Length;
        Assert.True(decisions > 0);
        var second = await f.Run();
        Assert.Equal(0, second.FactsExtracted);
        Assert.Equal(first.FactsExtracted, second.FactsCarried);
        Assert.Equal(facts, File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "facts.jsonl")));
        Assert.Equal(decisions, File.ReadAllLines(Path.Combine(f.Root, "quest-run", "decisions.jsonl")).Length);
    }

    [Fact]
    public async Task One_changed_source_value_appends_exactly_one_decision_with_the_objective_or_fact_key()
    {
        using var f = new Fixture();
        await f.Run();
        var path = Path.Combine(f.Root, "quest-run", "decisions.jsonl");
        var count = File.ReadAllLines(path).Length;
        var tasks = Path.Combine(f.DataCache, "pve_tasks.json");
        var body = JsonNode.Parse(File.ReadAllText(tasks))!;
        body["data"]!["tasks"]!["quest-a"]!["minPlayerLevel"] = 8;
        File.WriteAllText(tasks, body.ToJsonString());
        await f.Run();
        var change = JsonSerializer.Deserialize<QuestFact>(Assert.Single(File.ReadAllLines(path).Skip(count)), QuestRunReader.Json)!;
        Assert.Equal(WikiCompare.MinLevel, change.Kind);
        Assert.Equal(8, change.Result.Value!.GetValue<int>());
        Assert.Equal(1, change.Since);
        Assert.Equal(1, change.Previous!.Run);
    }

    [Fact]
    public async Task A_new_revision_with_the_same_facts_does_not_append_decisions()
    {
        using var f = new Fixture();
        await f.Run();
        var path = Path.Combine(f.Root, "quest-run", "decisions.jsonl");
        var before = File.ReadAllBytes(path);
        f.Wiki.Revision = 102;
        await f.Run();
        Assert.Equal(before, File.ReadAllBytes(path));
    }

    [Fact]
    public async Task As_of_reextracts_byte_identical_facts_without_reading_live_inputs_or_appending_logs()
    {
        using var f = new Fixture();
        var first = await f.Run();
        var original = File.ReadAllBytes(first.FactsPath!);
        var bodyPath = Path.Combine(f.DataCache, "pve_tasks.json");
        var body = JsonNode.Parse(File.ReadAllText(bodyPath))!;
        body["data"]!["tasks"]!["quest-a"]!["minPlayerLevel"] = 8;
        File.WriteAllText(bodyPath, body.ToJsonString());
        await f.Run();
        var second = File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "facts.jsonl"));
        var decisions = File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "decisions.jsonl"));
        var sources = File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "sources.jsonl"));
        Directory.Delete(f.DataCache, true);
        Directory.Delete(Path.Combine(f.Root, "zones"), true);
        foreach (var database in Directory.GetFiles(f.Root, "*.db"))
            File.Delete(database);
        var requests = f.Wiki.Total;
        var refreshes = f.Refreshes;
        var zones = f.ZoneReads;
        await f.Run(offline: true, asOf: 1);
        Assert.Equal(original, File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "facts.jsonl")));
        await f.Run(offline: true, asOf: 2);
        Assert.Equal(second, File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "facts.jsonl")));
        Assert.Equal(decisions, File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "decisions.jsonl")));
        Assert.Equal(sources, File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "sources.jsonl")));
        Assert.Equal(requests, f.Wiki.Total);
        Assert.Equal(refreshes, f.Refreshes);
        Assert.Equal(zones, f.ZoneReads);
        Assert.Equal(2, Directory.GetDirectories(Path.Combine(f.Root, "quest-run", "runs")).Length);
    }

    [Fact]
    public async Task Parser_or_rules_changes_recompute_cached_sources_without_requests()
    {
        using var f = new Fixture();
        var first = await f.Run();
        var path = Path.Combine(f.Root, "quest-run", "runs", "1", "manifest.json");
        var manifest = JsonNode.Parse(File.ReadAllText(path))!;
        manifest["parserVersion"] = QuestRunFacts.ParserVersion - 1;
        manifest["rulesVersion"] = QuestRunRules.RulesVersion - 1;
        File.WriteAllText(path, manifest.ToJsonString());
        var requests = f.Wiki.Total;
        var refreshes = f.Refreshes;
        var zones = f.ZoneReads;
        var run = await f.Run();
        Assert.Equal(0, run.Requests);
        Assert.Equal(requests, f.Wiki.Total);
        Assert.Equal(refreshes, f.Refreshes);
        Assert.Equal(zones, f.ZoneReads);
        Assert.Equal(first.FactCounts.Keys, run.FactCounts.Keys);
        Assert.True(run.FactsExtracted > 0);
    }

    [Fact]
    public async Task History_verdicts_and_summed_track_record_are_saved_in_the_manifest()
    {
        using var f = new Fixture();
        f.Wiki.ContentA = "{{Infobox quest\n|previous = [[Test B]]\n}}\n==Objectives==\n* Test\n";
        f.AddObservation("dev", 2, "quest-b", "Completed", "Log", "2026-01-02T00:00:00Z");
        var first = await f.Run();
        Assert.Equal(1, first.TrackRecord[WikiCompare.UnlockedBy].HistoryTarkovDev);
        Assert.Equal(0, first.TrackRecord[WikiCompare.UnlockedBy].HistoryWiki);
        var second = await f.Run();
        Assert.Equal(1, second.TrackRecord[WikiCompare.UnlockedBy].HistoryTarkovDev);
        Assert.Equal(2, second.TrackRecordTotal[WikiCompare.UnlockedBy].HistoryTarkovDev);
        Assert.Contains("summed wiki 0, tarkov.dev 2", File.ReadAllText(Path.Combine(f.Root, "quest-run", "summary.txt")));
    }

    [Fact]
    public async Task Standing_owner_answers_are_snapshotted_and_replayed()
    {
        using var f = new Fixture();
        var first = await f.Run();
        var fact = QuestRunFacts.ReadFacts(first.FactsPath).Single(f => f.Quest == "quest-a" && f.Kind == WikiCompare.MinLevel && f.Modes.Contains("pve"));
        File.WriteAllText(Path.Combine(f.Root, "quest-run", "answers.jsonl"), new JsonObject
        {
            ["fact"] = fact.Fact, ["value"] = 12, ["pinned"] = true,
        }.ToJsonString() + "\n");
        var second = await f.Run();
        var decided = QuestRunFacts.ReadFacts(second.FactsPath).Single(f => f.Fact == fact.Fact);
        Assert.Equal("R0 owner", decided.Rule);
        Assert.Equal(12, decided.Result.Value!.GetValue<int>());
        File.Delete(Path.Combine(f.Root, "quest-run", "answers.jsonl"));
        await f.Run(offline: true, asOf: 2);
        Assert.Equal(File.ReadAllBytes(second.FactsPath!), File.ReadAllBytes(Path.Combine(f.Root, "quest-run", "facts.jsonl")));
    }

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), $"quest-run-{Guid.NewGuid():N}");
        public string DataCache => Path.Combine(Root, "cache", "tarkov-dev");
        public FakeWiki Wiki { get; } = new();
        public int Refreshes { get; private set; }
        public Func<Task<int>>? RefreshData { get; set; }
        public Func<bool, Task<SptFile>>? ReadSpt { get; set; }
        public int ZoneReads { get; private set; }
        private readonly HttpClient _client;
        private readonly WikiApi _wiki;
        private readonly Dictionary<string, string> _databases;

        public Fixture()
        {
            Directory.CreateDirectory(DataCache);
            foreach (var file in QuestRunFiles.All)
            {
                var body = file.Key.EndsWith("/tasks", StringComparison.Ordinal)
                    ? """{"data":{"tasks":{"quest-a":{"id":"quest-a","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_A","minPlayerLevel":1},"quest-b":{"id":"quest-b","wikiLink":"https://escapefromtarkov.fandom.com/wiki/Test_B","minPlayerLevel":2}}}}"""
                    : file.Key == "maps" ? "[]" : "{}";
                File.WriteAllText(Path.Combine(DataCache, file.CacheName), body);
            }
            var zones = Path.Combine(Root, "zones");
            Directory.CreateDirectory(zones);
            File.WriteAllText(Path.Combine(zones, "manifest.json"), """{"reader":1,"gameVersion":"test","unityVersion":"test-unity","files":[],"reused":false}""");
            File.WriteAllText(Path.Combine(zones, "zones.jsonl"), "{\"id\":\"invented-zone\"}\n");
            _databases = new Dictionary<string, string> { ["release"] = Path.Combine(Root, "release.db"), ["dev"] = Path.Combine(Root, "dev.db") };
            foreach (var (name, path) in _databases)
            {
                using var db = new SqliteConnection($"Data Source={path};Pooling=False");
                db.Open();
                using var cmd = db.CreateCommand();
                cmd.CommandText = "CREATE TABLE observations (id INTEGER PRIMARY KEY, mode TEXT, quest_id TEXT, state TEXT, source TEXT, observed_at TEXT)";
                cmd.ExecuteNonQuery();
                AddObservation(name, 1, "quest-a", "Active", "Log");
            }
            _client = WikiApi.CreateClient(CachedHttp.UserAgent, Wiki);
            _wiki = new WikiApi(_client, Path.Combine(Root, "cache", "wiki"));
        }

        public Task<QuestRunManifest> Run(bool offline = false, int? asOf = null) => new QuestRunReader(Root, DataCache, _wiki,
            () => { Refreshes++; return RefreshData?.Invoke() ?? Task.FromResult(0); },
            () => { ZoneReads++; return new ZoneReading(Path.Combine(Root, "zones", "manifest.json"), "zones reused"); },
            _databases, readSpt: ReadSpt).RunAsync(offline, asOf);

        public List<SourceItem> Lines() => File.ReadAllLines(Path.Combine(Root, "quest-run", "sources.jsonl"))
            .Select(l => JsonSerializer.Deserialize<SourceItem>(l, QuestRunReader.Json)!).ToList();

        public void AddObservation(string database, int id, string quest, string state, string source, string at = "2026-01-01T00:00:00Z")
        {
            using var db = new SqliteConnection($"Data Source={_databases[database]};Pooling=False");
            db.Open();
            using var cmd = db.CreateCommand();
            cmd.CommandText = "INSERT INTO observations VALUES ($id, 'Pve', $quest, $state, $source, $at)";
            cmd.Parameters.AddWithValue("$id", id);
            cmd.Parameters.AddWithValue("$quest", quest);
            cmd.Parameters.AddWithValue("$state", state);
            cmd.Parameters.AddWithValue("$source", source);
            cmd.Parameters.AddWithValue("$at", at);
            cmd.ExecuteNonQuery();
        }

        public void Dispose()
        {
            _client.Dispose();
            Directory.Delete(Root, true);
        }
    }

    private sealed class FakeData(string cache) : HttpMessageHandler
    {
        private int _requests;
        public int Requests => _requests;
        public int ConditionalRequests { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref _requests);
            if (request.Headers.IfNoneMatch.Count > 0)
            {
                ConditionalRequests++;
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotModified));
            }
            var key = request.RequestUri!.Host == "raw.githubusercontent.com" ? "tarkov-dev_maps.json"
                : request.RequestUri.AbsolutePath.TrimStart('/').Replace('/', '_') + ".json";
            var response = new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(File.ReadAllText(Path.Combine(cache, key))) };
            response.Headers.ETag = new System.Net.Http.Headers.EntityTagHeaderValue("\"invented\"");
            return Task.FromResult(response);
        }
    }

    private sealed class FakeWiki : HttpMessageHandler
    {
        public int Revision { get; set; } = 101;
        public string? ContentA { get; set; }
        public int PageRequests { get; private set; }
        public int IndexRequests { get; private set; }
        public int CategoryRequests { get; private set; }
        public int StoryRequests { get; private set; }
        public int Total => PageRequests + IndexRequests + CategoryRequests + StoryRequests;
        public List<string> RequestedPages { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var form = (await request.Content!.ReadAsStringAsync(ct)).Split('&').Select(p => p.Split('=', 2))
                .ToDictionary(p => Uri.UnescapeDataString(p[0]), p => Uri.UnescapeDataString(p[1].Replace('+', ' ')));
            string body;
            if (form.TryGetValue("cmtitle", out var category))
            {
                if (category == WikiMissing.StoryCategory)
                {
                    StoryRequests++;
                    body = """{"query":{"categorymembers":[]}}""";
                }
                else
                {
                    CategoryRequests++;
                    body = """{"query":{"categorymembers":[{"pageid":1,"ns":0,"title":"Test A"},{"pageid":2,"ns":0,"title":"Test B"},{"pageid":3,"ns":0,"title":"Test Extra"}]}}""";
                }
            }
            else if (form.TryGetValue("revids", out var ids))
            {
                PageRequests++;
                RequestedPages.Add(ids);
                body = new JsonObject { ["query"] = new JsonObject { ["pages"] = new JsonArray([.. ids.Split('|').Select(id => (JsonNode)Page(int.Parse(id), content: true))]) } }.ToJsonString();
            }
            else
            {
                IndexRequests++;
                body = new JsonObject { ["query"] = new JsonObject { ["pages"] = new JsonArray(Page(Revision, false), Page(201, false), Page(301, false)) } }.ToJsonString();
            }
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }

        private JsonObject Page(int revision, bool content)
        {
            var r = new JsonObject { ["revid"] = revision, ["parentid"] = revision - 1, ["timestamp"] = "2026-01-01T00:00:00Z" };
            if (content)
                r["slots"] = new JsonObject { ["main"] = new JsonObject { ["content"] = revision < 200 && ContentA is not null ? ContentA : $"Invented source {revision}" } };
            return new JsonObject { ["pageid"] = revision < 200 ? 1 : revision < 300 ? 2 : 3, ["title"] = revision < 200 ? "Test A" : revision < 300 ? "Test B" : "Test Extra", ["revisions"] = new JsonArray(r) };
        }
    }
}
