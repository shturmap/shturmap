using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Shturmap.Cli.Wiki;

/// <summary>One fact of one quest as both sources give it, how they compare and which rule settled it. Values are
/// short facts (names, numbers, yes or no), never the wiki's sentences.</summary>
internal sealed record Claim(string QuestId, string QuestName, string FactKind, string TarkovDevValue, string WikiValue,
    string Verdict, string SettledBy, IReadOnlyList<string> Notes)
{
    public string? Target { get; init; }
    public string? WikiItemKey { get; init; }
    public JsonNode? TarkovDevFact { get; init; }
    public JsonNode? WikiFact { get; init; }
    public IReadOnlyList<WikiNeed> TarkovDevNeeds { get; init; } = [];
    public IReadOnlyList<WikiNeed> WikiNeeds { get; init; } = [];
    public string? TarkovDevRuledOut { get; init; }
    public string? WikiRuledOut { get; init; }
}

internal sealed record WikiNeed(string Quest, string Prerequisite, string State,
    IReadOnlyList<WikiAlternative>? Alternatives = null);
internal sealed record WikiAlternative(string QuestId, string State);

/// <summary>
/// Compares a quest's facts from tarkov.dev with its wiki page, and settles each claim by the first rule that applies:
/// both agree; the kind of fact (items, counts, found in raid and objective maps come from the game's files on
/// tarkov.dev's side, so tarkov.dev counts; unlocks and loyalty levels tarkov.dev leaves empty, or gives only as a
/// global variable, the wiki fills); the player's quest history rules one side out; else the claim stays open.
/// </summary>
internal static partial class WikiCompare
{
    public const string Agree = "agree", Differ = "differ", WikiSilent = "wiki silent", TarkovDevSilent = "tarkov.dev silent";
    public const string ByAgree = "agree", ByTarkovDev = "tarkov.dev counts", ByWiki = "wiki fills", ByHistory = "history",
        Open = "open", Uncontested = "uncontested";

    public const string UnlockedBy = "unlocked by", LeadsTo = "leads to", Loyalty = "loyalty level", LoyaltyQuests = "LL quests",
        MinLevel = "min level", Maps = "objective maps", HandOverItem = "hand-over item", HandOverCount = "hand-over count",
        HandOverFir = "hand-over found in raid", Keys = "needed keys", Kappa = "kappa", Lightkeeper = "lightkeeper";

    /// <summary>An objective whose maps come to this many wiki pages or more stands for "any map".</summary>
    public const int AnyMap = 10;

    // The kinds tarkov.dev counts for more: they come from the game's own files.
    private static readonly HashSet<string> GameDerived = [Maps, HandOverItem, HandOverCount, HandOverFir];
    // The kinds the wiki fills where tarkov.dev has nothing (or only a global variable).
    private static readonly HashSet<string> Unlocks = [UnlockedBy, LeadsTo, Loyalty, LoyaltyQuests, MinLevel];

    private static JsonNode? Value<T>(T value) => JsonSerializer.SerializeToNode(value);
    private static JsonArray Set(IEnumerable<string> values) => new([.. values.Distinct().Order(StringComparer.Ordinal).Select(v => (JsonNode)v)]);
    private static JsonArray Requirements(IEnumerable<(string Key, string State)> values) => new([.. values.Distinct()
        .OrderBy(v => v.Key, StringComparer.Ordinal).ThenBy(v => v.State, StringComparer.Ordinal)
        .Select(v => (JsonNode)new JsonArray(v.Key, v.State))]);

