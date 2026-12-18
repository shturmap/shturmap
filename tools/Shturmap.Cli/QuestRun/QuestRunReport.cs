using System.Net;
using System.Text;
using System.Text.Json;

namespace Shturmap.Cli.QuestRun;

/// <summary>Render recorded values only. Never open a source payload, wiki page, or player history file.</summary>
internal static partial class QuestRunReport
{
    internal static bool Open(QuestFact f) => f.Rule == "R5 open" || f.Values.Owner?.Changed == true;

    internal static string? Reason(QuestFact f) => !Open(f) ? null : f.Values.Owner?.Changed == true ? "Changed since your answer"
        : f.Values.History is { TarkovDevOut: true, WikiOut: true } ? "History rules out both sources"
        : f.PagesContradict ? "Two wiki pages disagree"
        : f.Values.Judgement?["state"]?.GetValue<string>() == "unsure" ? "A model was unsure"
        : f.Values.Judgement?["state"]?.GetValue<string>() == "none" ? "No game zone fits the place" : "Unresolved fact";

    // Provenance is a whitelist: a source's arbitrary fields, display prose and extraction notes never enter the page.
    private static object? Source(FactSource? s) => s is null ? null : new
    {
        s.Value, s.Usable,
        from = new { file = s.From["file"], sha = s.From["sha"], fingerprint = s.From["fingerprint"],
            map = s.From["map"], page = s.From["page"], rev = s.From["rev"], kind = s.From["kind"] },
    };

    private static object Fact(QuestFact f) => new
    {
        f.Fact, f.Quest, f.QuestName, f.Trader, f.Modes, f.Kind, f.Target, f.Relation, f.Differ, f.Rule, f.Result,
        f.Correction, f.Run, f.Since, f.Inputs, f.FactIndex, outcome = Open(f) ? "open" : QuestRunRules.Outcome(f), reason = Reason(f),
        values = new
        {
            tarkovDev = Source(f.Values.TarkovDev), wiki = Source(f.Values.Wiki), game = Source(f.Values.Game),
            conflicts = f.Values.WikiConflicts.Select(Source), owner = f.Values.Owner,
            history = f.Values.History is { } h ? new { h.TarkovDevOut, h.WikiOut, h.Basis, h.ObservedUnder } : null,
        },
    };

    private static object SourceRecord(SourceItem s) => new
    {
        s.Source, s.Key, s.Revision, s.Hash, s.Path, s.FetchedAt, s.Run, s.Title, s.Parent, s.RevisedAt,
        s.Previous, s.ETag, s.Count, s.DataPath,
    };

