using System.Globalization;
using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>
/// The quest view's state chips (docs/QUESTVIEW.md §3, *State filters*). Available and Locked are not offered: the logs
/// give no quest either state (owner, 2026-12-13: a quest the logs never showed keeps Not started and stays outside both
/// until there is evidence), so they would never match (build ruling, QUESTVIEW.md §3).
/// </summary>
public enum QuestChip
{
    Active,
    Done,
    Kappa,
}

/// <summary>What the logs say of a quest, as the quest view marks it (docs/QUESTVIEW.md §3, §11).</summary>
public enum QuestMark
{
    /// <summary>No resolved observation: today's Not started, without a state mark.</summary>
    NotStarted,
    Active,

    /// <summary>Completed in the log, or implied by a later quest that needs it.</summary>
    Done,

    /// <summary>Failed in the log: the word Failed, in none of the state chips (owner, 2026-12-13).</summary>
    Failed,
}

/// <summary>The list's filters: any number of chips (OR), one trader (null for all) and the search's text; the three
/// combine with AND (docs/QUESTVIEW.md §3).</summary>
public sealed record QuestFilter(IReadOnlySet<QuestChip> Chips, string? Trader, string Search)
{
    public static QuestFilter None { get; } = new(new HashSet<QuestChip>(), null, "");

    /// <summary>The search's text as it matches: trimmed.</summary>
    public string Query => Search.Trim();

    public QuestFilter WithChip(QuestChip chip)
    {
        var chips = new HashSet<QuestChip>(Chips);
        if (!chips.Remove(chip))
            chips.Add(chip);
        return this with { Chips = chips };
    }

    /// <summary>A portrait clicked: that trader's quests, or all again when it is the one held.</summary>
    public QuestFilter WithTrader(string trader) => this with { Trader = Trader == trader ? null : trader };

    public bool Equals(QuestFilter? other) =>
        other is not null && Chips.SetEquals(other.Chips) && Trader == other.Trader && Search == other.Search;

    public override int GetHashCode() => HashCode.Combine(Chips.Count, Trader, Search);
}

/// <summary>A quest as a row of the list shows it.</summary>
/// <param name="Level">The player level it opens at; 0 where the data names none.</param>
public sealed record QuestRow(string QuestId, string Name, ObjectiveKind Kind, string? TraderId, string TraderName, int Level, QuestMark Mark,
    bool Kappa, bool Lightkeeper);

/// <summary>A group of the list (docs/QUESTVIEW.md §3): <see cref="QuestList.ActiveGroup"/>, or a trader's
/// ("trader:" and its id). The id stays the same whatever language the head is in (§12, *Row identity*).</summary>
public sealed record QuestGroup(string Id, string Head, IReadOnlyList<QuestRow> Rows);

/// <summary>Something a trader sells or barters once a quest is done (docs/QUESTVIEW.md §4, §7).</summary>
public sealed record QuestUnlock(string ItemId, string ItemName, bool Barter, string TraderId, string TraderName, int Loyalty, string QuestId,
    string QuestName)
{
    /// <summary>The item whose icon pictures it: a gun's default preset, else the item itself.</summary>
    public string PictureId { get; init; } = ItemId;

    /// <summary>"Prapor · loyalty 2 · after Gunsmith", the search's Unlocks row.</summary>
    public string Line => SessionTexts.QuestViewUnlockLine(trader: TraderName, level: Loyalty, quest: QuestName);

    /// <summary>"for sale at Prapor, loyalty 2" or "barter at Prapor, loyalty 2", the details' Unlocks row.</summary>
    public string Offer => Barter ? SessionTexts.QuestViewBarterAt(trader: TraderName, level: Loyalty) : SessionTexts.QuestViewForSaleAt(trader: TraderName, level: Loyalty);
}

/// <summary>A goal's count (docs/QUESTVIEW.md §3, *Goal rows*): its marked quests done, of all of them.</summary>
public sealed record QuestGoal(int Done, int All)
{
    public int Left => All - Done;
}

