using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using Microsoft.Data.Sqlite;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;

namespace Shturmap.Cli.QuestRun;

internal sealed record SyncQuest(string Quest, string Name, string Trader, string Mode,
    IReadOnlyList<QuestRequirement> Requirements, bool Prestige);
internal sealed record SyncExcluded(string Quest, string Name, string Trader, string Reason);
internal sealed record SyncSession(string Path, DateTime? Start, string? Build);
internal sealed record SyncStore(string Database, string Hash, GameMode Mode, string? InstallFolder,
    IReadOnlyList<QuestObservation> Observations);
internal sealed record SyncDifference(string Check, string Database, string Quest, string Name, string Trader,
    string Mode, [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? StoredState,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] string? LogState, string Kind, int? ResetOrder = null);
internal sealed record SyncReset(int Order, string Database, string Mode, string Quest, string Name, string Kind,
    int SessionOrder, int EventOrder, string? Build, int StoredCompletionsBefore, int FirstRun);
internal sealed record SyncStamp(string Path, long Size, long Written);
internal sealed record SyncObservation(int SessionOrder, int EventOrder, string? Build, QuestObservation Observation);
internal sealed record SyncCachedSession(string Path, string Hash, IReadOnlyList<SyncObservation> Observations);
internal sealed record SyncCache(IReadOnlyList<SyncCachedSession> Sessions, IReadOnlyList<SyncStore> Stores);

internal sealed class SyncSummary
{
    public int Version { get; init; } = 2;
    public bool Available { get; set; }
    public bool Reused { get; set; }
    public string Hash { get; set; } = "";
    public string Path { get; set; } = "";
    public string InputsPath { get; set; } = "";
    public int SessionsRead { get; set; }
    public int SessionsReused { get; set; }
    public int Stores { get; set; }
    public int Compared { get; set; }
    public int Agreed { get; set; }
    public int StoredDifferences { get; set; }
    public int ResetDifferences { get; set; }
    public int ResetEvents => Resets.DistinctBy(r => (r.Mode, r.Quest, r.SessionOrder, r.EventOrder, r.Kind)).Count();
    public List<SyncReset> Resets { get; set; } = [];
    public List<SyncExcluded> Excluded { get; set; } = [];
    public List<string> Notes { get; set; } = [];
    public Dictionary<string, string> StoreHashes { get; set; } = [];
    public List<SyncStamp> Files { get; set; } = [];
}

