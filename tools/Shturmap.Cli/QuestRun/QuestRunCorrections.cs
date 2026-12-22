using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

internal sealed record CorrectionsSummary(Dictionary<string, int> Kinds, int Added, int Changed, int Retired, int Converged, int Quests = 0);
internal sealed record CorrectionsDraft(string Json, string Diff, CorrectionsSummary Summary)
{
    public int Added => Summary.Added;
    public int Changed => Summary.Changed;
    public int Retired => Summary.Retired;
}

/// <summary>S9 publishes typed facts only. Current rules decide the draft; the published file labels the diff.</summary>
internal static class QuestRunCorrections
{
    private sealed record Change(string Status, string Reason, JsonObject Entry);

    private static string? Kind(string kind) => kind switch
    {
        WikiCompare.MinLevel => "minLevel", WikiCompare.UnlockedBy => "unlockedBy", WikiCompare.Keys => "neededKeys",
        WikiCompare.HandOverCount => "count", WikiCompare.HandOverFir => "foundInRaid", WikiCompare.Maps => "maps",
        WikiCompare.HandOverItem => "handOverItem", _ => null,
        // Kappa uses tarkov.dev's marks; Lightkeeper waits for added quests (slice 7). Zones are slice 5.
    };

    public static string? RepositoryRoot()
    {
        foreach (var start in new[] { Environment.CurrentDirectory, AppContext.BaseDirectory })
            for (var dir = new DirectoryInfo(start); dir is not null; dir = dir.Parent)
                if (File.Exists(Path.Combine(dir.FullName, "Shturmap.slnx")))
                    return dir.FullName;
        return null;
    }

    /// <summary>The run's tarkov.dev tasks as the app loads them, by mode and id.</summary>
    internal static Dictionary<string, IReadOnlyDictionary<string, ApiTask>> Loaded(QuestRunManifest manifest)
    {
        var loaded = new Dictionary<string, IReadOnlyDictionary<string, ApiTask>>();
        var json = new JsonSerializerOptions(QuestRunReader.Json) { NumberHandling = JsonNumberHandling.AllowReadingFromString };
        foreach (var mode in new[] { "pve", "regular" })
        {
            var source = manifest.Items.FirstOrDefault(i => i.Source == "tarkov.dev" && i.Key == mode + "/tasks");
            if (source is null)
                continue;
            var raw = JsonNode.Parse(QuestRunFacts.ReadSource(source));
            loaded[mode] = QuestRunFacts.Entries(raw?["data"]?["tasks"]).Select(t => t.Deserialize<ApiTask>(json)!)
                .ToDictionary(t => t.Id, StringComparer.Ordinal);
        }
        return loaded;
    }