    public static List<Claim> Compare(TdQuest q, WikiQuestPage page, Catalogue cat, QuestHistory? history = null,
        IReadOnlyDictionary<string, WikiQuestPage>? pages = null, bool allFacts = false)
    {
        var claims = new List<Claim>();
        // Quests tarkov.dev keeps apart on one wiki page (one per faction, say): each is compared by its own id, and
        // agrees where it holds its part of what the page lists for all of them.
        var variants = cat.Variants(q.Id).Select(id => cat.Quests.GetValueOrDefault(id) ?? q).ToList();
        var variantNote = variants.Count > 1 ? $"variant {variants.FindIndex(v => v.Id == q.Id) + 1} of {variants.Count}: tarkov.dev has {variants.Count} quests for this wiki page" : null;
        var contradictions = q.Objectives.Select(o => (o.Id, Note: Contradiction(o, cat))).Where(c => c.Note is not null).ToList();
        void Add(string kind, string td, string wiki, string verdict, List<string>? notes = null,
            IReadOnlyList<WikiNeed>? tdNeeds = null, IReadOnlyList<WikiNeed>? wikiNeeds = null, string? doubt = null,
            JsonNode? tdValue = null, JsonNode? wikiValue = null, string? target = null, string? wikiItemKey = null)
        {
            notes ??= [];
            if (variantNote is not null)
                notes.Insert(0, variantNote);
            claims.Add(Settle(new Claim(q.Id, q.Name, kind, td, wiki, verdict, "", notes)
            {
                Target = target, WikiItemKey = wikiItemKey, TarkovDevFact = tdValue, WikiFact = wikiValue,
                TarkovDevNeeds = tdNeeds ?? [], WikiNeeds = wikiNeeds ?? [],
            }, history, cat, tdNeeds, wikiNeeds, doubt));
        }

        // Unlocked by: tarkov.dev's prerequisites against the infobox's "previous". A quest counts by its page (the
        // first of its variants), so either variant of a prerequisite is the one the wiki names.
        {
            var notes = new List<string>();
            var own = q.Id;
            bool Own(string title) => cat.QuestByTitle(title) is { } id ? cat.Canonical(id) == cat.Canonical(own) : string.Equals(title, q.WikiTitle, StringComparison.OrdinalIgnoreCase);
            var previous = page.Previous.Where(p => !Own(p.Title)).ToList();
            if (previous.Count < page.Previous.Count)
                notes.Add("wiki: previous links to this quest's own page, which is no prerequisite");
            List<(string Key, string Id, string Name, string State)> TdReq(TdQuest x) =>
                x.Requires.Select(r => (Key: cat.Canonical(r.QuestId), Id: r.QuestId, Name: cat.QuestName(r.QuestId), r.State)).ToList();
            var tdReq = TdReq(q);
            var wikiReq = previous.Select(p => cat.QuestByTitle(p.Title) is { } id
                ? (Key: cat.Canonical(id), Id: id, Name: cat.QuestName(id), p.State)
                : (Key: "wiki:" + p.Title, Id: "", Name: p.Title, p.State)).ToList();
            if (page.PreviousHasAlternatives)
                notes.Add("wiki: previous lists alternatives (or)");
            if (wikiReq.Any(w => w.Key.StartsWith("wiki:", StringComparison.Ordinal)))
                notes.Add("wiki: a previous quest has no tarkov.dev quest of that title");
            if (q.Variables.Count > 0)
                notes.Add($"tarkov.dev: also unlocks by global variable {string.Join(", ", q.Variables.Select(v => $"{v.VariableId} {v.Compare} {v.Value}"))}");
            var tdSet = tdReq.Select(r => (r.Key, r.State)).ToHashSet();
            var wikiSet = wikiReq.Select(r => (r.Key, r.State)).ToHashSet();
            var verdict = VerdictOf(tdSet, wikiSet);
            // The page lists the variants' prerequisites as alternatives; each variant holds one of them.
            if (verdict == Differ && page.PreviousHasAlternatives
                && OnePart(tdSet, variants.Select(v => TdReq(v).Select(r => (r.Key, r.State)).ToHashSet()), wikiSet))
            {
                verdict = Agree;
                notes.Add("tarkov.dev's variants together hold the wiki's alternatives");
            }
            if (verdict == Differ && wikiSet.Count > 0 && wikiSet.IsSubsetOf(tdSet))
                notes.Add("wiki lists a subset");
            Add(UnlockedBy, Join(tdReq.Select(r => $"{r.Name} ({r.State})").Distinct()), Join(wikiReq.Select(r => $"{r.Name} ({r.State})").Distinct()),
                verdict, notes,
                tdReq.Where(r => allFacts || !wikiSet.Contains((r.Key, r.State))).Select(r => new WikiNeed(q.Id, r.Id, r.State)).ToList(),
                page.PreviousHasAlternatives && wikiReq.Count > 0
                    ? [new WikiNeed(q.Id, "", "", wikiReq.Select(r => new WikiAlternative(r.Id, r.State)).ToList())]
                    : wikiReq.Where(r => r.Id.Length > 0 && (allFacts || !tdSet.Contains((r.Key, r.State)))).Select(r => new WikiNeed(q.Id, r.Id, r.State)).ToList(),
                tdValue: Requirements(tdSet), wikiValue: Requirements(wikiSet));
        }

        // Leads to: the infobox's "leads to" against the quests that name this one as a prerequisite, each by its page.
        {
            HashSet<string> TdNext(TdQuest x) => cat.RequiredBy(x.Id).Select(cat.Canonical).ToHashSet();
            var tdIds = cat.RequiredBy(q.Id).Distinct().ToList();
            var tdNext = tdIds.Select(cat.Canonical).Distinct().ToList();
            var wikiNext = page.LeadsTo.Select(t => cat.QuestByTitle(t) is { } id ? cat.Canonical(id) : "wiki:" + t).Distinct().ToList();
            string NameOf(string key) => key.StartsWith("wiki:", StringComparison.Ordinal) ? key[5..] : cat.QuestName(key);
            string StateFor(string next) =>
                cat.Quests.TryGetValue(next, out var n) && n.Requires.FirstOrDefault(r => r.QuestId == q.Id) is { } r ? r.State : "completed";
            WikiNeed NeedFor(string next, string state)
            {
                var title = cat.Quests.GetValueOrDefault(next)?.WikiTitle;
                if (title is not null && pages?.GetValueOrDefault(title) is { PreviousHasAlternatives: true } other)
                    return new WikiNeed(next, "", "", other.Previous.Select(p =>
                        new WikiAlternative(cat.QuestByTitle(p.Title) ?? "", p.State)).ToList());
                return new WikiNeed(next, q.Id, state);
            }
            var notes = new List<string>();
            var verdict = VerdictOf(tdNext.ToHashSet(), wikiNext.ToHashSet());
            if (verdict == Differ && OnePart(tdNext.ToHashSet(), variants.Select(TdNext), wikiNext.ToHashSet()))
            {
                verdict = Agree;
                notes.Add("tarkov.dev's variants together lead to the wiki's quests");
            }
            if (wikiNext.Count > 0 && wikiNext.All(tdNext.Contains) && tdNext.Count > wikiNext.Count)
                notes.Add("wiki lists a subset");
            if (tdNext.Count > 0 || wikiNext.Count > 0)
                Add(LeadsTo, Join(tdNext.Select(NameOf)), Join(wikiNext.Select(NameOf)), verdict, notes,
                    tdIds.Where(n => allFacts || !wikiNext.Contains(cat.Canonical(n))).Select(n => new WikiNeed(n, q.Id, StateFor(n))).ToList(),
                    (allFacts ? wikiNext : wikiNext.Except(tdNext)).Where(n => !n.StartsWith("wiki:", StringComparison.Ordinal)).Select(n => NeedFor(n, "completed")).ToList(),
                    tdValue: Set(tdNext), wikiValue: Set(wikiNext));
        }

        // Loyalty level and "LL quests".
        if (q.TraderLevel is not null || page.LoyaltyLevel is not null)
        {
            var td = q.TraderLevel?.ToString() ?? (q.Variables.Count > 0 ? "none (global variable only)" : "none");
            Add(Loyalty, td, page.LoyaltyLevel?.ToString() ?? "none", VerdictOf(q.TraderLevel, page.LoyaltyLevel), tdValue: Value(q.TraderLevel), wikiValue: Value(page.LoyaltyLevel));
        }
        var variable = q.Variables.FirstOrDefault();
        if (variable is not null || page.LoyaltyQuests is not null)
            Add(LoyaltyQuests, variable is null ? "none" : $"{variable.Value} ({variable.VariableId})", page.LoyaltyQuests?.ToString() ?? "none",
                VerdictOf(variable?.Value, page.LoyaltyQuests), q.Variables.Count > 1 ? [$"tarkov.dev: {q.Variables.Count} global variables"] : null,
                tdValue: Value(variable?.Value), wikiValue: Value(page.LoyaltyQuests));

        // Min level, where the wiki gives one.
        if (page.MinLevel is not null || allFacts && q.MinLevel > 0)
            Add(MinLevel, q.MinLevel > 0 ? q.MinLevel.ToString() : "none", page.MinLevel?.ToString() ?? "none", VerdictOf(q.MinLevel > 0 ? q.MinLevel : null, page.MinLevel),
                tdValue: Value(q.MinLevel > 0 ? (int?)q.MinLevel : null), wikiValue: Value(page.MinLevel));

        // Objective maps: the maps of all objectives against the infobox's location and the maps the objectives link.
        {
            // An objective listing nearly every map (tarkov.dev's way of saying any map) adds none.
            List<HashSet<string>> MapsOf(TdQuest x) => x.Objectives.Select(o => o.MapIds.Select(m => cat.MapTitles.GetValueOrDefault(m, m)).ToHashSet(StringComparer.OrdinalIgnoreCase)).ToList();
            HashSet<string> TdMaps(TdQuest x) => MapsOf(x).Where(m => m.Count < AnyMap).SelectMany(m => m).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var mapsOf = MapsOf(q);
            var tdMaps = TdMaps(q);
            // A map an objective excludes ("(Excluding [[Factory]])") is none of its maps.
            static bool Excluded(WikiObjectiveLine o, WikiLink l) =>
                Regex.IsMatch(o.Plain, @"\b(?:excluding|except)\s+(?:on\s+)?" + Regex.Escape(l.Shown), RegexOptions.IgnoreCase);
            var wikiMaps = page.Location.Concat(page.Objectives.SelectMany(o => o.Links.Where(l => !Excluded(o, l))).Select(l => l.Target))
                .Where(cat.IsMap).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var notes = new List<string>();
            var anywhere = mapsOf.Count(m => m.Count == 0 || m.Count >= AnyMap);
            if (anywhere > 0 && tdMaps.Count > 0)
                notes.Add($"tarkov.dev: {anywhere} of {q.Objectives.Count} objectives on any map");
            if (page.Location.Count == 0 && wikiMaps.Count > 0)
                notes.Add("wiki: maps from the objectives only, location empty");
            var verdict = VerdictOf(tdMaps, wikiMaps);
            if (verdict == Differ && OnePart(tdMaps, variants.Select(TdMaps), wikiMaps))
            {
                verdict = Agree;
                notes.Add("tarkov.dev's variants together hold the wiki's maps");
            }
            if (allFacts)
                notes.AddRange(page.Location.Where(t => !cat.IsMap(t)).Select(t => "wiki: unresolved map " + t));
            if (tdMaps.Count > 0 || wikiMaps.Count > 0 || allFacts && page.Location.Count > 0)
                Add(Maps, Join(tdMaps.Order()), Join(wikiMaps.Order()), verdict, notes, doubt: contradictions.FirstOrDefault().Note,
                    tdValue: Set(tdMaps.Select(MapId)), wikiValue: Set(wikiMaps.Select(MapId).Concat(
                        allFacts ? page.Location.Where(t => !cat.IsMap(t)).Select(t => "wiki:" + t) : [])));
            string MapId(string title) => cat.MapTitles.OrderBy(m => m.Key, StringComparer.Ordinal)
                .FirstOrDefault(m => string.Equals(m.Value, title, StringComparison.OrdinalIgnoreCase)).Key ?? "wiki:" + title;
        }

        HandOvers(q, page, cat, (kind, td, wiki, verdict, notes, objective, tdValue, wikiValue, wikiItemKey) =>
            Add(kind, td, wiki, verdict, notes, doubt: contradictions.FirstOrDefault(c => c.Id == objective).Note,
                tdValue: tdValue, wikiValue: wikiValue, target: objective, wikiItemKey: wikiItemKey), allFacts);

        // Needed keys: tarkov.dev's against the keys the items table and the objectives name, without the ones handed
        // over (a key or keycard can be a hand-over item).
        {
            var handedOver = page.Items.Where(IsHandOver).SelectMany(r => r.Items).Concat(page.Objectives.Where(HandOverLine).SelectMany(o => o.Links))
                .Select(l => l.Target).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var wikiKeys = page.Items.SelectMany(r => r.Items).Concat(page.Objectives.SelectMany(o => o.Links))
                .Select(l => l.Target).Where(t => !handedOver.Contains(t)).Distinct()
                .Select(t => (Title: t, Ids: cat.ResolveItem(t).Where(id => cat.Items.TryGetValue(id, out var i) && i.IsKey).ToList()))
                .Where(k => k.Ids.Count > 0 || k.Title.EndsWith(" key", StringComparison.OrdinalIgnoreCase) || k.Title.EndsWith(" keycard", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var tdKeys = q.NeededKeys.ToHashSet();
            var wikiIds = wikiKeys.Select(k => k.Ids.FirstOrDefault(tdKeys.Contains) ?? k.Ids.FirstOrDefault() ?? "wiki:" + k.Title).ToHashSet();
            var notes = wikiKeys.Where(k => k.Ids.Count == 0).Select(k => $"wiki: key {k.Title} not found in tarkov.dev's items").ToList();
            if (tdKeys.Count > 0 || wikiIds.Count > 0)
                Add(Keys, Join(tdKeys.Select(cat.ItemName).Order()), Join(wikiIds.Select(k => k.StartsWith("wiki:", StringComparison.Ordinal) ? k[5..] : cat.ItemName(k)).Order()),
                    VerdictOf(tdKeys, wikiIds), notes, tdValue: Set(tdKeys), wikiValue: Set(wikiIds));
        }

        if (allFacts || page.Kappa is not null)
            Add(Kappa, YesNo(q.Kappa), page.Kappa is { } kappa ? YesNo(kappa) : "none", page.Kappa is null ? WikiSilent : q.Kappa == page.Kappa ? Agree : Differ,
                page.Historical ? ["wiki: historical content"] : null, tdValue: Value(q.Kappa), wikiValue: Value(page.Kappa));
        if (allFacts || page.Lightkeeper is not null)
            Add(Lightkeeper, YesNo(q.Lightkeeper), page.Lightkeeper is { } lk ? YesNo(lk) : "none", page.Lightkeeper is null ? WikiSilent : q.Lightkeeper == page.Lightkeeper ? Agree : Differ,
                tdValue: Value(q.Lightkeeper), wikiValue: Value(page.Lightkeeper));
        return claims;
    }

    // Each hand-over objective against the wiki's row for its item: the items table's, else an objective line that
    // links the item; then the wiki's hand-over rows no objective took.
    private static void HandOvers(TdQuest q, WikiQuestPage page, Catalogue cat,
        Action<string, string, string, string, List<string>?, string?, JsonNode?, JsonNode?, string?> add, bool allFacts)
    {
        var rows = page.Items.ToList();
        var used = new HashSet<WikiItemRow>();
        var handOverRows = rows.Where(IsHandOver).ToList();
        foreach (var o in q.Objectives.Where(o => TdQuest.HandOverTypes.Contains(o.Type)))
        {
            var items = o.ItemIds.ToHashSet();
            var tdName = Names(o.ItemIds.Select(cat.ItemName));
            var notes = new List<string>();
            var row = rows.Where(r => !used.Contains(r) && r.Items.Any(l => cat.Names(l.Target, items)))
                .OrderByDescending(IsHandOver).FirstOrDefault();
            var line = page.Objectives.FirstOrDefault(l => l.Links.Any(k => cat.Names(k.Target, items)) && HandOverLine(l));
            int? count = row?.Amount;
            bool? fir = row?.FoundInRaid;
            if (row is not null)
                used.Add(row);
            if (line is not null)
            {
                var find = page.Objectives.FirstOrDefault(l => l.Links.Any(k => cat.Names(k.Target, items)) && l.Plain.Contains("in raid", StringComparison.OrdinalIgnoreCase));
                count ??= NumberOutsideLinks(line) ?? (find is null ? null : NumberOutsideLinks(find));
                if (fir is null && (line.Plain.Contains("in raid", StringComparison.OrdinalIgnoreCase) || find is not null))
                    fir = true;
                if (row is null)
                    notes.Add("wiki: from an objective line, no items table row");
            }
            if (row is null && line is null)
            {
                // The wiki names other items only where every hand-over it lists names one; a table row or a line that
                // names a kind of item in words ("military electronic items") can't be compared. "Hand over the item"
                // names the item of the line before it.
                bool Unnamed(IEnumerable<WikiLink> links) => !links.Any(k => cat.ResolveItem(k.Target, shortNames: false).Count > 0);
                var lines = page.Objectives;
                var unnamed = handOverRows.Any(r => Unnamed(r.Items))
                              || lines.Select((l, i) => (l, i)).Any(x => HandOverLine(x.l) && Unnamed(x.l.Links.Concat(
                                  x.i > 0 && Regex.IsMatch(x.l.Plain, @"\bthe items?\b", RegexOptions.IgnoreCase) ? lines[x.i - 1].Links : [])));
                if (unnamed)
                    notes.Add("wiki: a hand-over line names no item by link");
                var anyHandOver = handOverRows.Count > 0 || page.Objectives.Any(HandOverLine);
                add(HandOverItem, tdName, "none", anyHandOver && !unnamed ? Differ : WikiSilent, notes, o.Id, Set(o.ItemIds), anyHandOver && !unnamed ? new JsonArray() : null, null);
                continue;
            }
            var wikiName = row is not null ? Names(row.Items.Select(l => l.Target)) : Names(line!.Links.Where(k => cat.Names(k.Target, items)).Select(k => k.Target));
            var wikiItems = row?.Items ?? line!.Links.Where(k => cat.Names(k.Target, items)).ToList();
            var resolved = wikiItems.SelectMany(l => (cat.ResolveItem(l.Target).FirstOrDefault(items.Contains) ?? cat.ResolveItem(l.Target).FirstOrDefault()) is { } id
                ? new[] { id } : cat.Names(l.Target, items) ? o.ItemIds : new[] { "wiki:" + l.Target });
            add(HandOverItem, tdName, wikiName, Agree, notes, o.Id, Set(o.ItemIds), Set(resolved), null);
            if (o.Count is { } c)
                add(HandOverCount, c.ToString(), count?.ToString() ?? "none", VerdictOf(c, count), null, o.Id, Value(c), Value(count), null);
            if (o.Type == "giveItem" && o.FoundInRaid is { } f)
                add(HandOverFir, YesNo(f), fir is { } w ? YesNo(w) : "none", fir is null ? WikiSilent : f == fir ? Agree : Differ, null, o.Id, Value(f), Value(fir), null);
        }
        foreach (var r in handOverRows.Where(r => !used.Contains(r)))
        {
            var ids = Set(r.Items.Select(l => cat.ResolveItem(l.Target).FirstOrDefault() ?? "wiki:" + l.Target));
            var key = "wiki:" + TdQuest.FingerprintOf(ids);
            add(HandOverItem, "none", Names(r.Items.Select(l => l.Target)), TarkovDevSilent, null, null, null, ids, key);
            if (allFacts && r.Amount is { } amount)
                add(HandOverCount, "none", amount.ToString(), TarkovDevSilent, null, null, null, Value(amount), key);
            if (allFacts && r.FoundInRaid is { } fir)
                add(HandOverFir, "none", YesNo(fir), TarkovDevSilent, null, null, null, Value(fir), key);
        }
    }

    // The first number of a line outside its links' words: "Find [[3-(b-TG) stimulant injector]]" gives none, and neither
    // does a class or level ("Obtain class 5+ ballistic plates"), which says which items, not how many.
    internal static int? NumberOutsideLinks(WikiObjectiveLine l) =>
        WikiText.FirstNumber(ClassOrLevel().Replace(
            l.Links.Select(k => k.Shown).Where(s => s.Length > 0).Aggregate(l.Plain, (s, shown) => s.Replace(shown, " ")), " "));

    [GeneratedRegex(@"\b(?:class|level|LL)\s*\d+\+?|\b\d+\+", RegexOptions.IgnoreCase)]
    private static partial Regex ClassOrLevel();

    internal static bool IsHandOver(WikiItemRow r) => r.Requirement.Contains("hand", StringComparison.OrdinalIgnoreCase);

    internal static bool HandOverLine(WikiObjectiveLine l) => l.Plain.StartsWith("Hand over", StringComparison.OrdinalIgnoreCase);

    private static Claim Settle(Claim c, QuestHistory? history, Catalogue cat, IReadOnlyList<WikiNeed>? tdNeeds, IReadOnlyList<WikiNeed>? wikiNeeds, string? doubt)
    {
        // The history first where it rules out a side: it outweighs the rule by kind, which only says which source
        // is usually right.
        var notes = c.Notes.ToList();
        string? tdOut = null, wikiOut = null;
        if (history is not null)
        {
            string? RulesOut(WikiNeed n)
            {
                if (n.Alternatives is null)
                    return history.Disproves(n.Quest, n.Prerequisite, n.State, cat.QuestName);
                var reason = history.DisprovesAlternatives(n.Quest, n.Alternatives.Select(a => (a.QuestId, a.State)).ToList(), cat.QuestName, out var firstCompleted);
                if (firstCompleted is not null)
                    notes.Add(firstCompleted);
                return reason;
            }
            tdOut = (tdNeeds ?? []).Select(RulesOut).FirstOrDefault(r => r is not null);
            wikiOut = (wikiNeeds ?? []).Select(RulesOut).FirstOrDefault(r => r is not null);
            if (tdOut is not null)
                notes.Add($"{tdOut} (rules out tarkov.dev)");
            if (wikiOut is not null)
                notes.Add($"{wikiOut} (rules out the wiki)");
        }
        c = c with { TarkovDevRuledOut = tdOut, WikiRuledOut = wikiOut };
        if (c.Verdict == Agree)
            return c with { SettledBy = ByAgree };
        var by = (c.Verdict, tdOut, wikiOut) switch
        {
            (_, not null, null) or (_, null, not null) => ByHistory,
            (WikiSilent, _, _) => Uncontested,
            // tarkov.dev counts where it gives a value: where it has none, there is nothing of its to count.
            (Differ, _, _) when GameDerived.Contains(c.FactKind) => ByTarkovDev,
            (TarkovDevSilent, _, _) when Unlocks.Contains(c.FactKind) => ByWiki,
            _ => Open,
        };
        // A record that contradicts itself counts for neither of its values.
        if (doubt is not null && by == ByTarkovDev)
        {
            by = Open;
            notes.Add(doubt);
        }
        return c with { SettledBy = by, Notes = notes };
    }

    /// <summary>Where the variants of one page split what the page lists: this one holds part of it, and together
    /// they hold all of it.</summary>
    private static bool OnePart<T>(HashSet<T> td, IEnumerable<HashSet<T>> variants, HashSet<T> wiki)
    {
        var all = variants.ToList();
        return all.Count > 1 && td.Count > 0 && td.IsProperSubsetOf(wiki) && all.SelectMany(v => v).ToHashSet().SetEquals(wiki);
    }

    /// <summary>
    /// Where an objective's English text says otherwise than its own fields: the number right after its verb
    /// ("Eliminate 20 PMCs", "Hand over 3 …") against its count, and the maps a closing "on A, B, or C" names against
    /// its maps (titles of known maps only). Null where it agrees or says nothing comparable.
    /// </summary>
    public static string? Contradiction(TdObjective o, Catalogue cat)
    {
        if (o.Description is not { } text)
            return null;
        if (o.Count is { } count && CountPattern().Match(text) is { Success: true } m && int.Parse(m.Groups[1].Value.Replace(",", "")) is var said && said != count)
            return $"tarkov.dev contradicts itself: objective count {count}, its text says {said}";
        var maps = o.MapIds.Select(id => cat.MapTitles.GetValueOrDefault(id, id)).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (maps.Count is > 0 and < AnyMap && MapsPattern().Match(text) is { Success: true } on)
        {
            var named = Regex.Split(on.Groups[1].Value, @",\s*(?:or\s+)?|\s+or\s+").Select(n => n.Trim()).Where(cat.IsMap).ToList();
            var missing = named.Where(n => !maps.Contains(n)).ToList();
            if (missing.Count > 0)
                return $"tarkov.dev contradicts itself: objective maps {string.Join("; ", maps.Order())}, its text names {string.Join("; ", missing)}";
        }
        return null;
    }

    [GeneratedRegex(@"^(?:Hand over|[A-Za-z]+) (\d[\d,]*) [A-Za-z]")]
    private static partial Regex CountPattern();

    // "… on Lighthouse, Customs, or Reserve", maybe followed by "(In one raid)".
    [GeneratedRegex(@"\bon ([A-Z][^,()]*?(?:,\s*(?:or\s+)?[A-Z][^,()]*?)*(?:\s+or\s+[A-Z][^,()]*?)?)\s*(?:\([^)]*\))?\s*$")]
    private static partial Regex MapsPattern();

    private static string VerdictOf<T>(HashSet<T> td, HashSet<T> wiki) =>
        td.SetEquals(wiki) ? Agree : td.Count == 0 ? TarkovDevSilent : wiki.Count == 0 ? WikiSilent : Differ;

    private static string VerdictOf(int? td, int? wiki) =>
        td == wiki ? Agree : td is null ? TarkovDevSilent : wiki is null ? WikiSilent : Differ;

    private static string Join(IEnumerable<string> values) => values.ToList() is { Count: > 0 } list ? string.Join("; ", list) : "none";

    // At most three names, then how many more.
    private static string Names(IEnumerable<string> names)
    {
        var list = names.Distinct().ToList();
        return list.Count == 0 ? "none" : list.Count <= 3 ? string.Join(" or ", list) : $"{string.Join(" or ", list.Take(3))} or {list.Count - 3} more";
    }

    private static string YesNo(bool b) => b ? "yes" : "no";

    // ---- the global variables ----

    internal sealed record VariableUse(string VariableId, string Quest, int Value, int? WikiLoyalty, int? WikiLoyaltyQuests);

    /// <summary>
    /// The hypothesis that a global variable stands for one trader and loyalty level, "N quests done for this trader
    /// at that level": for each variable the trader's quests use, the wiki's (LL requirement, LL quests) beside
    /// tarkov.dev's value. A variable is consistent where every quest's page gives the same loyalty level and LL quests
    /// equal to the value; contradicted where the pages give two loyalty levels or an LL quests other than the value;
    /// unconfirmed where neither holds, because pages leave LL quests (or both) empty.
    /// </summary>
    public static (List<VariableUse> Uses, string Text, int Consistent, int Contradicted, int Unconfirmed, int Variables) VariableTable(
        IEnumerable<(TdQuest Quest, WikiQuestPage? Page)> quests)
    {
        var uses = quests.SelectMany(x => x.Quest.Variables.Select(v => new VariableUse(v.VariableId, x.Quest.Name, v.Value, x.Page?.LoyaltyLevel, x.Page?.LoyaltyQuests)))
            .OrderBy(u => u.VariableId, StringComparer.Ordinal).ThenBy(u => u.Value).ThenBy(u => u.Quest, StringComparer.Ordinal).ToList();
        var text = new StringBuilder();
        var (consistent, contradicted, unconfirmed) = (0, 0, 0);
        var groups = uses.GroupBy(u => u.VariableId).ToList();
        foreach (var g in groups)
        {
            var levels = g.Select(u => u.WikiLoyalty).OfType<int>().Distinct().ToList();
            var matches = g.Count(u => u.WikiLoyaltyQuests == u.Value);
            var silent = g.Count(u => u.WikiLoyalty is null && u.WikiLoyaltyQuests is null);
            var noQuests = g.Count(u => u.WikiLoyaltyQuests is null);
            var outcome = levels.Count > 1 || g.Any(u => u.WikiLoyaltyQuests is { } n && n != u.Value) ? "contradicted"
                : levels.Count == 1 && matches == g.Count() ? "consistent"
                : "unconfirmed";
            if (outcome == "consistent")
                consistent++;
            else if (outcome == "contradicted")
                contradicted++;
            else
                unconfirmed++;
            text.AppendLine($"  {g.Key}: wiki LL {(levels.Count == 0 ? "none" : string.Join("/", levels))}, LL quests = value on {matches} of {g.Count()} quests"
                            + (noQuests > 0 ? $", {noQuests} pages give no LL quests" : "")
                            + (silent > 0 ? $", {silent} pages give neither" : "") + $" -> {outcome}");
            foreach (var u in g)
                text.AppendLine($"      {u.Quest}: value {u.Value}, wiki LL {u.WikiLoyalty?.ToString() ?? "-"}, LL quests {u.WikiLoyaltyQuests?.ToString() ?? "-"}");
        }
        return (uses, text.ToString(), consistent, contradicted, unconfirmed, groups.Count);
    }
}
