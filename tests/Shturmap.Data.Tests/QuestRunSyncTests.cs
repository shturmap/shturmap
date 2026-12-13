using System.Text.Json;
using Shturmap.Cli.QuestRun;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.Progress;

namespace Shturmap.Data.Tests;

// Hand-written logs and invented quest ids only; never discover an installed game.
public sealed class QuestRunSyncTests
{
    private const string Alpha = "aaaaaaaaaaaaaaaaaaaaaaaa";
    private const string Beta = "bbbbbbbbbbbbbbbbbbbbbbbb";
    private const string Prestige = "cccccccccccccccccccccccc";

    [Fact]
    public void Agreeing_states_have_no_difference()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        f.Store(Alpha, QuestState.Completed);
        var result = f.Run();
        Assert.Empty(f.Differences(result));
        Assert.Equal(1, result.Compared);
        Assert.Equal(1, result.Agreed);
    }

    [Fact]
    public void Later_sessions_are_not_compared_until_each_database_has_read_them()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 10));
        f.Session(2, (Alpha, 12), (Beta, 10));
        f.Session(3, (Alpha, 10));
        f.Store(Alpha, QuestState.Active);
        var currentPath = Path.Combine(f.Root, "current.db");
        using (var current = new ProgressStore(currentPath))
            current.Add([
                new QuestObservation(GameMode.Pve, Alpha, QuestState.Completed, ObservationSource.Log,
                    new DateTime(2026, 1, 1, 12, 1, 0), "test-completed"),
                new QuestObservation(GameMode.Pve, Alpha, QuestState.Active, ObservationSource.Log,
                    new DateTime(2026, 1, 1, 13, 1, 0), "test-restarted"),
                new QuestObservation(GameMode.Pve, Beta, QuestState.Active, ObservationSource.Log,
                    new DateTime(2026, 1, 1, 12, 1, 0), "test-beta"),
            ]);
        f.Databases["current"] = currentPath;
        var result = f.Run();
        Assert.Equal(0, result.StoredDifferences);
        Assert.Empty(f.Differences(result).Where(r => r.Database == "test"));
        Assert.Equal("current", Assert.Single(result.Resets).Database);
        Assert.Equal("test: not updated since session 1; 2 later sessions not compared", Assert.Single(result.Notes));
        var summary = new System.Text.StringBuilder();
        QuestRunSync.Summary(summary, result);
        Assert.Contains(result.Notes[0], summary.ToString());
        f.Current.FactsPath = Path.Combine(f.Root, "facts.jsonl");
        File.WriteAllText(f.Current.FactsPath, "");
        QuestRunReport.Write(f.Root, f.Current);
        var report = File.ReadAllText(Path.Combine(f.Root, "report", "index.html"));
        Assert.Contains(result.Notes[0], report);
        Assert.Contains("1 sync notes", report);
        var reused = f.Run();
        Assert.True(reused.Reused);
        Assert.Equal(result.Notes, reused.Notes);
        f.Store(Alpha, QuestState.Completed, 2);
        f.Store(Alpha, QuestState.Active, 3);
        f.Store(Beta, QuestState.Active, 2);
        var updated = f.Run();
        Assert.Empty(updated.Notes);
        Assert.Equal(0, updated.StoredDifferences);
        Assert.Equal(0, updated.SessionsRead);
    }

    [Fact]
    public void A_database_without_log_observations_has_no_sessions_to_compare()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        var result = f.Run();
        Assert.Equal(0, result.Compared);
        Assert.Empty(f.Differences(result));
        Assert.Equal("test: not updated since session 0; 1 later sessions not compared", Assert.Single(result.Notes));
    }

    [Fact]
    public void Logs_only_database_only_and_contradictory_states_are_distinguished()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12), (Beta, 10));
        f.Store(Alpha, QuestState.Active);
        f.Store(Prestige, QuestState.Completed);
        var result = f.Run();
        var rows = f.Differences(result);
        Assert.Contains(rows, r => r.Quest == Alpha && r.Kind == "state differs" && r.StoredState == "Active" && r.LogState == "Completed");
        Assert.Contains(rows, r => r.Quest == Beta && r.Kind == "only in logs");
        Assert.Contains(rows, r => r.Quest == Prestige && r.Kind == "only in database");
        Assert.All(rows, r => Assert.Equal("stored", r.Check));
        Assert.Equal(3, result.StoredDifferences);
    }

    [Fact]
    public void Reset_reports_latest_cycle_drift_separately_from_storage_drift()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12), (Beta, 12));
        f.Session(2, (Alpha, 10));
        f.Store(Alpha, QuestState.Active, 2);
        f.Store(Beta, QuestState.Completed);
        var result = f.Run();
        Assert.Equal(0, result.StoredDifferences);
        var reset = Assert.Single(result.Resets);
        Assert.Equal(2, reset.SessionOrder);
        Assert.Equal(Alpha, reset.Quest);
        Assert.Equal(1, reset.StoredCompletionsBefore);
        Assert.Equal(1, result.ResetDifferences);
        var row = Assert.Single(f.Differences(result));
        Assert.Equal("reset", row.Check);
        Assert.Equal(Beta, row.Quest);
        Assert.Equal("Completed", row.StoredState);
        Assert.Equal("NotStarted", row.LogState);
        Assert.Equal(reset.Order, row.ResetOrder);
    }

    [Fact]
    public void Prestige_completion_closes_the_cycle_before_the_next_equal_time_event()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        f.Session(2, (Prestige, 12), (Beta, 10));
        f.Store(Alpha, QuestState.Completed);
        f.Store(Prestige, QuestState.Completed, 2);
        f.Store(Beta, QuestState.Active, 2);
        f.Quests[2] = f.Quests[2] with { Requirements = [new QuestRequirement(Alpha, ["complete"])] };
        var result = f.Run();
        Assert.Equal("Prestige completed", Assert.Single(result.Resets).Kind);
        Assert.Equal(0, result.StoredDifferences);
        Assert.Contains(f.Differences(result), r => r.Check == "reset" && r.Quest == Alpha);
        Assert.DoesNotContain(f.Differences(result), r => r.Check == "reset" && r.Quest == Beta);
    }

    [Fact]
    public void Unchanged_files_and_rows_reuse_results_without_parsing()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        f.Store(Alpha, QuestState.Active);
        var first = f.Run();
        var bytes = File.ReadAllBytes(first.Path);
        var second = f.Run();
        Assert.Equal(1, f.SessionReads);
        Assert.True(second.Reused);
        Assert.Equal(bytes, File.ReadAllBytes(second.Path));
        f.Store(Alpha, QuestState.Completed);
        var third = f.Run();
        Assert.False(third.Reused);
        Assert.Equal(1, f.SessionReads);
        Assert.Empty(f.Differences(third));
        f.Session(1, (Alpha, 10), (Beta, 12));
        var fourth = f.Run();
        Assert.Equal(2, f.SessionReads);
        Assert.Contains(f.Differences(fourth), r => r.Quest == Alpha && r.Kind == "state differs");
    }

    [Fact]
    public void Sync_output_and_report_contain_no_player_time_or_profile_id()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12), (Beta, 10));
        f.Store(Beta, QuestState.Active);
        var result = f.Run();
        var text = File.ReadAllText(result.Path);
        Assert.Contains("Test Alpha", text);
        Assert.DoesNotContain("2026-01-01", text);
        Assert.DoesNotContain("11:01", text);
        Assert.DoesNotContain("dddddddddddddddddddddddd", text);
        Assert.DoesNotContain("profile", text, StringComparison.OrdinalIgnoreCase);
        using (var row = JsonDocument.Parse(File.ReadLines(result.Path).Single()))
        {
            Assert.Equal(JsonValueKind.Null, row.RootElement.GetProperty("storedState").ValueKind);
            Assert.Equal("Completed", row.RootElement.GetProperty("logState").GetString());
        }
        f.Current.FactsPath = Path.Combine(f.Root, "facts.jsonl");
        File.WriteAllText(f.Current.FactsPath, "");
        QuestRunReport.Write(f.Root, f.Current);
        var report = File.ReadAllText(Path.Combine(f.Root, "report", "index.html"));
        Assert.Contains("stored-state differences", report);
        Assert.Contains("reset drift", report);
        Assert.DoesNotContain("dddddddddddddddddddddddd", report);
        Assert.DoesNotContain("11:01", report);
    }

    [Fact]
    public void Missing_logs_are_skipped_instead_of_reporting_database_only_quests()
    {
        using var f = new Fixture();
        f.Store(Alpha, QuestState.Completed);
        var result = f.Run();
        Assert.False(result.Available);
        Assert.Empty(f.Differences(result));
        Assert.Contains(result.Notes, n => n.Contains("no log folder"));
    }

    [Fact]
    public void Mode_fallback_and_strict_prerequisite_inference_match_the_app()
    {
        using var f = new Fixture();
        f.Session(1, (Beta, 10));
        f.Store(Beta, QuestState.Active);
        f.Quests[1] = f.Quests[1] with { Requirements = [new QuestRequirement(Alpha, ["complete"])] };
        var result = f.Run();
        Assert.Equal(2, result.Compared);
        Assert.Equal(2, result.Agreed);
        Assert.Empty(f.Differences(result));
    }

    [Fact]
    public void Each_completed_then_started_transition_is_reported_with_its_session_order()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12), (Beta, 12));
        f.Session(2, (Alpha, 10), (Beta, 10));
        f.Store(Alpha, QuestState.Active, 2);
        f.Store(Beta, QuestState.Active, 2);
        var result = f.Run();
        Assert.Equal(2, result.ResetEvents);
        Assert.All(result.Resets, r => Assert.Equal(2, r.SessionOrder));
        Assert.Contains(result.Resets, r => r.Quest == Alpha);
        Assert.Contains(result.Resets, r => r.Quest == Beta);
    }

    [Fact]
    public void Reset_first_seen_run_survives_an_earlier_session_being_added()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        f.Session(2, (Alpha, 10));
        f.Store(Alpha, QuestState.Active, 2);
        Assert.Equal(1, Assert.Single(f.Run().Resets).FirstRun);
        f.Session(0);
        var reset = Assert.Single(f.Run().Resets);
        Assert.Equal(3, reset.SessionOrder);
        Assert.Equal(1, reset.FirstRun);
    }

    [Fact]
    public void The_same_difference_in_two_stores_is_counted_once_and_lists_both_stores()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        f.Store(Alpha, QuestState.Active);
        f.Databases["second"] = f.Databases["test"];
        var result = f.Run();
        Assert.Equal(2, result.Stores);
        Assert.Equal(1, result.Compared);
        Assert.Equal(1, result.StoredDifferences);
        Assert.Equal(2, f.Differences(result).Count);
        Assert.Equal(1, f.SessionReads);
    }

    [Fact]
    public void A_declared_mode_overrides_the_stores_fallback_and_old_sources_are_ignored()
    {
        using var f = new Fixture();
        f.Session(1, (Alpha, 12));
        var path = Path.Combine(f.Root, "session-1", "test application_000.log");
        File.WriteAllText(path, "2026-01-01 10:00:00.000|1.0|Info|application|Session mode: Regular\n" + File.ReadAllText(path));
        f.Quests.Add(f.Quests[0] with { Mode = "Pvp" });
        using (var store = new ProgressStore(f.Databases["test"]))
        {
            store.Add([new QuestObservation(GameMode.Pvp, Alpha, QuestState.Completed, ObservationSource.Log,
                new DateTime(2026, 1, 1, 11, 1, 0), "test-completion")]);
            store.Add([new QuestObservation(GameMode.Pve, Beta, QuestState.Active, ObservationSource.Manual,
                new DateTime(2026, 1, 1, 11, 1, 0), "test-manual")]);
        }
        var result = f.Run();
        Assert.Equal(1, result.Compared);
        Assert.Equal(1, result.Agreed);
        Assert.Empty(f.Differences(result));
    }

    [Fact]
    public void Inventory_counts_chapters_and_unlinked_quests_and_keeps_seasonal_prerequisites()
    {
        using var f = new Fixture();
        var manifest = new QuestRunManifest();
        void Input(string source, string key, string json)
        {
            var path = Path.Combine(f.Root, "input-" + manifest.Items.Count + ".json");
            File.WriteAllText(path, json);
            manifest.Items.Add(new SourceItem(source, key, "1", QuestRunReader.Hash(json), path, DateTimeOffset.MinValue, 1));
        }
        Input("tarkov.dev", "pvp-season/tasks", $$"""
            {"data":{"tasks":{"{{Alpha}}":{"id":"{{Alpha}}","name":"{{Alpha}} name","trader":"test-trader","wikiLink":"https://example.test/wiki/Test_Alpha","taskRequirements":[{"task":"{{Beta}}","status":["complete"]}] } } } }
            """);
        Input("tarkov.dev", "pvp-season/tasks_en", $$"""{"data":{"{{Alpha}} name":"Test Alpha"} }""");
        Input("tarkov.dev", "pvp-season/traders", """{"data":{"traders":{"test-trader":{"id":"test-trader","name":"Test trader"}}}}""");
        var source = new WikiPageSource("Test Extra", 2, 1, 0, DateTimeOffset.MinValue, DateTimeOffset.MinValue,
            "{{Infobox quest|given by=Test trader}}\n== Objectives ==\n* Find a test item");
        Input("wiki", "page:2", JsonSerializer.Serialize(source));
        manifest.WikiIndex = new WikiIndex(
            [new WikiCategory(WikiMissing.QuestsCategory, [new WikiMember(1, "Test Alpha", false), new WikiMember(2, "Test Extra", false)]),
             new WikiCategory(WikiMissing.StoryCategory, [new WikiMember(3, "Test Chapter", false)])], []);
        var inventory = QuestRunSync.Inventory(manifest, []);
        var quest = Assert.Single(inventory.Quests);
        Assert.Equal("Seasonal", quest.Mode);
        Assert.Equal("Test Alpha", quest.Name);
        Assert.Equal(Beta, Assert.Single(quest.Requirements).QuestId);
        Assert.Equal(2, inventory.Excluded.Count);
        Assert.Contains(inventory.Excluded, q => q.Name == "Test Extra" && q.Reason.StartsWith("wiki-only"));
        Assert.Contains(inventory.Excluded, q => q.Name == "Test Chapter" && q.Reason.StartsWith("story chapter"));
    }

    private sealed class Fixture : IDisposable
    {
        public string Root { get; } = Path.Combine(Path.GetTempPath(), "quest-sync-" + Guid.NewGuid().ToString("N"));
        public List<SyncQuest> Quests { get; } =
        [
            new(Alpha, "Test Alpha", "Test trader", "Pve", [], false),
            new(Beta, "Test Beta", "Test trader", "Pve", [], false),
            new(Prestige, "Prestige", "Test trader", "Pve", [], true),
        ];
        private readonly List<SyncSession> _sessions = [];
        public Dictionary<string, string> Databases { get; } = [];
        private readonly ProgressStore _store;
        private QuestRunManifest? _previous;
        public QuestRunManifest Current { get; private set; } = new();
        public int SessionReads { get; private set; }

        public Fixture()
        {
            Directory.CreateDirectory(Root);
            Databases["test"] = Path.Combine(Root, "test.db");
            _store = new ProgressStore(Databases["test"]);
        }

        public void Store(string quest, QuestState state, int session = 1) => _store.Add(
            [new QuestObservation(GameMode.Pve, quest, state, ObservationSource.Log,
                new DateTime(2026, 1, 1, 10 + session, 1, 0), quest + state + session)]);

        public void Session(int order, params (string Quest, int Type)[] quests)
        {
            var folder = Path.Combine(Root, "session-" + order);
            Directory.CreateDirectory(folder);
            var lines = "2026-01-01 10:00:00.000|1.0|Info|application|PrepareSelectedProfileLocally ProfileId:dddddddddddddddddddddddd\n";
            foreach (var (quest, type) in quests)
                lines += $$"""
                    2026-01-01 {{10 + order}}:01:00.000|1.0|Info|push-notifications|Got notification | ChatMessageReceived
                    {"eventId":"test-{{order}}-{{quest}}-{{type}}","message":{"type":{{type}},"templateId":"{{quest}} name"} }

                    """;
            File.WriteAllText(Path.Combine(folder, "test application_000.log"), lines);
            _sessions.RemoveAll(s => s.Path == folder);
            _sessions.Add(new SyncSession(folder, new DateTime(2026, 1, 1, 10 + order, 0, 0), "1.0"));
        }

        private IReadOnlyList<GameEvent> Read(string folder)
        {
            SessionReads++;
            var reader = new LogRecordReader();
            var records = reader.Append(File.ReadAllText(Path.Combine(folder, "test application_000.log"))).ToList();
            if (reader.Flush(true) is { } last)
                records.Add(last);
            return records.Select(GameLogParser.Parse).OfType<GameEvent>().OrderBy(e => e.At).ToList();
        }

        public SyncSummary Run()
        {
            Current = new QuestRunManifest { Run = (_previous?.Run ?? 0) + 1 };
            var folder = Path.Combine(Root, "runs", Current.Run.ToString());
            Directory.CreateDirectory(folder);
            Current.Sync = QuestRunSync.Run(folder, Current.Run, Databases,
                Quests, [], _previous?.Sync, _ => _sessions, Read);
            _previous = Current;
            return Current.Sync;
        }

        public List<SyncDifference> Differences(SyncSummary result) => File.ReadLines(result.Path)
            .Select(l => JsonSerializer.Deserialize<SyncDifference>(l, QuestRunReader.Json)!).ToList();

        public void Dispose()
        {
            _store.Dispose();
            Directory.Delete(Root, true);
        }
    }
}