    public static void Write(string root, QuestRunManifest manifest)
    {
        var current = QuestRunFacts.ReadFacts(Path.Combine(root, "facts.jsonl")).DistinctBy(f => f.Fact).ToList();
        var previous = QuestRunFacts.ReadFacts(manifest.PreviousFactsPath).DistinctBy(f => f.Fact).ToList();
        var decisionsPath = Path.Combine(root, "decisions.jsonl");
        var decisions = File.Exists(decisionsPath) ? QuestRunFacts.ReadFacts(decisionsPath).Where(f => f.Run <= manifest.Run).ToList() : [];
        // Current records replace their decision-log copy; all lists hold indices into this one version catalogue.
        var records = decisions.Concat(previous).Concat(current).GroupBy(f => (f.Fact, f.Run)).Select(g => g.Last()).ToList();
        var indices = records.Select((f, i) => (Key: (f.Fact, f.Run), Index: i)).ToDictionary(x => x.Key, x => x.Index);
        var manifests = new List<QuestRunManifest>();
        var runs = Path.Combine(root, "runs");
        if (Directory.Exists(runs))
            foreach (var path in Directory.EnumerateFiles(runs, "manifest.json", SearchOption.AllDirectories))
                if (int.TryParse(Path.GetFileName(Path.GetDirectoryName(path)), out var number) && number < manifest.Run
                    && JsonSerializer.Deserialize<QuestRunManifest>(File.ReadAllText(path), QuestRunReader.Json) is { } run)
                    manifests.Add(run);
        manifests.Add(manifest);
        manifests.Sort((a, b) => a.Run.CompareTo(b.Run));
        var sourceLog = Path.Combine(root, "sources.jsonl");
        var changes = File.Exists(sourceLog) ? File.ReadLines(sourceLog).Where(l => l.Length > 0)
            .Select(l => JsonSerializer.Deserialize<SourceItem>(l, QuestRunReader.Json)!).Where(s => s.Run <= manifest.Run).ToList() : [];
        var currentIds = current.Select(f => f.Fact).ToHashSet(StringComparer.Ordinal);
        var changed = current.Count(f => f.Run == manifest.Run) + previous.Count(f => !currentIds.Contains(f.Fact));
        var open = current.Count(Open);
        // Notes are the reader's only failure signal today; offline/cache notices alone are not failed reads.
        var warnings = manifest.Notes.Where(n => n.Contains("could not refresh", StringComparison.Ordinal)
            || n.Contains("not cached", StringComparison.Ordinal) || n.Contains("no cached", StringComparison.Ordinal)
            || n.Contains("database not found", StringComparison.Ordinal)).Distinct().ToList();
        var runFacts = manifests.ToDictionary(m => m.Run, m => m.Run == manifest.Run ? current
            : m.FactsPath is { } path && File.Exists(path) ? QuestRunFacts.ReadFacts(path).DistinctBy(f => f.Fact).ToList() : null);
        var sync = manifest.Sync;
        var syncRows = QuestRunSync.Read(sync);
        var data = new
        {
            run = manifest.Run, dataRoot = Path.GetDirectoryName(root), startedAt = manifest.StartedAt, manifest.GameVersion, manifest.ParserVersion, manifest.RulesVersion,
            manifest.Offline, manifest.DurationSeconds, manifest.Requests,
            current = current.Select(f => indices[(f.Fact, f.Run)]), previous = previous.Select(f => indices[(f.Fact, f.Run)]),
            records = records.Select(Fact), sources = manifest.Items.Select(SourceRecord), sourceChanges = changes.Select(SourceRecord),
            notes = manifest.Notes, warnings, manifest.TrackRecord, manifest.TrackRecordTotal,
            sync = sync is null ? null : new
            {
                sync.Available, sync.Reused, sync.Hash, sync.Stores, sync.Compared, sync.Agreed,
                sync.StoredDifferences, sync.ResetDifferences, sync.ResetEvents, sync.Resets, sync.Excluded, sync.Notes,
                differences = syncRows,
            },
            runs = manifests.Select(m => new
            {
                m.Run, m.StartedAt, m.GameVersion, m.ParserVersion, m.RulesVersion, m.Offline, m.DurationSeconds, m.Requests,
                m.DataRequests, m.WikiIndexRequests, m.WikiPageRequests, m.JudgementsAsked, m.JudgementsReplayed,
                m.FactsExtracted, m.FactsCarried, m.FactsChanged, m.FactCounts, m.TrackRecord, m.Notes,
                manifest = Path.Combine("runs", m.Run.ToString(System.Globalization.CultureInfo.InvariantCulture), "manifest.json"),
                standing = runFacts[m.Run]?.Count(f => f.Correction == "set"),
                open = runFacts[m.Run]?.Count(Open),
                sources = m.Items.GroupBy(s => s.Source).Select(g => new
                {
                    source = g.Key, items = g.Count(), firstRead = changes.Count(s => s.Run == m.Run && s.Source == g.Key && s.Previous is null),
                    changed = changes.Count(s => s.Run == m.Run && s.Source == g.Key && s.Previous is not null),
                }),
            }),
        };
        // The default JSON encoder escapes '<', including '</script>' in an untrusted quest name or fact value.
        var json = JsonSerializer.Serialize(data, QuestRunReader.Json);
        var warningLabel = warnings.Count == 1 ? "source warning" : "source warnings";
        var headline = $"{changed} changed · {open} waiting · {warnings.Count} {warningLabel} · publishing not produced yet";
        var brokenAnswer = sync is null ? warnings.Count + " " + warningLabel
            : $"{sync.StoredDifferences} stored · {sync.ResetDifferences} reset drift";
        var brokenDetail = sync is null ? "Recorded missing or failed reads. Sync checks not produced yet."
            : $"{warnings.Count} {warningLabel} · {sync.ResetEvents} resets · {sync.Excluded.Count} cannot be followed · {sync.Notes.Count} sync notes."
                + (sync.Available ? "" : " Log comparison skipped.");
        var html = new StringBuilder("<!doctype html>\n<html lang=\"en\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\">")
            .Append("<title>Shturmap · Quest check · Run ").Append(manifest.Run).Append("</title><style>").Append(Style)
            .Append("</style></head><body><div class=\"shell\"><div class=\"app\"><header class=\"masthead\"><div class=\"brand\">SHTURMAP <span>Developer / Quest data check</span></div><span class=\"badge\">Run ")
            .Append(manifest.Run).Append("</span></header><div class=\"app-grid\"><nav class=\"toc\" aria-label=\"Report contents\"><div class=\"eyebrow\">Contents</div><div id=\"navlinks\"></div><p class=\"navnote\">A saved report.<br>Review in the developer window, or copy a command.</p></nav><main>")
            .Append("<section id=\"overview\" class=\"section\"><div class=\"eyebrow\">Quest check · Run ").Append(manifest.Run)
            .Append("</div><h1 class=\"answer-headline\">").Append(WebUtility.HtmlEncode(headline)).Append("</h1><p id=\"metadata\" class=\"subtitle\"></p><div class=\"summary\">")
            .Append(Question("changes", "Did anything change?", changed.ToString(), "Distinct facts with a changed result, rule or source value."))
            .Append(Question("open", "Waiting for me?", open.ToString(), "Open facts and owner answers whose sources changed."))
            .Append(Question(sync is null ? "sources" : "sync", "Anything broken?", brokenAnswer, brokenDetail))
            .Append(Question("open", "Can I publish?", "Not produced yet", "No corrections draft or publication check. Open facts retain their values."))
            .Append("</div><div id=\"inventory\" class=\"strip\"></div><p class=\"source-note\">This snapshot stays as recorded after an answer. Run quest-run again for a new report.</p></section><div id=\"sections\"></div><p class=\"footer\">Values, ids and names only. No wiki page bodies, source payloads or player times.</p></main></div></div></div><div id=\"toast\" role=\"status\" hidden></div>")
            .Append("<script id=\"run-data\" type=\"application/json\">").Append(json).Append("</script><script>").Append(Script).Append("</script></body></html>");
        Directory.CreateDirectory(Path.Combine(root, "report"));
        File.WriteAllText(Path.Combine(root, "report", "index.html"), html.ToString(), new UTF8Encoding(false));
    }

    private static string Question(string target, string label, string answer, string detail) =>
        $"<button data-go=\"{target}\"><span class=\"label\">{label}</span><strong>{answer}</strong><small>{detail}</small></button>";
}