    public static CorrectionsDraft Write(string runFolder, QuestRunManifest manifest, IEnumerable<QuestFact> facts)
    {
        var loaded = Loaded(manifest);
        var repository = RepositoryRoot();
        var published = repository is null ? null : Path.Combine(repository, "data", "quest-corrections.json");
        var list = facts as IReadOnlyList<QuestFact> ?? facts.ToList();
        var read = QuestRunWikiRead.Of(published is not null && File.Exists(published) ? File.ReadAllText(published) : null);
        var wikiQuests = QuestRunPictures.Quests(manifest, list, read);
        var mapNames = QuestRunPictures.MapNames(manifest);
        List<JsonObject>? quests = null;
        if (QuestRunFacts.StorySource(manifest) is { } spt)
        {
            var story = QuestRunSpt.Read(spt.Path, spt.Hash, QuestRunFacts.MapIds(manifest));
            var zones = QuestRunStory.ReadZones(manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones")?.DataPath);
            quests = QuestRunStory.Entries(story, list, zones, QuestRunFacts.TraderIds(manifest), wikiQuests, QuestRunStory.ReadItemPlaces(manifest));
            // The maps reviews read in the wiki's guides, from the published file (docs/QUESTVIEW.md, "Story sources").
            if (published is not null && File.Exists(published))
                manifest.Notes.AddRange(QuestRunStoryReview.Carry(quests, QuestCorrections.Parse(File.ReadAllText(published)).Quests));
            var open = QuestRunStoryReview.Open(quests);
            manifest.Counts["story objectives without a map or a reviewed reason"] = open.Count;
            manifest.Notes.AddRange(open.Select(o => $"story, no map: {o.Name}: {o.Type} {o.Objective}"));
            var parts = quests.Where(q => q["chapter"] is not null).ToList();
            manifest.Counts["story parts without a map"] = parts.Count(q => !q["objectives"]!.AsArray().Any(o => o!["maps"] is JsonArray { Count: > 0 }));
            manifest.Counts["story parts without a place"] = parts.Count(q => !q["objectives"]!.AsArray().Any(o => o!["place"] is JsonObject || o["possibleLocations"] is JsonArray { Count: > 0 }));
        }
        // The raid briefs and the pictures, from the answers the run's snapshot counts (docs/QUESTVIEW.md §9, §10).
        var book = QuestRunJudge.Read(manifest);
        var (site, credits) = QuestRunPictures.Credits(manifest);
        var briefs = QuestRunBriefs.Records(wikiQuests, book, site, mapNames);
        QuestRunBriefs.KeepMaps(briefs, published is not null && File.Exists(published) ? File.ReadAllText(published) : null);
        var pictures = QuestRunPictures.Records(QuestRunPictures.Place(wikiQuests, book, mapNames, read, quests), site, credits);
        var starts = QuestRunPictures.Records(QuestRunPictures.Starts(wikiQuests, mapNames), site, credits);
        var keys = QuestRunKeys.Corrections(wikiQuests, loaded, QuestRunPictures.ItemNames(manifest), read);
        // What was read by hand on the pages, while its sections stay as they were.
        var (holding, dropped) = read.Against(QuestRunWikiLeftOut.Pages(manifest, wikiQuests).ToDictionary(p => p.Page, p => p.Sections));
        manifest.Notes.AddRange(dropped);
        // The keys a review read a story objective needs; a trader quest's are corrections of tarkov.dev's.
        foreach (var o in (quests ?? []).SelectMany(q => (q["objectives"] as JsonArray ?? []).OfType<JsonObject>()))
            if (holding.FirstOrDefault(r => r["keys"] is not null && r["objective"]!.GetValue<string>() == o["id"]!.GetValue<string>())?["keys"] is { } needed)
                o["keys"] = needed.DeepClone();
        keys.AddRange(PictureMaps(wikiQuests, loaded, pictures));
        // The parts under ids of ours are carried over from the published file; their spots are found anew.
        var ours = read.Parts.ToList();
        foreach (var o in ours.SelectMany(p => p["objectives"]!.AsArray().OfType<JsonObject>()))
            o.Remove("possibleLocations");
        var (traders, locks) = QuestRunSpots.Read(manifest);
        manifest.Notes.AddRange(QuestRunSpots.Fill([.. quests ?? [], .. ours],
            QuestRunStory.ReadZones(manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones")?.DataPath), traders, locks, pictures, new(holding)));
        var draft = Build(manifest.Run, list, loaded, published is not null && File.Exists(published) ? File.ReadAllText(published) : null, quests,
            briefs, pictures, holding, keys, ours, starts);
        File.WriteAllText(Path.Combine(runFolder, "corrections.draft.json"), draft.Json, new UTF8Encoding(false));
        File.WriteAllText(Path.Combine(runFolder, "corrections.diff.txt"), draft.Diff, new UTF8Encoding(false));
        manifest.Corrections = draft.Summary;
        return draft;
    }

    /// <summary>The map of a trader quest's objective tarkov.dev gives none, where every picture its page shows of it was
    /// taken on one map (docs/QUESTVIEW.md §23). Not for an item found in raid, of which a picture shows only one spot, nor
    /// for what is done with a trader.</summary>
    internal static List<JsonObject> PictureMaps(IEnumerable<WikiQuest> quests, IReadOnlyDictionary<string, IReadOnlyDictionary<string, ApiTask>> loaded, IReadOnlyList<JsonObject> pictures)
    {
        var shown = pictures.ToLookup(p => p["objective"]!.GetValue<string>(), p => p["map"]?.GetValue<string>(), StringComparer.Ordinal);
        return [.. quests.Where(q => !q.Story).SelectMany(quest => loaded.OrderBy(l => l.Key, StringComparer.Ordinal)
            .SelectMany(mode => (mode.Value.GetValueOrDefault(quest.Id)?.Objectives ?? [])
                .Where(o => o is { FoundInRaid: false, Maps: null or { Count: 0 }, Zones: null or { Count: 0 }, PossibleLocations: null or { Count: 0 } }
                    && o.Type is "findItem" or "findQuestItem" or "visit" or "plantItem" or "plantQuestItem" or "mark" or "useItem" or "extract")
                .Where(o => shown[o.Id].Distinct().ToList() is [not null])
                .Select(o => new JsonObject
                {
                    ["quest"] = quest.Id, ["objective"] = o.Id, ["kind"] = "maps", ["value"] = new JsonArray(shown[o.Id].First()), ["was"] = new JsonArray(),
                    ["by"] = "wiki", ["wiki"] = quest.Rev, ["modes"] = new JsonArray(mode.Key),
                })))];
    }

    public static CorrectionsDraft Build(int run, IEnumerable<QuestFact> current,
        IReadOnlyDictionary<string, IReadOnlyDictionary<string, ApiTask>> loaded, string? published = null,
        IReadOnlyList<JsonObject>? quests = null, IReadOnlyList<JsonObject>? briefs = null, IReadOnlyList<JsonObject>? pictures = null,
        IReadOnlyList<JsonObject>? wikiRead = null, IReadOnlyList<JsonObject>? keys = null, IReadOnlyList<JsonObject>? parts = null, IReadOnlyList<JsonObject>? starts = null)
    {
        var facts = current.OrderBy(f => f.Fact, StringComparer.Ordinal).ToList();
        var entries = (keys ?? []).ToList();
        var notes = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var fact in facts)
        {
            if (fact.Rule == "R5 open")
            {
                notes.Add($"{fact.Kind}: open, not shipped ({fact.Fact})");
                continue;
            }
            if (fact.Kind is WikiCompare.Loyalty or WikiCompare.LoyaltyQuests)
            {
                notes.Add($"{fact.Kind}: not shipped ({fact.Fact})");
                continue;
            }
            // A game box picking another zone than tarkov.dev's pairing of a wiki map's mark: a rule decision the
            // draft names; zones have no corrections kind yet, so it is not shipped.
            if (fact.Kind == QuestRunMaps.Kind && fact.Rule == "R2 game files" && fact.Correction == "set")
            {
                notes.Add($"{fact.Kind}: R2 game files: the game's box of zone {fact.Result.Value?["zone"]} holds the wiki's mark {fact.Target} "
                    + $"({fact.Values.Wiki?.Display}); tarkov.dev's nearest place is {fact.Values.TarkovDev?.Display}; not shipped: zones have no corrections kind yet ({fact.Fact})");
                continue;
            }
            var kind = Kind(fact.Kind);
            if (kind is null || fact.Rule is "R1 agree" or "R4 tarkov.dev")
                continue;
            if (!Decided(fact))
                continue;
            // A hand-over only the wiki has is one mark, keyed by its wiki line: the item fact carries the line's
            // count and found in raid.
            var line = fact.Kind.StartsWith("hand-over", StringComparison.Ordinal) && fact.Target is null ? LineOf(fact) : null;
            if (line is not null && kind != "handOverItem")
                continue;
            foreach (var mode in fact.Modes.Where(m => m is "pve" or "regular").Distinct().Order(StringComparer.Ordinal))
            {
                if (!loaded.TryGetValue(mode, out var tasks) || !tasks.TryGetValue(fact.Quest, out var task))
                    continue;
                var objective = fact.Target;
                if (kind == "maps" && objective is null && task.Objectives is { Count: 1 })
                    objective = task.Objectives[0].Id;
                var mark = kind == "maps" ? objective is null : fact.MarkOnly || fact.Alternatives;
                if (kind == "handOverItem" && (!mark || line is null))
                    continue; // Only wiki-only hand-overs are marks in v1; added objectives wait for slice 7.
                if (objective is not null && !(task.Objectives ?? []).Any(o => o.Id == objective))
                    continue;
                var value = Chosen(fact);
                if (line is not null && value is not null)
                {
                    var handOver = new JsonObject { ["items"] = Ordered(value) };
                    foreach (var (part, name) in new[] { (WikiCompare.HandOverCount, "count"), (WikiCompare.HandOverFir, "foundInRaid") })
                        if (facts.FirstOrDefault(f => f.Quest == fact.Quest && f.Kind == part && f.Target is null && LineOf(f) == line
                                && f.Modes.Contains(mode) && Decided(f)) is { } sibling && Chosen(sibling) is { } partValue)
                            handOver[name] = partValue.DeepClone();
                    value = handOver;
                }
                var was = QuestCorrections.ValueOf(task, kind, objective);
                if (value is null || QuestCorrections.Same(was, value))
                    continue;
                // An empty prerequisite list is the wiki's silence, never a correction (as ConflictingPages judges it): the
                // app would empty the quest's needs, Kappa's quest's among them.
                if (kind == "unlockedBy" && !mark && value is JsonArray { Count: 0 })
                {
                    notes.Add($"{fact.Kind}: an empty wiki list is silence, not shipped ({fact.Fact})");
                    continue;
                }
                if (!IsId(fact.Quest) || objective is not null && !IsId(objective) || !IdsOnly(kind, value))
                {
                    notes.Add($"{fact.Kind}: unresolved ids, not shipped ({fact.Fact})");
                    continue;
                }
                var entry = new JsonObject { ["quest"] = fact.Quest };
                if (objective is not null)
                    entry["objective"] = objective;
                if (line is { Length: > 0 })
                    entry["line"] = line;
                entry["kind"] = kind;
                if (mark)
                    entry["mark"] = true;
                entry[mark ? "other" : "value"] = Ordered(value);
                entry["was"] = Ordered(was);
                entry["by"] = fact.Result.By == "wiki" ? "wiki" : "shturmap";
                if (fact.Values.Wiki?.From["rev"] is { } revision)
                    entry["wiki"] = revision.DeepClone();
                entry["modes"] = new JsonArray(mode);
                entries.Add(entry);
            }
        }

        var old = published is null ? [] : Expand(QuestCorrections.Parse(published).Facts);
        var changes = new List<Change>();
        foreach (var entry in Sort(entries))
        {
            var sameTarget = old.Where(o => Key(o) == Key(entry)).ToList();
            var before = sameTarget.FirstOrDefault(o => SameValue(o, entry)) ?? sameTarget.FirstOrDefault();
            var fact = FindFact(facts, entry);
            var reason = fact?.Rule ?? "current decision";
            if (before is null)
                changes.Add(new("added", reason, entry));
            else
            {
                var was = entry["was"];
                var third = !QuestCorrections.Same(was, before["was"]) && !QuestCorrections.Same(was, Value(before));
                changes.Add(new(SameValue(before, entry) ? "kept" : "changed", third ? "decided again; " + reason : reason, entry));
                old.Remove(before);
            }
        }
        foreach (var entry in Sort(old))
        {
            var mode = entry["modes"]![0]!.GetValue<string>();
            var quest = entry["quest"]!.GetValue<string>();
            var kind = entry["kind"]!.GetValue<string>();
            var objective = entry["objective"]?.GetValue<string>();
            var task = loaded.GetValueOrDefault(mode)?.GetValueOrDefault(quest);
            var value = task is null ? null : QuestCorrections.ValueOf(task, kind, objective);
            var fact = FindFact(facts, entry);
            // Convergence only when a source moved: tarkov.dev no longer has was, or the wiki has a new revision. The
            // same sources read again by a new parser or rules version are no convergence.
            var tdMoved = !QuestCorrections.Same(value, entry["was"]);
            var wikiMoved = entry["wiki"]?.ToJsonString() != fact?.Values.Wiki?.From["rev"]?.ToJsonString();
            var reason = task is null || objective is not null && !(task.Objectives ?? []).Any(o => o.Id == objective) ? "target gone"
                : QuestCorrections.Same(value, Value(entry)) ? tdMoved ? "tarkov.dev now agrees" : "re-read: no longer a dispute"
                : fact?.Rule == "R1 agree" ? tdMoved || wikiMoved ? "the sources now agree" : "re-read: no longer a dispute"
                : fact?.Rule == "R4 tarkov.dev" ? wikiMoved ? "the wiki no longer gives a value" : "re-read: no longer a dispute"
                : fact?.Rule == "R5 open" ? "open until answered" : "decided again";
            changes.Add(new("retired", reason, entry));
        }
        var merged = Merge(entries);
        // A mode shared by both sources counts once when its published entry can be shared too.
        var groupedChanges = changes.GroupBy(c => c.Status + "|" + c.Reason + "|" + WithoutModes(c.Entry).ToJsonString())
            .Select(g => new Change(g.First().Status, g.First().Reason, Merge(g.Select(c => c.Entry)).Single())).ToList();
        // Added quests (the story chapters and their steps): one tarkov.dev's tasks now carry is left out.
        var added = new List<JsonObject>();
        var questChanges = new List<string>();
        var oldQuests = published is null ? [] : QuestCorrections.Parse(published).Quests
            .ToDictionary(q => q["id"]!.GetValue<string>(), StringComparer.Ordinal);
        foreach (var quest in quests ?? [])
        {
            var id = quest["id"]!.GetValue<string>();
            if (loaded.Values.Any(tasks => tasks.ContainsKey(id)))
            {
                questChanges.Add($"left out: quest {id}: tarkov.dev has it");
                continue;
            }
            added.Add(quest);
            questChanges.Add(!oldQuests.Remove(id, out var before) ? $"added: quest {id}"
                : JsonNode.DeepEquals(before, quest) ? "" : $"changed: quest {id}");
        }
        foreach (var id in oldQuests.Keys.Order(StringComparer.Ordinal))
            questChanges.Add($"retired: quest {id}: no longer in the draft");
        var summary = new CorrectionsSummary(merged.GroupBy(e => e["kind"]!.GetValue<string>())
            .ToDictionary(g => g.Key, g => g.Count()), groupedChanges.Count(c => c.Status == "added"),
            groupedChanges.Count(c => c.Status == "changed"), groupedChanges.Count(c => c.Status == "retired"),
            groupedChanges.Count(c => c.Status == "retired" && c.Reason == "tarkov.dev now agrees"), added.Count);
        var diff = new StringBuilder();
        diff.AppendLine(Summary(summary));
        foreach (var change in groupedChanges)
            diff.AppendLine($"{change.Status}: {Key(change.Entry)}: {change.Reason}; {change.Entry.ToJsonString()}");
        foreach (var change in questChanges.Where(c => c.Length > 0))
            diff.AppendLine(change);
        foreach (var note in notes)
            diff.AppendLine(note);
        diff.AppendLine($"raid briefs: {briefs?.Count ?? 0}; wiki pictures: {pictures?.Count ?? 0}, of where a chapter starts: {starts?.Count ?? 0}");
        // The story parts the wiki alone told of, until the run finds the game's own.
        var last = published is null ? null : QuestCorrections.Parse(published);
        var endings = (last?.StoryEndings ?? []).Select(e => e.DeepClone().AsObject()).ToList();
        var wikiParts = QuestRunWikiParts.Carry(parts ?? last?.WikiParts ?? [], quests, last?.Quests ?? [], out var replaced, endings);
        replaced.AddRange(QuestRunStoryEndings.Unplaced(endings, [.. added, .. wikiParts]).Select(p => $"story endings: part {p} is on no way; read the wiki's endings again"));
        foreach (var line in replaced)
            diff.AppendLine(line);
        var output = new StringBuilder();
        output.AppendLine($"{{\"format\":1,\"run\":{run.ToString(CultureInfo.InvariantCulture)},\"facts\":[");
        var keysOf = merged.ToLookup(f => f["kind"]!.GetValue<string>() == QuestRunKeys.Kind);
        var others = keysOf[false].ToList();
        for (var i = 0; i < others.Count; i++)
            output.AppendLine("  " + others[i].ToJsonString() + (i + 1 == others.Count ? "" : ","));
        output.AppendLine("],\"quests\":[");
        for (var i = 0; i < added.Count; i++)
            output.AppendLine("  " + added[i].ToJsonString() + (i + 1 == added.Count ? "" : ","));
        output.AppendLine("],\"retired\":[],\"briefs\":[");
        for (var i = 0; i < (briefs?.Count ?? 0); i++)
            output.AppendLine("  " + briefs![i].ToJsonString() + (i + 1 == briefs.Count ? "" : ","));
        output.AppendLine("],\"pictures\":[");
        for (var i = 0; i < (pictures?.Count ?? 0); i++)
            output.AppendLine("  " + pictures![i].ToJsonString() + (i + 1 == pictures.Count ? "" : ","));
        // Names for quest items tarkov.dev has none for are read by hand (story-review); the app uses one only while that holds.
        var readByHand = QuestRunWikiRead.Sorted(wikiRead ?? QuestRunWikiRead.Of(published).Records).ToList();
        foreach (var (section, records) in new[] { (QuestCorrections.StartPictures, starts ?? []), (QuestCorrections.ObjectiveKeys, (IReadOnlyList<JsonObject>)keysOf[true].ToList()), ("itemNames", last?.ItemNames ?? []), ("wikiParts", wikiParts), ("storyEndings", endings),
            (QuestRunWikiRead.Section, (IReadOnlyList<JsonObject>)readByHand) })
        {
            if (records.Count == 0)
                continue;
            output.AppendLine($"],\"{section}\":[");
            for (var i = 0; i < records.Count; i++)
                output.AppendLine("  " + records[i].ToJsonString() + (i + 1 == records.Count ? "" : ","));
        }
        output.AppendLine("]}");
        // Validate the complete draft before writing it. A bad value must never become a partial overlay.
        QuestCorrections.Parse(output.ToString());
        return new(output.ToString(), diff.ToString(), summary);
    }

    private static QuestFact? FindFact(List<QuestFact> facts, JsonObject entry) => facts.FirstOrDefault(f =>
        f.Quest == entry["quest"]!.GetValue<string>() && Kind(f.Kind) == entry["kind"]!.GetValue<string>()
        && f.Modes.Contains(entry["modes"]![0]!.GetValue<string>())
        && (f.Target == entry["objective"]?.GetValue<string>() || f.Kind == WikiCompare.Maps)
        && (entry["line"] is not { } line || f.Target is null && LineOf(f) == line.GetValue<string>()));

    private static bool Decided(QuestFact f) => f.Rule is "R0 owner" or "R2 history" or "R3 wiki" && f.Correction != "none";

    // The rules keep the loaded value in Result for marks; recover the chosen source's typed value.
    private static JsonNode? Chosen(QuestFact f) => f.Correction == "mark only" ? f.Result.By switch
    {
        "owner" => f.Values.Owner?.Value,
        "wiki" or "history" => f.Values.Wiki?.Value,
        _ => f.Result.Value,
    } : f.Result.Value;

    // The fact key's target part: a wiki-only hand-over's line key (quest|kind|target|mode).
    private static string LineOf(QuestFact f) => f.Fact.Split('|') is { Length: > 2 } parts ? parts[2] : "";

    private static bool IsId(string id) => id.Length == 24 && id.All(c => c is >= '0' and <= '9' or >= 'a' and <= 'f');
    private static bool IdsOnly(string kind, JsonNode value) => kind is not ("unlockedBy" or "neededKeys" or "maps" or "handOverItem")
        || (kind == "handOverItem" ? value["items"] : value) is JsonArray array && array.All(n =>
            (kind == "unlockedBy" ? n is JsonArray { Count: 2 } pair ? pair[0] : null : n) is JsonValue v
                && v.TryGetValue<string>(out var id) && IsId(id));
    private static JsonNode? Ordered(JsonNode? value) => value is JsonArray array
        ? new JsonArray([.. array.DistinctBy(n => n?.ToJsonString()).OrderBy(n => n?.ToJsonString(), StringComparer.Ordinal).Select(n => n?.DeepClone())])
        : value?.DeepClone();

    private static JsonNode? Value(JsonObject entry) => entry[entry["mark"]?.GetValue<bool>() == true ? "other" : "value"];
    private static bool SameValue(JsonObject a, JsonObject b) => (a["mark"]?.GetValue<bool>() == true) == (b["mark"]?.GetValue<bool>() == true)
        && QuestCorrections.Same(Value(a), Value(b));
    private static string Key(JsonObject entry) => entry["kind"] + "|" + entry["quest"] + "|" + entry["objective"] + "|" + entry["line"] + "|" + entry["modes"]!.ToJsonString();
    private static IEnumerable<JsonObject> Sort(IEnumerable<JsonObject> entries) => entries
        .OrderBy(e => e["kind"]!.GetValue<string>(), StringComparer.Ordinal)
        .ThenBy(e => e["quest"]!.GetValue<string>(), StringComparer.Ordinal)
        .ThenBy(e => e["objective"]?.GetValue<string>(), StringComparer.Ordinal)
        .ThenBy(e => e["line"]?.GetValue<string>(), StringComparer.Ordinal)
        .ThenBy(e => e.ToJsonString(), StringComparer.Ordinal);
    private static JsonObject WithoutModes(JsonObject entry)
    {
        var copy = (JsonObject)entry.DeepClone();
        copy.Remove("modes");
        return copy;
    }
    private static List<JsonObject> Merge(IEnumerable<JsonObject> entries) => Sort(entries
        .GroupBy(e => WithoutModes(e).ToJsonString()).Select(g =>
        {
            var entry = WithoutModes(g.First());
            entry["modes"] = new JsonArray([.. g.SelectMany(e => e["modes"]!.AsArray()).Select(m => m!.GetValue<string>())
                .Distinct().Order(StringComparer.Ordinal).Select(m => (JsonNode)JsonValue.Create(m)!)]);
            return entry;
        })).ToList();
    private static List<JsonObject> Expand(IEnumerable<JsonObject> entries) => entries.SelectMany(e =>
        (e["modes"] as JsonArray ?? new JsonArray("pve", "regular")).Select(m =>
        {
            var copy = WithoutModes(e);
            copy["modes"] = new JsonArray(m!.GetValue<string>());
            return copy;
        })).ToList();

    public static string Summary(CorrectionsSummary summary) => "quest corrections: "
        + (summary.Kinds.Count == 0 ? "0 entries" : string.Join(", ", summary.Kinds.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => $"{k.Key} {k.Value}")))
        + $"; added {summary.Added}, changed {summary.Changed}, retired {summary.Retired}, convergence {summary.Converged}"
        + (summary.Quests > 0 ? $"; added quests {summary.Quests}" : "");

    public static CorrectionsSummary Publish(string dataRoot, string destination)
    {
        var runs = Path.Combine(dataRoot, "quest-run", "runs");
        var number = Directory.Exists(runs) ? Directory.GetDirectories(runs).Select(Path.GetFileName)
            .Select(n => int.TryParse(n, out var v) ? v : 0).Where(v => v > 0).DefaultIfEmpty().Max() : 0;
        if (number == 0)
            throw new InvalidOperationException("No quest-run draft exists.");
        var folder = Path.Combine(runs, number.ToString(CultureInfo.InvariantCulture));
        var manifestPath = Path.Combine(folder, "manifest.json");
        var draftPath = Path.Combine(folder, "corrections.draft.json");
        if (!File.Exists(manifestPath))
            throw new InvalidOperationException("The newest run has not finished.");
        var manifest = JsonSerializer.Deserialize<QuestRunManifest>(File.ReadAllText(manifestPath), QuestRunReader.Json);
        if (manifest is not { Finished: true, Corrections: not null } || manifest.Run != number)
            throw new InvalidOperationException("The newest run has not finished.");
        if (!File.Exists(draftPath))
            throw new InvalidOperationException("The newest run has no corrections draft.");
        var text = File.ReadAllText(draftPath);
        if (QuestCorrections.Parse(text).Run != number)
            throw new InvalidOperationException("The draft is not from the newest run.");
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(destination))!);
        // A review applied to the published file gave it a run number of its own: the draft after it goes above, or an
        // app would keep the older of the two.
        if (File.Exists(destination) && File.ReadAllText(destination) is var before && before != text && QuestCorrections.Parse(before).Run is var last && last >= number)
            File.WriteAllText(destination, QuestRunStoryReview.WithRun(text, last + 1), new UTF8Encoding(false));
        else
            File.Copy(draftPath, destination, overwrite: true);
        return manifest.Corrections;
    }
}