/// <summary>The list as the filters leave it.</summary>
/// <param name="Groups">Active first, then one per trader in the strip's order; none empty.</param>
/// <param name="Unlocks">While a search is typed, the unlocks it matches, in the catalogue's order.</param>
/// <param name="Matching">The quests the filters and the search leave, once each.</param>
/// <param name="FirstMatch">The first of them in catalogue order, or null.</param>
/// <param name="SearchLine">"3 quests and 1 unlock match "flare"" while a search is typed, else null.</param>
/// <param name="Kappa">Kappa's count, or null where the data marks no quest for it.</param>
/// <param name="Lightkeeper">Lightkeeper's count, or null where the data marks no quest for him (tarkov.dev marks none).</param>
/// <param name="SingleUnlock">The one unlock the search matches, where it holds a word of three characters or more:
/// its quest is chosen (§4).</param>
public sealed record QuestListView(
    IReadOnlyList<QuestGroup> Groups,
    IReadOnlyList<QuestUnlock> Unlocks,
    IReadOnlySet<string> Matching,
    string? FirstMatch,
    string? SearchLine,
    QuestGoal? Kappa,
    QuestGoal? Lightkeeper,
    QuestUnlock? SingleUnlock);

/// <summary>A quest named in the details (what it needs, what it opens), to choose.</summary>
/// <param name="Text">Its name, or "Shady Business: Started or Completed" where the need accepts other states than
/// completion (docs/QUESTVIEW.md §5, §13).</param>
/// <param name="Known">The data has the quest: a chip chooses it. A missing reference stays a named need (§5).</param>
public sealed record QuestLink(string QuestId, string Text, ObjectiveKind Kind, QuestMark Mark, bool Known = true);

/// <summary>The details of the chosen quest out of a raid (docs/QUESTVIEW.md §7): the quest card's view, and what the
/// view adds to it.</summary>
/// <param name="State">"Active · from the game log, 1 Jan", "Done · because … needs it", "Not started" (§7).</param>
/// <param name="NeedsLevel">"Level 15", where the quest opens at a level above one; empty otherwise.</param>
public sealed record QuestDetails(QuestCardView Card, string State, QuestMark Mark, IReadOnlyList<QuestLink> Needs, string NeedsLevel,
    IReadOnlyList<QuestLink> Opens, IReadOnlyList<QuestUnlock> TraderUnlocks);

/// <summary>
/// The quest view's list, search and details out of a raid (docs/QUESTVIEW.md §3, §4, §7), from the data and the quest
/// states the logs gave alone.
/// </summary>
public static class QuestList
{
    /// <summary>The Active group's id (§12, *Row identity*).</summary>
    public const string ActiveGroup = "active";

    /// <summary>A trader's group's id.</summary>
    public static string TraderGroup(string traderId) => "trader:" + traderId;

    /// <summary>A quest's mark from its resolved state.</summary>
    public static QuestMark MarkOf(QuestStatus? status) => status?.State switch
    {
        QuestState.Active => QuestMark.Active,
        QuestState.Completed => QuestMark.Done,
        QuestState.Failed => QuestMark.Failed,
        _ => QuestMark.NotStarted,
    };

    /// <summary>The list with its filters, the search's unlocks and the goals' counts.</summary>
    public static QuestListView Build(GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests, QuestFilter filter)
    {
        var pieces = Pieces(filter.Query);
        var unlocks = Unlocks(data, sources);
        var unlockNames = unlocks.ToLookup(u => u.QuestId, u => u.ItemName);
        var rows = data.Tasks.Values.Select(t => Row(data, quests, t)).ToList();

        // A quest shows when it matches any chosen chip, the trader and the search (§3).
        bool Shows(QuestRow row) =>
            (filter.Chips.Count == 0 || filter.Chips.Any(c => Chip(c, row)))
            && (filter.Trader is null || row.TraderId == filter.Trader)
            && (pieces.Count == 0 || Matches(pieces, Haystack(data, data.Tasks[row.QuestId], unlockNames[row.QuestId])));
        var shown = rows.Where(Shows).ToList();

        var groups = new List<QuestGroup>();
        var active = ByLevel(data, shown.Where(r => r.Mark == QuestMark.Active));
        if (active.Count > 0)
            groups.Add(new QuestGroup(ActiveGroup, SessionTexts.QuestViewActive, active));
        // One group per trader in the strip's order (tarkov.dev's), a trader the list doesn't know after them; its head
        // counts all its quests, whatever the filters (§3, *Counts and ties*).
        var order = data.Traders.Keys.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i, StringComparer.Ordinal);
        foreach (var trader in rows.Select(r => r.TraderId ?? "").Distinct().OrderBy(t => order.GetValueOrDefault(t, int.MaxValue)))
        {
            var all = rows.Where(r => (r.TraderId ?? "") == trader).ToList();
            var mine = ByLevel(data, shown.Where(r => (r.TraderId ?? "") == trader));
            if (mine.Count == 0)
                continue;
            var name = all[0].TraderName.Length > 0 ? all[0].TraderName : trader;
            groups.Add(new QuestGroup(TraderGroup(trader), SessionTexts.QuestViewTraderHead(trader: name, done: all.Count(r => r.Mark == QuestMark.Done), count: all.Count), mine));
        }

