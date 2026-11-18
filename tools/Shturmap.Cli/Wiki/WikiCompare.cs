using System.Text;

namespace Shturmap.Cli.Wiki;

/// <summary>One fact of one quest as both sources give it, how they compare and which rule settled it. Values are
/// short facts (names, numbers, yes or no), never the wiki's sentences.</summary>
internal sealed record Claim(string QuestId, string QuestName, string FactKind, string TarkovDevValue, string WikiValue,
    string Verdict, string SettledBy, IReadOnlyList<string> Notes);

/// <summary>
/// Compares a quest's facts from tarkov.dev with its wiki page, and settles each claim by the first rule that applies:
/// both agree; the kind of fact (items, counts, found in raid and objective maps come from the game's files on
/// tarkov.dev's side, so tarkov.dev counts; unlocks and loyalty levels tarkov.dev leaves empty, or gives only as a
/// global variable, the wiki fills); the player's quest history rules one side out; else the claim stays open.
/// </summary>
internal static class WikiCompare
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

    /// <summary>A claim's side that the history tests: the quest, each prerequisite and the state it names.</summary>
    private sealed record Needs(string Quest, string Prerequisite, string State);

    public static List<Claim> Compare(TdQuest q, WikiQuestPage page, Catalogue cat, QuestHistory? history = null)
    {
        var claims = new List<Claim>();
        void Add(string kind, string td, string wiki, string verdict, List<string>? notes = null,
            IReadOnlyList<Needs>? tdNeeds = null, IReadOnlyList<Needs>? wikiNeeds = null) =>
            claims.Add(Settle(new Claim(q.Id, q.Name, kind, td, wiki, verdict, "", notes ?? []), history, cat, tdNeeds, wikiNeeds));

        // Unlocked by: tarkov.dev's prerequisites against the infobox's "previous".
        var tdReq = q.Requires.Select(r => (Key: r.QuestId, Name: cat.QuestName(r.QuestId), r.State)).ToList();
        var wikiReq = page.Previous.Select(p => cat.QuestByTitle(p.Title) is { } id
            ? (Key: id, Name: cat.QuestName(id), State: p.Started ? "started" : "completed")
            : (Key: "wiki:" + p.Title, Name: p.Title, State: p.Started ? "started" : "completed")).ToList();
        {
            var notes = new List<string>();
            if (page.PreviousHasAlternatives)
                notes.Add("wiki: previous lists alternatives (or)");
            if (wikiReq.Any(w => w.Key.StartsWith("wiki:", StringComparison.Ordinal)))
                notes.Add("wiki: a previous quest has no tarkov.dev quest of that title");
            if (q.Variables.Count > 0)
                notes.Add($"tarkov.dev: also unlocks by global variable {string.Join(", ", q.Variables.Select(v => $"{v.VariableId} {v.Compare} {v.Value}"))}");
            var tdSet = tdReq.Select(r => (r.Key, r.State)).ToHashSet();
            var wikiSet = wikiReq.Select(r => (r.Key, r.State)).ToHashSet();
            Add(UnlockedBy, Join(tdReq.Select(r => $"{r.Name} ({r.State})")), Join(wikiReq.Select(r => $"{r.Name} ({r.State})")),
                VerdictOf(tdSet, wikiSet), notes,
                tdReq.Where(r => !wikiSet.Contains((r.Key, r.State))).Select(r => new Needs(q.Id, r.Key, r.State)).ToList(),
                wikiReq.Where(r => !tdSet.Contains((r.Key, r.State))).Select(r => new Needs(q.Id, r.Key, r.State)).ToList());
        }

        // Leads to: the infobox's "leads to" against the quests that name this one as a prerequisite.
        {
            var tdNext = cat.RequiredBy(q.Id).Distinct().ToList();
            var wikiNext = page.LeadsTo.Select(t => cat.QuestByTitle(t) ?? "wiki:" + t).Distinct().ToList();
            string NameOf(string key) => key.StartsWith("wiki:", StringComparison.Ordinal) ? key[5..] : cat.QuestName(key);
            string StateFor(string next) =>
                cat.Quests.TryGetValue(next, out var n) && n.Requires.FirstOrDefault(r => r.QuestId == q.Id) is { } r ? r.State : "completed";
            var notes = new List<string>();
            if (wikiNext.Count > 0 && wikiNext.All(tdNext.Contains) && tdNext.Count > wikiNext.Count)
                notes.Add("wiki lists a subset");
            if (tdNext.Count > 0 || wikiNext.Count > 0)
                Add(LeadsTo, Join(tdNext.Select(NameOf)), Join(wikiNext.Select(NameOf)), VerdictOf(tdNext.ToHashSet(), wikiNext.ToHashSet()), notes,
                    tdNext.Except(wikiNext).Select(n => new Needs(n, q.Id, StateFor(n))).ToList(),
                    wikiNext.Except(tdNext).Where(n => !n.StartsWith("wiki:", StringComparison.Ordinal)).Select(n => new Needs(n, q.Id, "completed")).ToList());
        }

        // Loyalty level and "LL quests".
        if (q.TraderLevel is not null || page.LoyaltyLevel is not null)
        {
            var td = q.TraderLevel?.ToString() ?? (q.Variables.Count > 0 ? "none (global variable only)" : "none");
            Add(Loyalty, td, page.LoyaltyLevel?.ToString() ?? "none", VerdictOf(q.TraderLevel, page.LoyaltyLevel));
        }
        var variable = q.Variables.FirstOrDefault();
        if (variable is not null || page.LoyaltyQuests is not null)
            Add(LoyaltyQuests, variable is null ? "none" : $"{variable.Value} ({variable.VariableId})", page.LoyaltyQuests?.ToString() ?? "none",
                VerdictOf(variable?.Value, page.LoyaltyQuests), q.Variables.Count > 1 ? [$"tarkov.dev: {q.Variables.Count} global variables"] : null);

        // Min level, where the wiki gives one.
        if (page.MinLevel is { } level)
            Add(MinLevel, q.MinLevel > 0 ? q.MinLevel.ToString() : "none", level.ToString(), VerdictOf(q.MinLevel > 0 ? q.MinLevel : null, level));

        // Objective maps: the maps of all objectives against the infobox's location and the maps the objectives link.
        {
            // An objective listing nearly every map (tarkov.dev's way of saying any map) adds none.
            var mapsOf = q.Objectives.Select(o => o.MapIds.Select(m => cat.MapTitles.GetValueOrDefault(m, m)).ToHashSet(StringComparer.OrdinalIgnoreCase)).ToList();
            var tdMaps = mapsOf.Where(m => m.Count < AnyMap).SelectMany(m => m).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var wikiMaps = page.Location.Concat(page.Objectives.SelectMany(o => o.Links).Select(l => l.Target))
                .Where(cat.IsMap).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var notes = new List<string>();
            var anywhere = mapsOf.Count(m => m.Count == 0 || m.Count >= AnyMap);
            if (anywhere > 0 && tdMaps.Count > 0)
                notes.Add($"tarkov.dev: {anywhere} of {q.Objectives.Count} objectives on any map");
            if (page.Location.Count == 0 && wikiMaps.Count > 0)
                notes.Add("wiki: maps from the objectives only, location empty");
            if (tdMaps.Count > 0 || wikiMaps.Count > 0)
                Add(Maps, Join(tdMaps.Order()), Join(wikiMaps.Order()), VerdictOf(tdMaps, wikiMaps), notes);
        }

        HandOvers(q, page, cat, Add);

        // Needed keys: tarkov.dev's against the keys the items table and the objectives name.
        {
            var wikiKeys = page.Items.SelectMany(r => r.Items).Concat(page.Objectives.SelectMany(o => o.Links))
                .Select(l => l.Target).Distinct()
                .Select(t => (Title: t, Ids: cat.ResolveItem(t).Where(id => cat.Items.TryGetValue(id, out var i) && i.IsKey).ToList()))
                .Where(k => k.Ids.Count > 0 || k.Title.EndsWith(" key", StringComparison.OrdinalIgnoreCase) || k.Title.EndsWith(" keycard", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var tdKeys = q.NeededKeys.ToHashSet();
            var wikiIds = wikiKeys.Select(k => k.Ids.FirstOrDefault(tdKeys.Contains) ?? k.Ids.FirstOrDefault() ?? "wiki:" + k.Title).ToHashSet();
            var notes = wikiKeys.Where(k => k.Ids.Count == 0).Select(k => $"wiki: key {k.Title} not found in tarkov.dev's items").ToList();
            if (tdKeys.Count > 0 || wikiIds.Count > 0)
                Add(Keys, Join(tdKeys.Select(cat.ItemName).Order()), Join(wikiIds.Select(k => k.StartsWith("wiki:", StringComparison.Ordinal) ? k[5..] : cat.ItemName(k)).Order()),
                    VerdictOf(tdKeys, wikiIds), notes);
        }

        if (page.Kappa is { } kappa)
            Add(Kappa, YesNo(q.Kappa), YesNo(kappa), q.Kappa == kappa ? Agree : Differ, page.Historical ? ["wiki: historical content"] : null);
        if (page.Lightkeeper is { } lk)
            Add(Lightkeeper, YesNo(q.Lightkeeper), YesNo(lk), q.Lightkeeper == lk ? Agree : Differ);
        return claims;
    }

    // Each hand-over objective against the wiki's row for its item: the items table's, else an objective line that
    // links the item; then the wiki's hand-over rows no objective took.
    private static void HandOvers(TdQuest q, WikiQuestPage page, Catalogue cat,
        Action<string, string, string, string, List<string>?, IReadOnlyList<Needs>?, IReadOnlyList<Needs>?> add)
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
                count ??= WikiText.FirstNumber(line.Plain) ?? (find is null ? null : WikiText.FirstNumber(find.Plain));
                if (fir is null && (line.Plain.Contains("in raid", StringComparison.OrdinalIgnoreCase) || find is not null))
                    fir = true;
                if (row is null)
                    notes.Add("wiki: from an objective line, no items table row");
            }
            if (row is null && line is null)
            {
                // The wiki names other items only where every hand-over it lists names one; a line that names a kind of
                // item in words ("military electronic items") can't be compared.
                var unnamed = page.Objectives.Any(l => HandOverLine(l) && !l.Links.Any(k => cat.ResolveItem(k.Target).Count > 0));
                if (unnamed)
                    notes.Add("wiki: a hand-over line names no item by link");
                var anyHandOver = handOverRows.Count > 0 || page.Objectives.Any(HandOverLine);
                add(HandOverItem, tdName, "none", anyHandOver && !unnamed ? Differ : WikiSilent, notes, null, null);
                continue;
            }
            var wikiName = row is not null ? Names(row.Items.Select(l => l.Target)) : Names(line!.Links.Where(k => cat.Names(k.Target, items)).Select(k => k.Target));
            add(HandOverItem, tdName, wikiName, Agree, notes, null, null);
            if (o.Count is { } c)
                add(HandOverCount, c.ToString(), count?.ToString() ?? "none", VerdictOf(c, count), null, null, null);
            if (o.Type == "giveItem" && o.FoundInRaid is { } f)
                add(HandOverFir, YesNo(f), fir is { } w ? YesNo(w) : "none", fir is null ? WikiSilent : f == fir ? Agree : Differ, null, null, null);
        }
        foreach (var r in handOverRows.Where(r => !used.Contains(r)))
            add(HandOverItem, "none", Names(r.Items.Select(l => l.Target)), TarkovDevSilent, null, null, null);
    }

    private static bool IsHandOver(WikiItemRow r) => r.Requirement.Contains("hand", StringComparison.OrdinalIgnoreCase);

    private static bool HandOverLine(WikiObjectiveLine l) => l.Plain.StartsWith("Hand over", StringComparison.OrdinalIgnoreCase);

    private static Claim Settle(Claim c, QuestHistory? history, Catalogue cat, IReadOnlyList<Needs>? tdNeeds, IReadOnlyList<Needs>? wikiNeeds)
    {
        if (c.Verdict == Agree)
            return c with { SettledBy = ByAgree };
        // The history first where it rules out a side: it outweighs the rule by kind, which only says which source
        // is usually right.
        var notes = c.Notes.ToList();
        string? tdOut = null, wikiOut = null;
        if (history is not null)
        {
            tdOut = (tdNeeds ?? []).Select(n => history.Disproves(n.Quest, n.Prerequisite, n.State, cat.QuestName)).FirstOrDefault(r => r is not null);
            wikiOut = (wikiNeeds ?? []).Select(n => history.Disproves(n.Quest, n.Prerequisite, n.State, cat.QuestName)).FirstOrDefault(r => r is not null);
            if (tdOut is not null)
                notes.Add($"{tdOut} (rules out tarkov.dev)");
            if (wikiOut is not null)
                notes.Add($"{wikiOut} (rules out the wiki)");
        }
        var by = (c.Verdict, tdOut, wikiOut) switch
        {
            (_, not null, null) or (_, null, not null) => ByHistory,
            (WikiSilent, _, _) => Uncontested,
            _ when GameDerived.Contains(c.FactKind) => ByTarkovDev,
            (TarkovDevSilent, _, _) when Unlocks.Contains(c.FactKind) => ByWiki,
            _ => Open,
        };
        return c with { SettledBy = by, Notes = notes };
    }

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
    /// equals the value; pages that give neither are counted apart.
    /// </summary>
    public static (List<VariableUse> Uses, string Text, int Consistent, int Variables) VariableTable(
        IEnumerable<(TdQuest Quest, WikiQuestPage? Page)> quests)
    {
        var uses = quests.SelectMany(x => x.Quest.Variables.Select(v => new VariableUse(v.VariableId, x.Quest.Name, v.Value, x.Page?.LoyaltyLevel, x.Page?.LoyaltyQuests)))
            .OrderBy(u => u.VariableId, StringComparer.Ordinal).ThenBy(u => u.Value).ThenBy(u => u.Quest, StringComparer.Ordinal).ToList();
        var text = new StringBuilder();
        var consistent = 0;
        var groups = uses.GroupBy(u => u.VariableId).ToList();
        foreach (var g in groups)
        {
            var levels = g.Select(u => u.WikiLoyalty).OfType<int>().Distinct().ToList();
            var matches = g.Count(u => u.WikiLoyaltyQuests == u.Value);
            var silent = g.Count(u => u.WikiLoyalty is null && u.WikiLoyaltyQuests is null);
            var ok = levels.Count == 1 && matches == g.Count();
            if (ok)
                consistent++;
            text.AppendLine($"  {g.Key}: wiki LL {(levels.Count == 0 ? "none" : string.Join("/", levels))}, LL quests = value on {matches} of {g.Count()} quests"
                            + (silent > 0 ? $", {silent} pages give neither" : "") + $" -> {(ok ? "consistent" : "NOT consistent")}");
            foreach (var u in g)
                text.AppendLine($"      {u.Quest}: value {u.Value}, wiki LL {u.WikiLoyalty?.ToString() ?? "-"}, LL quests {u.WikiLoyaltyQuests?.ToString() ?? "-"}");
        }
        return (uses, text.ToString(), consistent, groups.Count);
    }
}
