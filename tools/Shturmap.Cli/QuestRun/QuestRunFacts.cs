using System.Globalization;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>S6 and S8 read only the inputs named by the manifest. No HTTP, database or game access.</summary>
internal static class QuestRunFacts
{
    public const int ParserVersion = 5;

    internal static string ReadSource(SourceItem item)
    {
        if (!item.Path.EndsWith(".gz", StringComparison.Ordinal))
            return File.ReadAllText(item.Path);
        using var gzip = new GZipStream(File.OpenRead(item.Path), CompressionMode.Decompress);
        using var reader = new StreamReader(gzip);
        return reader.ReadToEnd();
    }

    internal static List<QuestFact> ReadFacts(string? path) => path is not null
        ? File.ReadLines(path).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<QuestFact>(l, QuestRunReader.Json)!).ToList() : [];

    public static List<QuestFact> Process(string root, QuestRunManifest manifest, QuestRunManifest? previous, bool replay = false)
    {
        // Facts files written before repeated wiki rows got numbered keys can hold a key twice; the first one stands.
        var old = ReadFacts(manifest.PreviousFactsPath).DistinctBy(f => f.Fact).ToDictionary(f => f.Fact, StringComparer.Ordinal);
        var facts = new List<QuestFact>();
        var answers = QuestRunOwner.Read(manifest);
        var pages = manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith("page:", StringComparison.Ordinal))
            .ToDictionary(i => long.Parse(i.Key[5..], CultureInfo.InvariantCulture));
        // Lazy page parsing is shared across both modes, but an unchanged quest can use its retained source values.
        var parsed = new Dictionary<long, WikiQuestPage>();
        WikiQuestPage Page(long id)
        {
            if (!parsed.TryGetValue(id, out var page))
            {
                var source = JsonSerializer.Deserialize<WikiPageSource>(ReadSource(pages[id]))!;
                parsed[id] = page = WikiText.Read(source.Content);
            }
            return page;
        }
        var histories = manifest.Items.Where(i => i.Source == "history").SelectMany(item =>
                File.ReadLines(item.Path).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<HistoryRow>(l, QuestRunReader.Json)!)
                    .Where(r => item.Key == "db:" + r.Database))
            .GroupBy(r => (r.Database, r.Mode)).Select(g => (g.Key.Mode, History: new QuestHistory(g.Select(r =>
                (r.Quest, r.State, DateTime.Parse(r.At, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime()))))).ToList();

        Catalogue? storyCat = null;
        JsonNode? storyTasks = null;
        IReadOnlyDictionary<string, string> storyTexts = new Dictionary<string, string>();
        // The zones tarkov.dev's objectives name, by map: no zone judgement offers them.
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var mode in new[] { "pve", "regular" })
        {
            var inputs = manifest.Items.Where(i => i.Source == "tarkov.dev" && !i.Key.Contains("/task:")).ToDictionary(i => i.Key);
            JsonNode? Data(string name) => inputs.TryGetValue(mode + "/" + name, out var item) ? JsonNode.Parse(ReadSource(item)) : null;
            if (!inputs.TryGetValue(mode + "/tasks", out var tasksSource))
                continue;
            var raw = Data("tasks");
            var taskTexts = Texts(Data("tasks_en"));
            var quests = Entries(raw?["data"]?["tasks"]).Select(t => TdQuest.FromJson(t,
                JsonTranslator.Text(t["name"]?.GetValue<string>() ?? t["id"]!.GetValue<string>(), taskTexts),
                (t["objectives"] as JsonArray ?? []).OfType<JsonObject>().Where(o => o["id"] is not null && o["description"] is not null)
                    .DistinctBy(o => o["id"]!.GetValue<string>()).ToDictionary(o => o["id"]!.GetValue<string>(),
                        o => JsonTranslator.Text(o["description"]!.GetValue<string>(), taskTexts)))).OrderBy(q => q.Id, StringComparer.Ordinal).ToList();
            var itemTexts = Texts(Data("items_en"));
            var knownKeys = quests.SelectMany(q => q.NeededKeys).ToHashSet();
            var items = itemTexts.Where(kv => kv.Key.EndsWith(" Name", StringComparison.Ordinal)).Select(kv =>
            {
                var id = kv.Key[..^5];
                return new TdItem(id, kv.Value, itemTexts.GetValueOrDefault(id + " ShortName"), null,
                    knownKeys.Contains(id) || kv.Value.EndsWith(" key", StringComparison.OrdinalIgnoreCase) || kv.Value.EndsWith(" keycard", StringComparison.OrdinalIgnoreCase));
            }).ToList();
            var mapTexts = Texts(Data("maps_en"));
            var maps = Entries(Data("maps")?["data"]?["maps"]).ToDictionary(m => m["id"]!.GetValue<string>(),
                m => TdQuest.WikiTitleOf(m["wiki"]?.GetValue<string>()) ?? JsonTranslator.Text(m["name"]?.GetValue<string>() ?? m["id"]!.GetValue<string>(), mapTexts));
            var traderTexts = Texts(Data("traders_en"));
            var traders = Traders(Data("traders")).ToDictionary(t => t["id"]!.GetValue<string>(),
                t => JsonTranslator.Text(t["name"]?.GetValue<string>() ?? t["id"]!.GetValue<string>(), traderTexts));
            var questItems = Entries(raw?["data"]?["questItems"]).Where(q => q["id"] is not null).ToDictionary(q => q["id"]!.GetValue<string>(),
                q => JsonTranslator.Text(q["name"]?.GetValue<string>() ?? q["id"]!.GetValue<string>(), taskTexts));
            var cat = new Catalogue(quests, items, maps, traders, questItems);
            if (storyCat is null)
                (storyCat, storyTasks, storyTexts) = (cat, raw, taskTexts);
            foreach (var task in Entries(raw?["data"]?["tasks"]))
                foreach (var objective in (task["objectives"] as JsonArray ?? []).OfType<JsonObject>())
                    foreach (var zone in (objective["zones"] as JsonArray ?? []).OfType<JsonObject>())
                        if (zone["id"] is JsonValue id && zone["map"] is JsonValue map)
                            named.Add(map.GetValue<string>() + "|" + id.GetValue<string>());
            // Name resolution and reverse prerequisites are dependencies of extraction too.
            var catalogueHash = QuestRunReader.Hash(JsonSerializer.Serialize(new
            {
                quests = quests.Select(q => new { q.Id, q.Name, q.WikiTitle }), items, maps, traders,
                texts = inputs.Where(kv => kv.Key.StartsWith(mode + "/", StringComparison.Ordinal) && kv.Key != mode + "/tasks")
                    .OrderBy(kv => kv.Key, StringComparer.Ordinal).Select(kv => new { kv.Key, kv.Value.Hash }),
            }, QuestRunReader.Json));
            foreach (var q in quests)
            {
                var revision = manifest.WikiIndex?.Revisions.FirstOrDefault(r =>
                    string.Equals(r.Asked, q.WikiTitle, StringComparison.OrdinalIgnoreCase) || string.Equals(r.Title, q.WikiTitle, StringComparison.OrdinalIgnoreCase));
                var source = revision is not null ? pages.GetValueOrDefault(revision.PageId) : null;
                var candidates = old.Values.Where(f => f.Quest == q.Id && f.Modes.SequenceEqual(new[] { mode })).ToList();
                var dependencies = candidates.FirstOrDefault()?.Dependencies ?? [];
                string ExtractionFor(List<string> titles) => QuestRunReader.Hash(JsonSerializer.Serialize(new
                {
                    q.Fingerprint, revision = source?.Revision, page = source?.Key, ParserVersion, catalogueHash,
                    reverse = cat.RequiredBy(q.Id).Order(StringComparer.Ordinal).Select(id => new { id, cat.Quests[id].Requires }),
                    variants = cat.Variants(q.Id).Select(id => cat.Quests[id].Fingerprint),
                    pages = titles.Select(title => manifest.WikiIndex?.Revisions.FirstOrDefault(r =>
                        string.Equals(r.Asked, title, StringComparison.OrdinalIgnoreCase) || string.Equals(r.Title, title, StringComparison.OrdinalIgnoreCase)))
                        .Select(r => r is not null && pages.TryGetValue(r.PageId, out var item) ? new { item.Key, item.Revision } : null),
                }, QuestRunReader.Json));
                var extraction = ExtractionFor(dependencies);
                var kept = candidates.Where(f => f.Extraction == extraction).ToList();
                List<QuestFact> extracted;
                if (!replay && (previous is null || previous.ParserVersion == manifest.ParserVersion) && kept.Count > 0)
                {
                    // Clone: the old state must stay intact for comparison and convergence tallies.
                    extracted = JsonSerializer.Deserialize<List<QuestFact>>(JsonSerializer.Serialize(kept, QuestRunReader.Json), QuestRunReader.Json)!;
                    manifest.FactsCarried += extracted.Count;
                }
                else
                {
                    var page = source is null ? WikiText.Read("") : Page(revision!.PageId);
                    var relatedPages = new Dictionary<string, WikiQuestPage>(StringComparer.OrdinalIgnoreCase);
                    foreach (var next in page.LeadsTo.Select(cat.QuestByTitle).OfType<string>())
                    {
                        var title = cat.Quests[next].WikiTitle;
                        var other = manifest.WikiIndex?.Revisions.FirstOrDefault(r => string.Equals(r.Asked, title, StringComparison.OrdinalIgnoreCase)
                            || string.Equals(r.Title, title, StringComparison.OrdinalIgnoreCase));
                        if (title is not null && other is not null && pages.ContainsKey(other.PageId))
                            relatedPages[title] = Page(other.PageId);
                    }
                    dependencies = page.Previous.Select(p => p.Title).Concat(page.LeadsTo).Distinct(StringComparer.OrdinalIgnoreCase).Order(StringComparer.Ordinal).ToList();
                    extraction = ExtractionFor(dependencies);
                    extracted = Extract(q, page, cat, mode, tasksSource, source, extraction, dependencies, relatedPages);
                    manifest.FactsExtracted += extracted.Count;
                }
                foreach (var f in extracted)
                {
                    if (f.Values.TarkovDev is { } tdValue)
                        f.Values.TarkovDev = tdValue with { From = new JsonObject { ["file"] = tasksSource.Key, ["sha"] = tasksSource.Hash, ["fingerprint"] = q.Fingerprint } };
                    f.Notes.RemoveAll(n => n == "owner answer retired: sources now agree");
                    f.Values.History = Judge(f, histories.Where(h => string.Equals(h.Mode, mode == "pve" ? "Pve" : "Pvp", StringComparison.OrdinalIgnoreCase))
                        .Select(h => h.History), cat);
                    f.Values.Owner = null;
                    f.Values.WikiConflicts = ConflictingPages(f, cat, manifest, pages, Page);
                    f.PagesContradict = f.Values.WikiConflicts.Count > 0;
                    f.Notes.RemoveAll(n => n == "wiki pages contradict each other");
                    if (f.PagesContradict)
                        f.Notes.Add("wiki pages contradict each other");
                    QuestRunOwner.Apply(f, answers, old.GetValueOrDefault(f.Fact), cat);
                    facts.Add(QuestRunRules.Decide(f));
                }
            }
            facts.AddRange(QuestRunGame.Facts(manifest, mode, raw!, cat, answers, old));
        }
        var book = QuestRunJudge.Read(manifest);
        facts.AddRange(QuestRunMaps.Facts(manifest, book).Select(QuestRunRules.Decide));
        var marks = QuestRunMaps.Marks(manifest).Where(m => m.Story).ToList();
        if (StorySource(manifest) is { } spt && storyCat is not null)
        {
            var story = QuestRunSpt.Read(spt.Path, spt.Hash, MapIds(manifest));
            var members = manifest.WikiIndex?.Categories.FirstOrDefault(c => c.Title == WikiMissing.StoryCategory)?.Members
                .Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet() ?? [];
            var storyPages = members.Where(pages.ContainsKey).Order().Select(id =>
            {
                var source = JsonSerializer.Deserialize<WikiPageSource>(ReadSource(pages[id]))!;
                return new StoryPage(id, source.RevId, source.Title, source.Content);
            }).ToList();
            var zones = QuestRunStory.ReadZones(manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones")?.DataPath);
            var storyFacts = QuestRunStory.Facts(story, spt, storyPages, storyCat, zones, manifest, book, named, marks).Select(QuestRunRules.Decide).ToList();
            QuestRunStory.Tally(storyFacts, manifest);
            facts.AddRange(storyFacts);
            book.Known.AddRange(QuestRunJudge.KnownZones(storyTasks, storyTexts, storyCat, zones, named));
        }
        // The raid briefs and the pictures' places (docs/QUESTVIEW.md §9, §10): questions for a model.
        var read = QuestRunWikiRead.Published();
        var wikiQuests = QuestRunPictures.Quests(manifest, facts, read);
        manifest.Counts["story brief questions"] = wikiQuests.Count(q => q.Story && QuestRunBriefs.Question(q) is not null);
        var site = QuestRunPictures.Credits(manifest).Site;
        manifest.Counts["briefs answered"] = QuestRunBriefs.Records(wikiQuests, book, site).Count;
        manifest.Counts["pictures placed"] = QuestRunPictures.Place(wikiQuests, book, read: read).Count;
        // Their known questions, which the page and the game's files settle (design §3).
        book.Known.AddRange(QuestRunBriefs.Known(wikiQuests));
        book.Known.AddRange(QuestRunPictures.Known(wikiQuests, QuestRunMaps.Marks(manifest),
            QuestRunStory.ReadZones(manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones")?.DataPath)));
        manifest.Counts["judgements pending brief"] = book.Pending.Count(j => j.Type == QuestRunJudge.BriefJudgement);
        manifest.Counts["judgements pending picture"] = book.Pending.Count(j => j.Type == QuestRunJudge.PictureJudgement);
        manifest.JudgementsAsked = book.Pending.Count;
        if (book.Pending.Count(j => j.Type == QuestRunJudge.PlaceJudgement) is > 0 and var places)
            manifest.Counts["judgements pending place"] = places;
        manifest.JudgementsReplayed = book.Replayed;
        if (!replay)
        {
            // A curated known answer whose question changed is left out of the check until a person checks it again.
            var stale = QuestRunJudge.Write(root, book);
            if (QuestRunJudge.ReadCurated(QuestRunJudge.CuratedPath(root)) is { } curated)
            {
                manifest.Counts["judgements known"] = curated.Count - stale.Count;
                if (stale.Count > 0)
                {
                    manifest.Counts["judgements known left out"] = stale.Count;
                    manifest.Notes.Add($"known answers: {stale.Count} of {curated.Count} curated left out of the check, their question changed or "
                        + "is no longer asked (judgements\\known.stale.jsonl)");
                }
            }
        }
        if (facts.Any(f => f.Values.History is not null) && !manifest.Notes.Contains("history: observation snapshots have no game-build field; verdict builds are unknown"))
            manifest.Notes.Add("history: observation snapshots have no game-build field; verdict builds are unknown");
        facts.Sort((a, b) => StringComparer.Ordinal.Compare(a.Fact, b.Fact));
        var changed = new List<QuestFact>();
        foreach (var f in facts)
        {
            old.TryGetValue(f.Fact, out var before);
            f.Inputs = QuestRunReader.Hash(JsonSerializer.Serialize(new { f.Values, manifest.RulesVersion }, QuestRunReader.Json))[..16];
            f.Since = before?.Since ?? manifest.Run;
            if (before is null || DecisionValue(before) != DecisionValue(f))
            {
                f.Run = manifest.Run;
                f.Previous = before is null ? null : new FactPrevious(before.Rule, before.Result, before.Run);
                changed.Add(f);
            }
            else
            {
                f.Run = before.Run;
                f.Previous = before.Previous;
            }
        }
        manifest.FactsChanged = changed.Count;
        manifest.FactCounts = facts.GroupBy(f => f.Kind).OrderBy(g => g.Key, StringComparer.Ordinal).ToDictionary(g => g.Key,
            g => g.GroupBy(QuestRunRules.Outcome).OrderBy(x => x.Key, StringComparer.Ordinal).ToDictionary(x => x.Key, x => x.Count()));
        manifest.TrackRecord = QuestRunRules.Track(facts, old);
        var cumulative = previous?.TrackRecordTotal ?? new Dictionary<string, FactTrack>();
        manifest.TrackRecordTotal = cumulative.Keys.Union(manifest.TrackRecord.Keys).Order(StringComparer.Ordinal)
            .ToDictionary(k => k, k => cumulative.GetValueOrDefault(k, new FactTrack()) + manifest.TrackRecord.GetValueOrDefault(k, new FactTrack()));
        var lines = facts.Select(f => JsonSerializer.Serialize(f, QuestRunReader.Json)).ToList();
        File.WriteAllLines(Path.Combine(root, "facts.jsonl"), lines, new UTF8Encoding(false));
        if (!replay)
        {
            File.WriteAllLines(manifest.FactsPath!, lines, new UTF8Encoding(false));
            File.AppendAllLines(Path.Combine(root, "decisions.jsonl"), changed.Select(f => JsonSerializer.Serialize(f, QuestRunReader.Json)), new UTF8Encoding(false));
        }
        return facts;
    }

    /// <summary>SPT's quest templates as the manifest names them, when the file is there.</summary>
    internal static SourceItem? StorySource(QuestRunManifest manifest) =>
        manifest.Items.FirstOrDefault(i => i.Source == "spt" && i.Key == QuestRunSpt.Key && File.Exists(i.Path));

    /// <summary>The game's location names of tarkov.dev's maps ("bigmap") and their ids, from the first mode's maps.</summary>
    internal static Dictionary<string, string> MapIds(QuestRunManifest manifest) => manifest.Items
        .Where(i => i.Source == "tarkov.dev" && i.Key is "pve/maps" or "regular/maps").OrderBy(i => i.Key, StringComparer.Ordinal).Take(1)
        .SelectMany(i => Entries(JsonNode.Parse(ReadSource(i))?["data"]?["maps"])).Where(m => m["nameId"] is not null && m["id"] is not null)
        .DistinctBy(m => m["nameId"]!.GetValue<string>(), StringComparer.OrdinalIgnoreCase)
        .ToDictionary(m => m["nameId"]!.GetValue<string>(), m => m["id"]!.GetValue<string>(), StringComparer.OrdinalIgnoreCase);

    /// <summary>tarkov.dev's trader ids, from both modes' traders.</summary>
    internal static HashSet<string> TraderIds(QuestRunManifest manifest) => manifest.Items
        .Where(i => i.Source == "tarkov.dev" && i.Key is "pve/traders" or "regular/traders")
        .SelectMany(i => Traders(JsonNode.Parse(ReadSource(i)))).Select(t => t["id"]?.GetValue<string>())
        .OfType<string>().ToHashSet(StringComparer.Ordinal);

    /// <summary>A traders file's traders: json.tarkov.dev keeps them by id directly under data, GraphQL's shape under
    /// data.traders.</summary>
    internal static IEnumerable<JsonObject> Traders(JsonNode? file) =>
        Entries(file?["data"]?["traders"] ?? file?["data"]).Where(t => t["id"] is JsonValue);

    private static string DecisionValue(QuestFact f) => JsonSerializer.Serialize(new
    {
        f.Rule, f.Result, f.Alternatives,
        td = f.Values.TarkovDev?.Value, spt = f.Values.Spt?.Value, wiki = f.Values.Wiki?.Value, game = f.Values.Game?.Value,
        history = f.Values.History, owner = f.Values.Owner?.Value, judgement = f.Values.Judgement, mark = f.Values.Mark,
        conflicts = f.Values.WikiConflicts.Select(s => s.Value),
    }, QuestRunReader.Json);

    private static List<QuestFact> Extract(TdQuest q, WikiQuestPage page, Catalogue cat, string mode, SourceItem td, SourceItem? wiki,
        string extraction, List<string> dependencies, IReadOnlyDictionary<string, WikiQuestPage> pages)
    {
        var facts = new List<QuestFact>();
        var indexes = new Dictionary<string, int>();
        var keys = new Dictionary<(string, string), int>();
        var claims = WikiCompare.Compare(q, page, cat, pages: pages, allFacts: true);
        // A hand-over line only the wiki has, naming no item that resolves to an id, gives no usable value (design §3):
        // its item fact keeps the names for reading and the reason, and it has no count or found in raid facts.
        var unnamed = claims.Where(c => c.FactKind == WikiCompare.HandOverItem && c.Target is null && c.WikiItemKey is not null
                && (c.WikiFact is not JsonArray { Count: > 0 } ids || ids.Any(id => id?.GetValue<string>().StartsWith("wiki:", StringComparison.Ordinal) != false)))
            .Select(c => c.WikiItemKey!).ToHashSet(StringComparer.Ordinal);
        foreach (var c in claims)
        {
            var index = indexes.GetValueOrDefault(c.FactKind);
            indexes[c.FactKind] = index + 1;
            var target = c.Target;
            // Wiki-only hand-overs have no objective id; key them by their item ids, never by row position.
            var keyTarget = target ?? c.WikiItemKey ?? "";
            // Rows naming the same items (or none, such as two item categories) would share a key: number the repeats.
            var seen = keys.GetValueOrDefault((c.FactKind, keyTarget));
            keys[(c.FactKind, keyTarget)] = seen + 1;
            if (seen > 0)
                keyTarget += "#" + (seen + 1).ToString(CultureInfo.InvariantCulture);
            // Counted above, so the keys and indexes of the other facts stay as they were.
            var silent = target is null && c.WikiItemKey is not null && unnamed.Contains(c.WikiItemKey);
            if (silent && c.FactKind != WikiCompare.HandOverItem)
                continue;
            var notes = c.Notes.Concat(page.Problems).ToList();
            if (silent)
                notes.Add("wiki: a hand-over line names no item by link");
            if (page.Historical)
                notes.Add("wiki: historical content");
            var usable = wiki is not null && !silent && !page.Historical && !page.Problems.Contains("no quest infobox")
                && !(c.WikiFact?.ToJsonString().Contains("wiki:", StringComparison.Ordinal) ?? false)
                && !c.Notes.Contains("wiki lists a subset");
            if (c.FactKind.StartsWith("hand-over", StringComparison.Ordinal) || c.FactKind == WikiCompare.Keys)
                usable &= page.Problems.Count == 0 && !c.Notes.Any(n => n.Contains("names no item", StringComparison.Ordinal));
            facts.Add(new QuestFact
            {
                Fact = $"{q.Id}|{c.FactKind}|{keyTarget}|{mode}", Quest = q.Id, QuestName = q.Name,
                Trader = cat.TraderNames.GetValueOrDefault(q.TraderId ?? "", q.TraderId ?? ""), Modes = [mode], Kind = c.FactKind,
                Target = target, FactIndex = index, Extraction = extraction, Dependencies = dependencies,
                Equivalent = c.Verdict == WikiCompare.Agree && (JsonNode.DeepEquals(c.TarkovDevFact, c.WikiFact)
                    && (c.FactKind != WikiCompare.UnlockedBy || !page.PreviousHasAlternatives)
                    || c.Notes.Any(n => n.StartsWith("tarkov.dev's variants together", StringComparison.Ordinal))), Alternatives = c.FactKind == WikiCompare.UnlockedBy && page.PreviousHasAlternatives,
                MarkOnly = c.FactKind is WikiCompare.Loyalty or WikiCompare.LoyaltyQuests
                    || c.FactKind == WikiCompare.Maps && q.Objectives.Count != 1
                    || c.FactKind.StartsWith("hand-over", StringComparison.Ordinal) && target is null
                    || c.FactKind == WikiCompare.UnlockedBy && page.PreviousHasAlternatives,
                Notes = notes.Distinct().ToList(),
                Values = new FactValues
                {
                    TarkovDev = new FactSource(c.TarkovDevFact, new JsonObject { ["file"] = td.Key, ["sha"] = td.Hash, ["fingerprint"] = q.Fingerprint })
                        { Display = c.TarkovDevValue, Needs = c.TarkovDevNeeds },
                    Wiki = wiki is null ? null : new FactSource(silent ? null : c.WikiFact, new JsonObject { ["page"] = long.Parse(wiki.Key[5..], CultureInfo.InvariantCulture), ["rev"] = long.Parse(wiki.Revision, CultureInfo.InvariantCulture) })
                        { Display = c.WikiValue, Needs = c.WikiNeeds, Usable = usable, Notes = notes.Distinct().ToList() },
                },
            });
        }
        return facts;
    }

    private static FactHistory? Judge(QuestFact fact, IEnumerable<QuestHistory> histories, Catalogue cat)
    {
        var td = new List<string>();
        var wiki = new List<string>();
        foreach (var history in histories)
        {
            void Test(FactSource? source, List<string> reasons)
            {
                foreach (var n in source?.Needs ?? [])
                {
                    var reason = n.Alternatives is null ? history.Disproves(n.Quest, n.Prerequisite, n.State, cat.QuestName)
                        : history.DisprovesAlternatives(n.Quest, n.Alternatives.Select(a => (a.QuestId, a.State)).ToList(), cat.QuestName, out _);
                    if (reason is not null)
                        reasons.Add(reason);
                }
            }
            Test(fact.Values.TarkovDev, td);
            Test(fact.Values.Wiki, wiki);
        }
        return td.Count == 0 && wiki.Count == 0 ? null : new FactHistory(td.Count > 0, wiki.Count > 0, td.Concat(wiki).Distinct().ToList());
    }

    private static List<FactSource> ConflictingPages(QuestFact f, Catalogue cat, QuestRunManifest manifest, IReadOnlyDictionary<long, SourceItem> sources,
        Func<long, WikiQuestPage> page)
    {
        // An explicit reverse claim must occur in the other page's explicit prerequisite list (and vice versa). An empty field
        // is silence: only a field that names quests can contradict.
        var conflicts = new List<FactSource>();
        if (f.Kind is not (WikiCompare.UnlockedBy or WikiCompare.LeadsTo) || f.Values.Wiki is not { Usable: true, Value: JsonArray values })
            return conflicts;
        foreach (var value in values)
        {
            var id = f.Kind == WikiCompare.UnlockedBy ? value?[0]?.GetValue<string>() : value?.GetValue<string>();
            var title = id is not null ? cat.Quests.GetValueOrDefault(id)?.WikiTitle : null;
            var revision = manifest.WikiIndex?.Revisions.FirstOrDefault(r => string.Equals(r.Asked, title, StringComparison.OrdinalIgnoreCase)
                || string.Equals(r.Title, title, StringComparison.OrdinalIgnoreCase));
            if (revision is null || !sources.ContainsKey(revision.PageId))
                continue;
            var other = page(revision.PageId);
            if (other.Historical || other.Problems.Contains("no quest infobox"))
                continue;
            JsonArray? contrary = null;
            var kind = f.Kind == WikiCompare.LeadsTo ? WikiCompare.UnlockedBy : WikiCompare.LeadsTo;
            if (f.Kind == WikiCompare.LeadsTo && other.Previous.Count > 0
                && !other.Previous.Any(p => cat.QuestByTitle(p.Title) is { } q && cat.Canonical(q) == cat.Canonical(f.Quest)))
                contrary = new JsonArray([.. other.Previous.OrderBy(p => p.Title, StringComparer.Ordinal).Select(p =>
                    (JsonNode)new JsonArray(cat.QuestByTitle(p.Title) is { } q ? cat.Canonical(q) : "wiki:" + p.Title, p.State))]);
            if (f.Kind == WikiCompare.UnlockedBy && other.LeadsTo.Count > 0
                && !other.LeadsTo.Any(t => cat.QuestByTitle(t) is { } q && cat.Canonical(q) == cat.Canonical(f.Quest)))
                contrary = new JsonArray([.. other.LeadsTo.Order(StringComparer.Ordinal).Select(t =>
                    (JsonNode)(cat.QuestByTitle(t) is { } q ? cat.Canonical(q) : "wiki:" + t))]);
            if (contrary is not null)
                conflicts.Add(new FactSource(contrary, new JsonObject { ["page"] = revision.PageId, ["rev"] = revision.RevId, ["kind"] = kind })
                    { Notes = other.PreviousHasAlternatives ? ["prerequisites are alternatives"] : [] });
        }
        return conflicts;
    }

    internal static Dictionary<string, string> Texts(JsonNode? file) => (file?["data"] as JsonObject ?? new JsonObject())
        .Where(kv => kv.Value is JsonValue v && v.TryGetValue<string>(out _)).ToDictionary(kv => kv.Key, kv => kv.Value!.GetValue<string>());

    internal static IEnumerable<JsonObject> Entries(JsonNode? node) => node switch
    {
        JsonObject o => o.Select(kv => kv.Value).OfType<JsonObject>(),
        JsonArray a => a.OfType<JsonObject>(),
        _ => [],
    };

    public static void Summary(StringBuilder summary, QuestRunManifest manifest)
    {
        if (manifest.Counts.ContainsKey("story chapters"))
            summary.AppendLine(QuestRunStory.Summary(manifest));
        if (manifest.Counts.ContainsKey("wiki maps calibrated"))
            summary.AppendLine(QuestRunMaps.Summary(manifest));
        summary.AppendLine($"facts: {manifest.FactCounts.Values.Sum(c => c.Values.Sum())}, {manifest.FactsExtracted} extracted, {manifest.FactsCarried} carried, {manifest.FactsChanged} decisions changed");
        foreach (var (kind, counts) in manifest.FactCounts)
            summary.AppendLine($"{kind}: {string.Join(", ", counts.Select(c => $"{c.Key} {c.Value}"))}");
        foreach (var (kind, record) in manifest.TrackRecord)
        {
            var total = manifest.TrackRecordTotal[kind];
            summary.AppendLine($"track record {kind}: history wiki {record.HistoryWiki}, tarkov.dev {record.HistoryTarkovDev}, neither {record.HistoryNeither}; summed wiki {total.HistoryWiki}, tarkov.dev {total.HistoryTarkovDev}, neither {total.HistoryNeither}; owner wiki {record.OwnerWiki}/{total.OwnerWiki}, tarkov.dev {record.OwnerTarkovDev}/{total.OwnerTarkovDev}; game same {record.GameSame}/{total.GameSame}, differ {record.GameDiffer}/{total.GameDiffer}, game only {record.GameOnly}/{total.GameOnly}, tarkov.dev only {record.TarkovDevOnly}/{total.TarkovDevOnly}; convergence tarkov.dev {record.TarkovDevConverged}/{total.TarkovDevConverged}, wiki {record.WikiConverged}/{total.WikiConverged}");
            if (total.AgainstWikiOrder)
                summary.AppendLine($"{kind}: history record goes against wiki-first; the owner's source order stays in force");
        }
    }
}