        var matchedUnlocks = pieces.Count == 0 ? [] : unlocks.Where(u => Matches(pieces, $"{u.ItemName}\n{u.TraderName}\n{KindWord(u)}")).ToList();
        var line = pieces.Count == 0 ? null : SessionTexts.QuestViewSearchCount(quests: shown.Count, unlocks: matchedUnlocks.Count, text: filter.Query);
        var single = matchedUnlocks.Count == 1 && pieces.Any(p => p.Length >= 3) ? matchedUnlocks[0] : null;
        return new QuestListView(groups, matchedUnlocks, shown.Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal), shown.FirstOrDefault()?.QuestId,
            line, Goal(rows.Where(r => r.Kappa)), Goal(rows.Where(r => r.Lightkeeper)), single);
    }

    /// <summary>
    /// The quest chosen after the search changed (§4): the one unlock's quest where one qualifies; else the chosen one
    /// while it matches, the first match where it doesn't, and the chosen one where nothing matches.
    /// </summary>
    public static string? ChooseAfterSearch(QuestListView view, string? chosen) =>
        view.SingleUnlock is { } unlock ? unlock.QuestId
        : chosen is not null && view.Matching.Contains(chosen) ? chosen
        : view.FirstMatch ?? chosen;

    /// <summary>
    /// The quest chosen when the data changed (§2, *View memory*): the one chosen while the data still has it, else the
    /// first quest in the catalogue's order; none without a catalogue.
    /// </summary>
    public static string? Reconcile(string? chosen, GameData? data) =>
        data is null ? null : chosen is not null && data.Tasks.ContainsKey(chosen) ? chosen : data.Tasks.Keys.FirstOrDefault();

    /// <summary>A trader filter whose trader the data no longer has lets go (§2, *View memory*).</summary>
    public static QuestFilter ReconcileFilter(QuestFilter filter, GameData? data) =>
        filter.Trader is { } trader && data is not null && data.Tasks.Values.All(t => t.Trader != trader) ? filter with { Trader = null } : filter;

    /// <summary>
    /// The filters with a quest card's link (§2): each that would hide the quest is cleared, the others stay.
    /// </summary>
    public static QuestFilter Reveal(QuestFilter filter, string questId, GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests)
    {
        if (!data.Tasks.TryGetValue(questId, out var task))
            return filter;
        var row = Row(data, quests, task);
        if (filter.Chips.Count > 0 && !filter.Chips.Any(c => Chip(c, row)))
            filter = filter with { Chips = new HashSet<QuestChip>() };
        if (filter.Trader is not null && filter.Trader != row.TraderId)
            filter = filter with { Trader = null };
        var pieces = Pieces(filter.Query);
        if (pieces.Count > 0 && !Matches(pieces, Haystack(data, task, Unlocks(data, sources).Where(u => u.QuestId == questId).Select(u => u.ItemName))))
            filter = filter with { Search = "" };
        return filter;
    }

    /// <summary>The details of a quest (§7), or null where the data has none of that id.</summary>
    public static QuestDetails? Details(GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests, string questId,
        IReadOnlyDictionary<string, DateOnly>? ticks = null)
    {
        if (QuestCards.Build(data, quests, questId, sources: sources, ticks: ticks) is not { } card)
            return null;
        var task = data.Tasks[questId];
        var status = quests.GetValueOrDefault(questId);
        var needs = (task.TaskRequirements ?? []).Select(r => Need(data, quests, r)).ToList();
        var opens = ByLevel(data, data.Tasks.Values.Where(t => t.TaskRequirements?.Any(r => r.Task == questId) == true).Select(t => Row(data, quests, t)))
            .Select(r => new QuestLink(r.QuestId, r.Name, r.Kind, r.Mark))
            .ToList();
        var level = task.MinPlayerLevel is > 1 and var l ? SessionTexts.QuestViewNeedsLevel(playerLevel: l) : "";
        return new QuestDetails(card, StateLine(status), MarkOf(status), needs, level, opens,
            Unlocks(data, sources).Where(u => u.QuestId == questId).ToList());
    }

    /// <summary>
    /// The details' state line (§7): "Active · from the game log, 1 Jan", "Done · from the game log, 1 Jan", "Done ·
    /// because … needs it", "Failed · from the game log, 1 Jan", or "Not started" for a quest the logs never showed.
    /// </summary>
    public static string StateLine(QuestStatus? status)
    {
        if (status is null || status.State == QuestState.NotStarted)
            return SessionTexts.QuestNotStarted;
        var state = status.State switch
        {
            QuestState.Active => SessionTexts.QuestActive,
            QuestState.Completed => SessionTexts.QuestViewDone,
            _ => SessionTexts.QuestLost,
        };
        var source = status.Source switch
        {
            ObservationSource.Log => SessionTexts.QuestStateFromLog(day: status.At is { } at ? UiLanguage.DayMonth(at) : null),
            _ when status.ImpliedBy is { } later => SessionTexts.QuestStateImplied(quest: later),
            _ => null,
        };
        return source is null ? state : $"{state} · {source}";
    }

    /// <summary>The word a state names in a tooltip and a screen reader's name: Active, Done, Failed, Not started.</summary>
    public static string StateWord(QuestMark mark) => mark switch
    {
        QuestMark.Active => SessionTexts.QuestActive,
        QuestMark.Done => SessionTexts.QuestViewDone,
        QuestMark.Failed => SessionTexts.QuestLost,
        _ => SessionTexts.QuestNotStarted,
    };

    /// <summary>
    /// Every unlock: a trader's sale or barter with a quest that unlocks it, the quest in the data, once per
    /// (item, sale or barter, trader, loyalty, quest), in the catalogue's order: the items' sales, then the barters (§4).
    /// </summary>
    public static IReadOnlyList<QuestUnlock> Unlocks(GameData data, ItemSources? sources)
    {
        if (sources is null)
            return [];
        var list = new List<QuestUnlock>();
        var seen = new HashSet<(string, bool, string, int, string)>();
        void Add(string itemId, bool barter, string trader, int loyalty, string? questId)
        {
            if (questId is null || !data.Tasks.TryGetValue(questId, out var task) || !seen.Add((itemId, barter, trader, loyalty, questId)))
                return;
            list.Add(new QuestUnlock(itemId, data.ItemName(itemId), barter, trader, data.TraderName(trader) is { Length: > 0 } name ? name : trader, loyalty,
                questId, task.Name) { PictureId = sources.PictureId(itemId) });
        }
        foreach (var item in sources.Items.Values)
            foreach (var offer in item.BuyFromTrader ?? [])
                Add(item.Id, false, offer.Trader, offer.MinTraderLevel, offer.TaskUnlock);
        foreach (var barter in sources.Barters.SelectMany(g => g))
            if (barter.OfferedItem is { } offered)
                Add(offered.Item, true, barter.Trader, barter.MinTraderLevel, barter.TaskUnlock);
        return list;
    }

    // ---- the parts ----

    internal static QuestRow Row(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task) =>
        new(task.Id, task.Name, QuestCards.KindOf(task), task.Trader, data.TraderName(task.Trader), task.MinPlayerLevel ?? 0,
            MarkOf(quests.GetValueOrDefault(task.Id)), task.KappaRequired, task.LightkeeperRequired);

    private static bool Chip(QuestChip chip, QuestRow row) => chip switch
    {
        QuestChip.Active => row.Mark == QuestMark.Active,
        QuestChip.Done => row.Mark == QuestMark.Done,
        _ => row.Kappa,
    };

    // By sort level; at one level a quest after the quests it needs in the list, other ties in the catalogue's order (§3).
    internal static List<QuestRow> ByLevel(GameData data, IEnumerable<QuestRow> rows)
    {
        var sorted = new List<QuestRow>();
        foreach (var tie in rows.GroupBy(r => SortLevel(data, r.QuestId)).OrderBy(g => g.Key))
        {
            var left = tie.ToList();
            var ids = left.Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal);
            while (left.Count > 0)
            {
                // The first whose needs here are placed; in a cycle none is, so the first left.
                var next = left.FirstOrDefault(r => data.Tasks[r.QuestId].TaskRequirements?.All(n => !ids.Contains(n.Task)) ?? true) ?? left[0];
                left.Remove(next);
                ids.Remove(next.QuestId);
                sorted.Add(next);
            }
        }
        return sorted;
    }

    // A quest's own level above 0, else the highest sort level among the quests it needs, else 0 (§3, owner,
    // 2026-12-18): it walks levelless needs until a levelled quest, each quest once, so a cycle ends.
    private static int SortLevel(GameData data, string questId)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int Of(string id)
        {
            if (!seen.Add(id) || !data.Tasks.TryGetValue(id, out var task))
                return 0;
            return task.MinPlayerLevel is > 0 and var own ? own : (task.TaskRequirements ?? []).Select(n => Of(n.Task)).DefaultIfEmpty(0).Max();
        }
        return Of(questId);
    }

    private static QuestGoal? Goal(IEnumerable<QuestRow> marked)
    {
        var list = marked.ToList();
        return list.Count == 0 ? null : new QuestGoal(list.Count(r => r.Mark == QuestMark.Done), list.Count);
    }

    internal static QuestLink Need(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTaskRequirement requirement)
    {
        if (!data.Tasks.TryGetValue(requirement.Task, out var task))
            return new QuestLink(requirement.Task, requirement.Task, ObjectiveKind.Trader, QuestMark.NotStarted, Known: false);
        var statuses = requirement.Status ?? [];
        // A need is the quest done unless it names other states: then they are alternatives, said in words (§5).
        var text = statuses.Count == 0 || statuses.All(s => s.Equals("complete", StringComparison.OrdinalIgnoreCase)) ? task.Name
            : SessionTexts.QuestViewConditionalNeed(quest: task.Name, statuses: string.Join(SessionTexts.QuestViewOr, statuses.Select(StatusWord)));
        return new QuestLink(task.Id, text, QuestCards.KindOf(task), MarkOf(quests.GetValueOrDefault(task.Id)));
    }

    private static string StatusWord(string status) => status.ToLowerInvariant() switch
    {
        "active" => SessionTexts.QuestViewStarted,
        "complete" => SessionTexts.QuestDone,
        "failed" => SessionTexts.QuestLost,
        "notstarted" => SessionTexts.QuestNotStarted,
        _ => status,
    };

    private static string KindWord(QuestUnlock unlock) => unlock.Barter ? SessionTexts.QuestViewKindBarter : SessionTexts.QuestViewKindSale;

    /// <summary>The search's pieces: the text split on runs of whitespace (§4).</summary>
    public static IReadOnlyList<string> Pieces(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Every piece somewhere in the haystack, ignoring case as the language in use does.
    private static bool Matches(IReadOnlyList<string> pieces, string haystack)
    {
        var compare = UiLanguage.Culture.CompareInfo;
        return pieces.All(p => compare.IndexOf(haystack, p, CompareOptions.IgnoreCase) >= 0);
    }

    // What a quest's search looks in (§4): its name, its trader, its objectives' texts, maps and items, and what its
    // completion unlocks; one field a line, so no piece spans two.
    private static string Haystack(GameData data, ApiTask task, IEnumerable<string> unlockNames)
    {
        var parts = new List<string> { task.Name, data.TraderName(task.Trader) };
        var maps = new List<string>();
        if (task.Map is { } map)
            maps.Add(map);
        foreach (var o in task.Objectives ?? [])
        {
            if (o.Description is { Length: > 0 } text)
                parts.Add(text);
            maps.AddRange(QuestCards.MapIds(o));
            foreach (var item in (o.Items ?? []).Concat(o.UseAny ?? []).Concat(new[] { o.QuestItem, o.MarkerItem }.OfType<string>()))
                if (data.ItemNames.TryGetValue(item, out var name))
                    parts.Add(name);
        }
        parts.AddRange(QuestCards.MapNameList(data, maps));
        parts.AddRange(unlockNames);
        return string.Join('\n', parts);
    }
}