/// <summary>Read-only comparison. Only the local input cache retains observation times and notification evidence.</summary>
internal static partial class QuestRunSync
{
    // The files LogTailer.ReadSession reads; stamps let it avoid parsing an unchanged session.
    [GeneratedRegex(@" (?:application|push-notifications|notifications)_\d+\.log$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex WatchedFile();

    internal static SyncStore? ReadStore(string name, string path)
    {
        if (!File.Exists(path))
            return null;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        db.Open();
        using var tx = db.BeginTransaction(deferred: true);
        using var cmd = db.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = "SELECT quest_id, state, mode, observed_at, evidence FROM observations WHERE source = 'Log' ORDER BY id";
        var observations = new List<QuestObservation>();
        using (var reader = cmd.ExecuteReader())
            while (reader.Read())
                if (Enum.TryParse<QuestState>(reader.GetString(1), out var state)
                    && Enum.TryParse<GameMode>(reader.GetString(2), out var mode))
                    observations.Add(new QuestObservation(mode, reader.GetString(0), state, ObservationSource.Log,
                        DateTime.Parse(reader.GetString(3), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind), reader.GetString(4)));
        cmd.CommandText = "SELECT COUNT(*) FROM sqlite_master WHERE type = 'table' AND name = 'settings'";
        var settings = new Dictionary<string, string>();
        if (Convert.ToInt64(cmd.ExecuteScalar(), CultureInfo.InvariantCulture) > 0)
        {
            cmd.CommandText = "SELECT key, value FROM settings WHERE key IN ('mode', 'installFolder')";
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
                settings[reader.GetString(0)] = reader.GetString(1);
        }
        var fallback = Enum.TryParse<GameMode>(settings.GetValueOrDefault("mode"), out var selected) && selected != GameMode.Unknown
            ? selected : GameMode.Pve;
        var install = settings.GetValueOrDefault("installFolder");
        var hash = QuestRunReader.Hash(JsonSerializer.Serialize(new { observations, fallback, install }, QuestRunReader.Json));
        return new SyncStore(name, hash, fallback, install, observations);
    }

    internal static SyncSummary Run(string runFolder, int run, IReadOnlyDictionary<string, string> databases,
        IReadOnlyList<SyncQuest> quests, IReadOnlyList<SyncExcluded> excluded, SyncSummary? previous,
        Func<SyncStore, IReadOnlyList<SyncSession>> locate, Func<string, IReadOnlyList<GameEvent>> readSession)
    {
        var result = new SyncSummary
        {
            Path = System.IO.Path.Combine(runFolder, "sync.jsonl"),
            InputsPath = System.IO.Path.Combine(runFolder, "sync-inputs.json"), Excluded = excluded.ToList(),
        };
        var stores = databases.OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => ReadStore(kv.Key, kv.Value)).OfType<SyncStore>().ToList();
        var sessionsByStore = stores.ToDictionary(s => s.Database, locate);
        var sessions = sessionsByStore.Values.SelectMany(s => s).DistinctBy(s => s.Path, StringComparer.OrdinalIgnoreCase).ToList();
        var sessionOrder = sessions.OrderBy(s => s.Start).ThenBy(s => s.Path, StringComparer.OrdinalIgnoreCase)
            .Select((s, i) => (s.Path, Order: i + 1)).ToDictionary(s => s.Path, s => s.Order, StringComparer.OrdinalIgnoreCase);
        var files = sessions.ToDictionary(s => s.Path, s => Directory.EnumerateFiles(s.Path, "*.log")
            .Where(p => WatchedFile().IsMatch(p)).Order(StringComparer.OrdinalIgnoreCase).Select(p =>
            {
                var info = new FileInfo(p);
                return new SyncStamp(p, info.Length, info.LastWriteTimeUtc.Ticks);
            }).ToList(), StringComparer.OrdinalIgnoreCase);
        result.Files = files.Values.SelectMany(f => f).ToList();
        result.StoreHashes = stores.ToDictionary(s => s.Database, s => s.Hash);
        result.Stores = sessionsByStore.Count(kv => kv.Value.Count > 0);
        result.Available = result.Stores > 0;
        foreach (var name in databases.Keys.Where(n => stores.All(s => s.Database != n)))
            result.Notes.Add($"{name}: sync skipped; database not found");
        foreach (var store in stores.Where(s => sessionsByStore[s.Database].Count == 0))
            result.Notes.Add($"{store.Database}: sync skipped; no log folder found");
        if (databases.Count == 0)
            result.Notes.Add("sync skipped; no databases supplied");
        result.Hash = QuestRunReader.Hash(JsonSerializer.Serialize(new
        {
            result.Version, zone = TimeZoneInfo.Local.Id, result.StoreHashes, sessionsByStore, result.Files, quests, excluded,
        }, QuestRunReader.Json));
        if (previous is { Version: 2 } && previous.Hash == result.Hash && File.Exists(previous.Path) && File.Exists(previous.InputsPath))
        {
            var stamps = result.Files;
            var path = result.Path;
            var inputs = result.InputsPath;
            result = JsonSerializer.Deserialize<SyncSummary>(JsonSerializer.Serialize(previous, QuestRunReader.Json), QuestRunReader.Json)!;
            result.Path = path;
            result.InputsPath = inputs;
            result.Files = stamps;
            result.Reused = true;
            result.SessionsRead = 0;
            result.SessionsReused = sessions.Count;
            File.Copy(previous.Path, result.Path);
            File.Copy(previous.InputsPath, result.InputsPath);
            return result;
        }
        var cached = previous is { Version: 1 or 2 } && File.Exists(previous.InputsPath)
            ? JsonSerializer.Deserialize<SyncCache>(File.ReadAllText(previous.InputsPath), QuestRunReader.Json)!.Sessions
                .ToDictionary(s => s.Path, StringComparer.OrdinalIgnoreCase) : [];
        var previousEvidence = cached.Values.SelectMany(s => s.Observations)
            .ToDictionary(o => (o.SessionOrder, o.EventOrder), o => o.Observation.Evidence);
        var readings = new Dictionary<string, SyncCachedSession>(StringComparer.OrdinalIgnoreCase);
        foreach (var session in sessions)
        {
            var hash = QuestRunReader.Hash(JsonSerializer.Serialize(new { zone = TimeZoneInfo.Local.Id, files = files[session.Path] }, QuestRunReader.Json));
            var order = sessionOrder[session.Path];
            if (cached.TryGetValue(session.Path, out var old) && old.Hash == hash)
            {
                readings[session.Path] = old with { Observations = old.Observations.Select(o => o with { SessionOrder = order }).ToList() };
                result.SessionsReused++;
                continue;
            }
            var mode = GameMode.Unknown;
            var observations = new List<SyncObservation>();
            foreach (var e in readSession(session.Path))
            {
                if (e is SessionModeEvent said)
                    mode = said.Mode;
                else if (e is QuestEvent q)
                    observations.Add(new SyncObservation(order, observations.Count, session.Build,
                        new QuestObservation(mode, q.QuestId, QuestProgress.FromLog(q.Status), ObservationSource.Log, q.At, "log:" + q.EventId)));
            }
            readings[session.Path] = new SyncCachedSession(session.Path, hash, observations);
            result.SessionsRead++;
        }
        File.WriteAllText(result.InputsPath, JsonSerializer.Serialize(new SyncCache(readings.Values.ToList(), stores), QuestRunReader.Json), new UTF8Encoding(false));
        var differences = new List<SyncDifference>();
        var compared = new HashSet<(string Mode, string Quest)>();
        var disagreed = new HashSet<(string Mode, string Quest)>();
        foreach (var store in stores.Where(s => sessionsByStore[s.Database].Count > 0))
        {
            // ProgressStore has no last-read session marker. Its newest log observation bounds the replay.
            var newest = store.Observations.Select(o => (DateTime?)o.At.ToUniversalTime()).Max();
            var storeSessions = sessionsByStore[store.Database];
            var cutoff = storeSessions.Where(s => newest is { } at && (s.Start is { } start
                    ? start.ToUniversalTime() <= at
                    : readings[s.Path].Observations.Any(o => o.Observation.At.ToUniversalTime() <= at)))
                .Select(s => sessionOrder[s.Path]).DefaultIfEmpty(0).Max();
            var later = storeSessions.Count(s => sessionOrder[s.Path] > cutoff);
            if (later > 0)
                result.Notes.Add($"{store.Database}: not updated since session {cutoff}; {later} later sessions not compared");
            // Same UNIQUE key as ProgressStore.Add; a repeated notification in another session is not a new event.
            var observations = storeSessions.Where(s => sessionOrder[s.Path] <= cutoff).SelectMany(s => readings[s.Path].Observations)
                .Select(o => o with { Observation = o.Observation with { Mode = o.Observation.Mode == GameMode.Unknown ? store.Mode : o.Observation.Mode } })
                .DistinctBy(o => (o.Observation.Evidence, o.Observation.QuestId, o.Observation.State)).ToList();
            foreach (var mode in observations.Select(o => o.Observation.Mode).Concat(store.Observations.Select(o => o.Mode)).Distinct().Order())
            {
                var catalogue = quests.Where(q => q.Mode == mode.ToString()).ToDictionary(q => q.Quest, StringComparer.Ordinal);
                string Name(string id) => catalogue.GetValueOrDefault(id)?.Name ?? id;
                IEnumerable<QuestRequirement> Requirements(string id) => catalogue.GetValueOrDefault(id)?.Requirements ?? [];
                Dictionary<string, QuestStatus> Resolve(IEnumerable<QuestObservation> rows) => QuestProgress.Resolve(rows, Requirements, Name);
                var read = observations.Where(o => o.Observation.Mode == mode).ToList();
                var stored = store.Observations.Where(o => o.Mode == mode).ToList();
                var app = Resolve(read.Select(o => o.Observation));
                var saved = Resolve(stored);
                foreach (var quest in app.Keys.Union(saved.Keys).Order(StringComparer.Ordinal))
                {
                    var a = app.GetValueOrDefault(quest)?.State.ToString();
                    var b = saved.GetValueOrDefault(quest)?.State.ToString();
                    compared.Add((mode.ToString(), quest));
                    if (a == b)
                        continue;
                    disagreed.Add((mode.ToString(), quest));
                    differences.Add(new SyncDifference("stored", store.Database, quest, Name(quest), catalogue.GetValueOrDefault(quest)?.Trader ?? "",
                        mode.ToString(), b, a, a is null ? "only in database" : b is null ? "only in logs" : "state differs"));
                }
                var completed = new Dictionary<string, int>(StringComparer.Ordinal);
                var resets = new List<(SyncReset Reset, SyncObservation Boundary)>();
                foreach (var row in read.OrderBy(o => o.SessionOrder).ThenBy(o => o.EventOrder))
                {
                    var o = row.Observation;
                    var kind = o.State == QuestState.Active && completed.TryGetValue(o.QuestId, out var session) && session < row.SessionOrder
                        ? "completed then started" : o.State == QuestState.Completed && catalogue.GetValueOrDefault(o.QuestId)?.Prestige == true
                            ? "Prestige completed" : null;
                    if (kind is not null)
                    {
                        var oldReset = previous?.Resets.FirstOrDefault(r => r.Database == store.Database && r.Mode == mode.ToString()
                            && r.Quest == o.QuestId && r.Kind == kind
                            && previousEvidence.GetValueOrDefault((r.SessionOrder, r.EventOrder)) == o.Evidence);
                        var earlierCompletions = saved.Values.Count(s => s.State == QuestState.Completed
                            && s.At is { } at && at.ToUniversalTime() < o.At.ToUniversalTime());
                        var reset = new SyncReset(result.Resets.Count + 1, store.Database, mode.ToString(), o.QuestId, Name(o.QuestId), kind,
                            row.SessionOrder, row.EventOrder, row.Build, earlierCompletions, oldReset?.FirstRun ?? run);
                        result.Resets.Add(reset);
                        resets.Add((reset, row));
                        completed.Remove(o.QuestId);
                    }
                    if (o.State == QuestState.Completed)
                        completed[o.QuestId] = row.SessionOrder;
                }
                if (resets.Count == 0)
                    continue;
                var latest = resets[^1];
                // The restart itself is in the new cycle. A Prestige hand-in closes the old cycle.
                var cycleRows = read.Where(o => o.SessionOrder > latest.Boundary.SessionOrder
                    || o.SessionOrder == latest.Boundary.SessionOrder && (o.EventOrder > latest.Boundary.EventOrder
                        || latest.Reset.Kind == "completed then started" && o.EventOrder == latest.Boundary.EventOrder));
                var cycle = Resolve(cycleRows.Select(o => o.Observation));
                foreach (var quest in app.Keys.Union(cycle.Keys).Order(StringComparer.Ordinal))
                {
                    var a = app.GetValueOrDefault(quest)?.State ?? QuestState.NotStarted;
                    var b = cycle.GetValueOrDefault(quest)?.State ?? QuestState.NotStarted;
                    if (a != b)
                        differences.Add(new SyncDifference("reset", store.Database, quest, Name(quest), catalogue.GetValueOrDefault(quest)?.Trader ?? "",
                            mode.ToString(), a.ToString(), b.ToString(), "state differs", latest.Reset.Order));
                }
            }
        }
        result.Compared = compared.Count;
        result.Agreed = compared.Count - disagreed.Count;
        result.StoredDifferences = differences.Where(d => d.Check == "stored").DistinctBy(d => (d.Mode, d.Quest)).Count();
        result.ResetDifferences = differences.Where(d => d.Check == "reset").DistinctBy(d => (d.Mode, d.Quest)).Count();
        File.WriteAllLines(result.Path, differences.Select(d => JsonSerializer.Serialize(d, QuestRunReader.Json)), new UTF8Encoding(false));
        return result;
    }

    internal static List<SyncDifference> Read(SyncSummary? summary) => summary is not null && File.Exists(summary.Path)
        ? File.ReadLines(summary.Path).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<SyncDifference>(l, QuestRunReader.Json)!).ToList() : [];

    internal static void Summary(StringBuilder text, SyncSummary? summary)
    {
        if (summary is null)
            return;
        text.AppendLine($"sync: {summary.Compared} quest/mode comparisons, {summary.Agreed} agree, {summary.StoredDifferences} stored-state differences, {summary.ResetDifferences} reset drift, {summary.ResetEvents} resets, {summary.Excluded.Count} cannot be followed, {summary.Notes.Count} notes");
        text.AppendLine($"sync: {summary.SessionsRead} sessions parsed, {summary.SessionsReused} reused{(summary.Reused ? "; unchanged result reused" : "")}");
        foreach (var note in summary.Notes)
            text.AppendLine(note);
    }
}
