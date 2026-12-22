using System.Diagnostics;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;

namespace Shturmap.Cli.QuestRun;

/// <summary>Source snapshots, fact extraction and decisions, and a manifest of every input used.</summary>
internal sealed class QuestRunReader(string dataRoot, string dataCache, WikiApi wiki, Func<Task<int>> refreshData,
    Func<ZoneReading> readZones, IReadOnlyDictionary<string, string> databases,
    Func<SyncStore, IReadOnlyList<SyncSession>>? locateLogs = null, Func<string, IReadOnlyList<GameEvent>>? readSession = null,
    Func<bool, Task<SptFile>>? readSpt = null, QuestRunMaps? maps = null, QuestRunPictures? pictures = null)
{
    /// <summary>The key of a guide template a story page takes in, before its page id.</summary>
    public const string TemplateKey = "template:";

    public static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public static string Hash(string value) => Hash(Encoding.UTF8.GetBytes(value));
    private static string Hash(byte[] value) => Convert.ToHexStringLower(SHA256.HashData(value));
    private static string Id(SourceItem item) => item.Source + ":" + item.Key;

    public async Task<QuestRunManifest> RunAsync(bool offline, int? asOf = null)
    {
        var root = Path.Combine(dataRoot, "quest-run");
        if (WikiCheckPlan.InsideRepository(root))
            throw new InvalidOperationException("The data folder is inside the repository; give another with --data.");
        if (asOf is { } replayNumber)
        {
            if (!offline || replayNumber < 1)
                throw new ArgumentException("--as-of requires --offline and a positive run replayNumber.");
            var saved = JsonSerializer.Deserialize<QuestRunManifest>(File.ReadAllText(Path.Combine(root, "runs", replayNumber.ToString(CultureInfo.InvariantCulture), "manifest.json")), Json)!;
            var baseline = saved.PreviousManifestPath is { } priorPath ? JsonSerializer.Deserialize<QuestRunManifest>(File.ReadAllText(priorPath), Json) : null;
            saved.FactsCarried = saved.FactsExtracted = 0;
            var replayFacts = QuestRunFacts.Process(root, saved, baseline, replay: true);
            QuestRunCorrections.Write(Path.Combine(root, "runs", replayNumber.ToString(CultureInfo.InvariantCulture)), saved, replayFacts);
            var replaySummary = new StringBuilder($"quest-run {replayNumber}: offline recomputation, 0 requests{Environment.NewLine}");
            QuestRunFacts.Summary(replaySummary, saved);
            QuestRunSync.Summary(replaySummary, saved.Sync);
            replaySummary.AppendLine(QuestRunCorrections.Summary(saved.Corrections!));
            File.WriteAllText(Path.Combine(root, "summary.txt"), replaySummary.ToString(), new UTF8Encoding(false));
            QuestRunReport.Write(root, saved);
            saved.Finished = true;
            File.WriteAllText(Path.Combine(root, "runs", replayNumber.ToString(CultureInfo.InvariantCulture), "manifest.json"),
                JsonSerializer.Serialize(saved, new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));
            return saved;
        }
        var watch = Stopwatch.StartNew();
        var runs = Path.Combine(root, "runs");
        var numbers = Directory.Exists(runs) ? Directory.GetDirectories(runs).Select(Path.GetFileName)
            .Select(n => int.TryParse(n, out var number) ? number : 0).Where(n => n > 0).ToList() : [];
        var previousNumber = numbers.Where(n => File.Exists(Path.Combine(runs, n.ToString(CultureInfo.InvariantCulture), "manifest.json"))).DefaultIfEmpty().Max();
        var previous = previousNumber == 0 ? null : JsonSerializer.Deserialize<QuestRunManifest>(
            File.ReadAllText(Path.Combine(runs, previousNumber.ToString(CultureInfo.InvariantCulture), "manifest.json")), Json);
        var before = (previous?.Items ?? []).ToDictionary(Id);
        var manifest = new QuestRunManifest { Run = numbers.DefaultIfEmpty().Max() + 1, StartedAt = DateTimeOffset.UtcNow, Offline = offline };
        var runFolder = Path.Combine(runs, manifest.Run.ToString(CultureInfo.InvariantCulture));
        Directory.CreateDirectory(runFolder);
        var changes = new List<SourceItem>();
        manifest.FactsPath = Path.Combine(runFolder, "facts.jsonl");
        manifest.PreviousFactsPath = previous?.FactsPath;
        manifest.PreviousManifestPath = previous is null ? null : Path.Combine(runs, previousNumber.ToString(CultureInfo.InvariantCulture), "manifest.json");
        if (previous is not null && (previous.ParserVersion != QuestRunFacts.ParserVersion || previous.RulesVersion != QuestRunRules.RulesVersion))
        {
            manifest.Items.AddRange(previous.Items);
            manifest.WikiIndex = previous.WikiIndex;
            manifest.GameVersion = previous.GameVersion;
            manifest.UnityVersion = previous.UnityVersion;
            manifest.Notes.Add("parser or rules version changed: recomputed from the previous manifest's cache, no requests");
            return Finish(root, runFolder, manifest, previous, changes, watch);
        }

        SourceItem Use(SourceItem item)
        {
            before.TryGetValue(Id(item), out var old);
            // File ETags and history's highest row id can move without a change of content. Wiki revision ids cannot.
            var same = old is not null && old.Hash == item.Hash
                && (item.Source != "wiki" || old.Revision == item.Revision);
            if (same)
            {
                item = item with { Previous = old!.Previous, Run = old.Run };
            }
            else
            {
                item = item with { Previous = old?.Revision };
                changes.Add(item);
            }
            manifest.Items.Add(item);
            return item;
        }

        if (offline)
            manifest.Notes.Add("tarkov.dev not refreshed: offline; cached files only");
        else
            manifest.DataRequests = await refreshData();

        // Hash files before touching task records. The unchanged tasks file carries its quest fingerprints and titles.
        foreach (var file in QuestRunFiles.All.Concat(QuestRunFiles.Seasonal.Where(f => File.Exists(Path.Combine(dataCache, f.CacheName)))))
        {
            var path = Path.Combine(dataCache, file.CacheName);
            if (!File.Exists(path))
            {
                manifest.Notes.Add($"{file.Key}: not cached; could not refresh{(offline ? " offline" : "")}");
                continue;
            }
            var bytes = File.ReadAllBytes(path);
            var hash = Hash(bytes);
            var kept = Path.Combine(root, "tarkov-dev", $"{Path.GetFileNameWithoutExtension(file.CacheName)}.{hash[..16]}.json.gz");
            if (!File.Exists(kept))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(kept)!);
                using var output = File.Create(kept);
                using var gzip = new GZipStream(output, CompressionLevel.Optimal);
                gzip.Write(bytes);
            }
            var meta = File.Exists(path + ".meta.json") ? JsonNode.Parse(File.ReadAllText(path + ".meta.json")) : null;
            var item = Use(new SourceItem("tarkov.dev", file.Key, hash, hash, kept,
                meta?["FetchedAt"]?.GetValue<DateTimeOffset>() ?? manifest.StartedAt, manifest.Run)
            {
                ETag = meta?["ETag"]?.GetValue<string>(),
            });
            if (!file.Key.EndsWith("/tasks", StringComparison.Ordinal))
                continue;
            var mode = file.Key[..file.Key.IndexOf('/')];
            var prefix = mode + "/task:";
            if (before.TryGetValue(Id(item), out var prior) && prior.Hash == hash)
            {
                manifest.Items.AddRange(before.Values.Where(i => i.Source == "tarkov.dev" && i.Key.StartsWith(prefix, StringComparison.Ordinal)));
                continue;
            }
            var tasks = JsonNode.Parse(bytes)?["data"]?["tasks"]?.AsObject();
            foreach (var (id, task) in tasks ?? new JsonObject())
            {
                if (task is not JsonObject record)
                    continue;
                var fingerprint = TdQuest.FingerprintOf(record);
                Use(new SourceItem("tarkov.dev", prefix + id, fingerprint, Hash(record.ToJsonString()), kept, item.FetchedAt, manifest.Run)
                {
                    WikiTitle = TdQuest.WikiTitleOf(record["wikiLink"]?.GetValue<string>()),
                    Title = id,
                });
            }
        }

        // SPT's quest templates of the pinned commit: the story chapters' steps and objectives (owner, 2026-12-18).
        if (readSpt is not null)
        {
            var spt = await readSpt(offline);
            manifest.SptRequests = spt.Requests;
            manifest.Notes.Add(spt.Note);
            if (spt.Path is not null)
                Use(new SourceItem("spt", QuestRunSpt.Key, spt.Commit, spt.Hash, spt.Path, spt.FetchedAt, manifest.Run)
                {
                    Title = "SP-Tushonka/server-csharp quests.json",
                });
        }

        var wikiStart = wiki.Requests;
        WikiIndex? index;
        if (offline)
        {
            index = previous?.WikiIndex;
            manifest.Notes.Add("wiki index not refreshed: offline" + (index is null ? "; no cached wiki index" : "; last run's index reused"));
        }
        else
        {
            var categories = new List<WikiCategory>();
            var pending = new Queue<string>([WikiMissing.QuestsCategory, WikiMissing.StoryCategory]);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            while (pending.TryDequeue(out var title))
            {
                if (!seen.Add(title))
                    continue;
                var members = await wiki.CategoryMembersAsync(title);
                categories.Add(new WikiCategory(title, members.OrderBy(m => m.PageId).ToList()));
                foreach (var sub in members.Where(m => m.Subcategory))
                    pending.Enqueue(sub.Title);
            }
            // One index for both modes and all traders, including every category article that might be unmatched.
            var titles = manifest.Items.Where(i => i.WikiTitle is not null).Select(i => i.WikiTitle!)
                .Concat(categories.SelectMany(c => c.Members).Where(m => !m.Subcategory).Select(m => m.Title))
                .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            index = new WikiIndex(categories, await wiki.RevisionIdsAsync(titles));
        }
        manifest.WikiIndex = index;
        manifest.WikiIndexRequests = wiki.Requests - wikiStart;
        if (index is not null)
        {
            foreach (var category in index.Categories)
            {
                var value = JsonSerializer.Serialize(category, Json);
                var hash = Hash(string.Join("\n", category.Members.Select(m => m.PageId).Distinct().Order()));
                var path = Path.Combine(root, "wiki", $"category.{Hash(category.Title)[..16]}.{hash[..16]}.json");
                KeepText(path, value);
                Use(new SourceItem("wiki", "category:" + category.Title, hash, hash, path, manifest.StartedAt, manifest.Run)
                {
                    Title = category.Title, Count = category.Members.Count,
                });
            }
            var revisions = index.Revisions.DistinctBy(r => r.PageId).OrderBy(r => r.PageId).ToList();
            var changed = revisions.Where(r => !before.TryGetValue("wiki:page:" + r.PageId, out var old)
                || old.Revision != r.RevId.ToString(CultureInfo.InvariantCulture)).ToList();
            var pageStart = wiki.Requests;
            var sources = offline ? changed.Select(r => wiki.Kept(r.PageId, r.RevId)).OfType<WikiPageSource>().ToList()
                : await wiki.SourcesAsync(changed);
            manifest.WikiPageRequests = wiki.Requests - pageStart;
            var byPage = sources.ToDictionary(s => s.PageId);
            // A story chapter's page may keep its guide in templates of its own, named after it.
            var story = index.Categories.FirstOrDefault(c => c.Title == WikiMissing.StoryCategory)?.Members.Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet() ?? [];
            var templates = revisions.Where(r => story.Contains(r.PageId)).SelectMany(r => (byPage.GetValueOrDefault(r.PageId) ?? wiki.Kept(r.PageId, r.RevId)) is { } p
                ? WikiSections.OwnTemplates(p.Title, p.Content) : []).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList();
            if (offline)
                manifest.Items.AddRange(before.Values.Where(i => i.Source == "wiki" && i.Key.StartsWith(TemplateKey, StringComparison.Ordinal)));
            else if (templates.Count > 0)
            {
                var templateRevisions = (await wiki.RevisionIdsAsync(templates)).DistinctBy(r => r.PageId).ToList();
                var kept = templateRevisions.Select(r => wiki.Kept(r.PageId, r.RevId)).OfType<WikiPageSource>().ToList();
                foreach (var page in kept.Concat(await wiki.SourcesAsync(templateRevisions.Where(r => kept.All(k => k.PageId != r.PageId)).ToList())))
                    Use(new SourceItem("wiki", TemplateKey + page.PageId, page.RevId.ToString(CultureInfo.InvariantCulture), Hash(page.Content), wiki.PathOf(page.PageId, page.RevId), page.ReadAt, manifest.Run)
                    {
                        Title = page.Title,
                    });
                if (templateRevisions.Count < templates.Count)
                    manifest.Notes.Add($"wiki guide templates: {templates.Count - templateRevisions.Count} not found");
            }
            foreach (var r in revisions)
            {
                var key = "page:" + r.PageId;
                if (byPage.TryGetValue(r.PageId, out var page))
                {
                    Use(new SourceItem("wiki", key, r.RevId.ToString(CultureInfo.InvariantCulture), Hash(page.Content), wiki.PathOf(r.PageId, r.RevId), page.ReadAt, manifest.Run)
                    {
                        Title = r.Title, Parent = r.ParentId.ToString(CultureInfo.InvariantCulture), RevisedAt = r.Timestamp,
                    });
                }
                else if (before.TryGetValue("wiki:" + key, out var old) && old.Revision == r.RevId.ToString(CultureInfo.InvariantCulture) && File.Exists(old.Path))
                    manifest.Items.Add(old);
                else
                    manifest.Notes.Add($"wiki {key} revision {r.RevId}: source not cached or returned; could not refresh");
            }
        }
        manifest.WikiRequests = wiki.Requests - wikiStart;

        // The wiki's flat quest maps: suggested places that models, then a person, confirm (owner, 2026-12-18; design §3).
        if (maps is not null)
        {
            await maps.ReadAsync(manifest, previous, offline, Use);
            QuestRunMaps.Analyse(root, runFolder, manifest, Use);
        }
        // The credits of the quest pages' gallery pictures, for the quest view's pictures (docs/QUESTVIEW.md §10).
        if (pictures is not null)
            await pictures.ReadAsync(manifest, root, offline, Use);

        var zones = offline ? new ZoneReading(Path.Combine(dataRoot, "zones", "manifest.json"), "zones not re-read: offline; last reading reused") : readZones();
        manifest.Notes.Add(zones.Note);
        if (zones.ManifestPath is { } zoneManifest && File.Exists(zoneManifest)
            && File.Exists(Path.Combine(Path.GetDirectoryName(zoneManifest)!, "zones.jsonl")))
        {
            var game = JsonNode.Parse(File.ReadAllText(zoneManifest))!;
            manifest.GameVersion = game["gameVersion"]?.GetValue<string>();
            manifest.UnityVersion = game["unityVersion"]?.GetValue<string>();
            // ComparedAt and tarkov.dev comparisons can move on every run; only the game's reading identifies S4.
            var identity = new JsonObject
            {
                ["reader"] = game["reader"]?.DeepClone(), ["gameVersion"] = game["gameVersion"]?.DeepClone(),
                ["unityVersion"] = game["unityVersion"]?.DeepClone(), ["files"] = game["files"]?.DeepClone(),
            };
            var hash = Hash(identity.ToJsonString());
            var path = Path.Combine(root, "game", $"manifest.{hash[..16]}.json");
            KeepText(path, File.ReadAllText(zoneManifest));
            var dataPath = Path.Combine(root, "game", $"zones.{hash[..16]}.jsonl");
            if (!File.Exists(dataPath))
                File.Copy(Path.Combine(Path.GetDirectoryName(zoneManifest)!, "zones.jsonl"), dataPath);
            Use(new SourceItem("game", "zones", $"{manifest.GameVersion}/{manifest.UnityVersion}/{hash[..16]}", hash, path, manifest.StartedAt, manifest.Run)
            {
                DataPath = dataPath, Count = File.ReadLines(dataPath).Count(l => l.Length > 0),
            });
        }
        else
            manifest.Notes.Add("zones: no cached reading available");

        var historyRows = new List<HistoryRow>();
        foreach (var (name, path) in databases.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var history = QuestRunHistory.Read(name, path);
            if (history is null)
            {
                manifest.Notes.Add($"history db:{name}: database not found");
                continue;
            }
            var key = "db:" + name;
            var unchanged = before.TryGetValue("history:" + key, out var old) && old.Hash == history.Hash;
            var item = Use(new SourceItem("history", key, $"{history.HighestId}:{history.Rows.Count}", history.Hash,
                unchanged ? old!.Path : Path.Combine(runFolder, "history.jsonl"), manifest.StartedAt, manifest.Run) { Count = history.Rows.Count });
            if (unchanged)
                continue;
            historyRows.AddRange(history.Rows);
            // Empty databases are still a first reading, represented by an empty history file.
            if (!File.Exists(item.Path))
                File.WriteAllText(item.Path, "");
        }
        if (historyRows.Count > 0)
            File.WriteAllLines(Path.Combine(runFolder, "history.jsonl"), historyRows.Select(r => JsonSerializer.Serialize(r, Json)), new UTF8Encoding(false));

        foreach (var (key, path) in new Dictionary<string, string>
        {
            ["review answers"] = Path.Combine(dataRoot, "wiki-check", "answers.jsonl"),
            ["quest-run answers"] = Path.Combine(root, "answers.jsonl"),
        })
        {
            // An empty snapshot also records a removed answer file, so old standing answers do not survive deletion.
            var text = File.Exists(path) ? File.ReadAllText(path) : "";
            var hash = Hash(text);
            var kept = Path.Combine(root, "owner", $"{Hash(key)[..16]}.{hash[..16]}.jsonl");
            KeepText(kept, text);
            Use(new SourceItem("owner", key, hash, hash, kept, manifest.StartedAt, manifest.Run)
            {
                Count = text.Split('\n').Count(l => l.Trim().Length > 0),
            });
        }
        // The model's answers to the judgement queue and the models' known-answer checks, kept as read so a replay
        // decides the same.
        foreach (var (key, path) in new[] { ("answers", QuestRunJudge.AnswersPath(root)), ("checks", QuestRunJudge.ChecksPath(root)) })
        {
            var text = File.Exists(path) ? File.ReadAllText(path) : "";
            var hash = Hash(text);
            var kept = Path.Combine(QuestRunJudge.Folder(root), "kept", $"{key}.{hash[..16]}.jsonl");
            KeepText(kept, text);
            Use(new SourceItem("judgements", key, hash, hash, kept, manifest.StartedAt, manifest.Run)
            {
                Count = text.Split('\n').Count(l => l.Trim().Length > 0),
            });
        }
        return Finish(root, runFolder, manifest, previous, changes, watch);
    }

    private QuestRunManifest Finish(string root, string runFolder, QuestRunManifest manifest,
        QuestRunManifest? previous, List<SourceItem> changes, Stopwatch watch)
    {
        var facts = QuestRunFacts.Process(root, manifest, previous);
        QuestRunCorrections.Write(runFolder, manifest, facts);
        if (locateLogs is not null && readSession is not null)
        {
            var inventory = QuestRunSync.Inventory(manifest, facts);
            manifest.Sync = QuestRunSync.Run(runFolder, manifest.Run, databases, inventory.Quests, inventory.Excluded,
                previous?.Sync, locateLogs, readSession);
            manifest.Counts["sync stored differences"] = manifest.Sync.StoredDifferences;
            manifest.Counts["sync reset drift"] = manifest.Sync.ResetDifferences;
            manifest.Counts["sync resets"] = manifest.Sync.ResetEvents;
            manifest.Counts["sync untrackable"] = manifest.Sync.Excluded.Count;
        }
        manifest.Requests = manifest.DataRequests + manifest.WikiRequests + manifest.SptRequests + manifest.WikiMapRequests + manifest.WikiCreditRequests;
        manifest.Changed = changes.Count;
        foreach (var group in manifest.Items.GroupBy(i => i.Source))
            manifest.Counts[group.Key] = group.Count();
        manifest.DurationSeconds = watch.Elapsed.TotalSeconds;
        manifest.Items.Sort((a, b) => StringComparer.Ordinal.Compare(Id(a), Id(b)));
        File.AppendAllLines(Path.Combine(root, "sources.jsonl"), changes.Select(i => JsonSerializer.Serialize(i, Json)), new UTF8Encoding(false));
        var summary = new StringBuilder();
        summary.AppendLine($"quest-run {manifest.Run}: S1–S6, S8–S9, {manifest.Requests} requests, {manifest.DurationSeconds:0.0} s");
        foreach (var source in new[] { "tarkov.dev", "wiki", QuestRunMaps.Source, "spt", "game", "history", "owner" })
        {
            var total = manifest.Items.Count(i => i.Source == source);
            if (source is "spt" or QuestRunMaps.Source && total == 0)
                continue;
            var firstRead = changes.Count(i => i.Source == source && i.Previous is null);
            var moved = changes.Count(i => i.Source == source && i.Previous is not null);
            summary.AppendLine($"{source}: {total} items used, {firstRead} first read, {moved} changed, {total - firstRead - moved} skipped unchanged");
        }
        QuestRunFacts.Summary(summary, manifest);
        QuestRunSync.Summary(summary, manifest.Sync);
        summary.AppendLine(QuestRunCorrections.Summary(manifest.Corrections!));
        foreach (var note in manifest.Notes)
            summary.AppendLine(note);
        File.WriteAllText(Path.Combine(runFolder, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(root, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        QuestRunReport.Write(root, manifest);
        manifest.Finished = true;
        File.WriteAllText(Path.Combine(runFolder, "manifest.json"), JsonSerializer.Serialize(manifest, new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));
        return manifest;
    }

    private static void KeepText(string path, string content)
    {
        if (File.Exists(path))
            return;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, new UTF8Encoding(false));
    }
}
