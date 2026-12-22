namespace Shturmap.Session;

/// <summary>An open objective with a place on the raid's map, measured from the raid-map fix (docs/QUESTVIEW.md §8).</summary>
/// <param name="Distance">The unrounded horizontal distance to its nearest possible place, in metres.</param>
/// <param name="QuestOrder">Its quest's place in the raid card's order; ties of the raid's first choice go by it.</param>
/// <param name="ObjectiveOrder">Its place in its quest's objectives.</param>
public sealed record RaidCandidate(string QuestId, string ObjectiveId, double Distance, int QuestOrder, int ObjectiveOrder);

/// <summary>What a quest strip tab says under its name (§8): the first that applies of Pinned, Shown, After, Picked.</summary>
public enum RaidTabLabel
{
    Pinned,
    Shown,
    After,
    Picked,
}

/// <summary>A tab of the raid's quest strip.</summary>
/// <param name="PickSlot">Its pick colour's slot, or null for an unpicked quest (Amber).</param>
public sealed record RaidTab(string QuestId, RaidTabLabel Label, int? PickSlot);

/// <summary>
/// What NEXT names in a raid (docs/QUESTVIEW.md §8, *Which quest*; owner, 2026-12-22), the one decision behind NEXT's
/// row, the guide line and the quest the raid's details show, and whether those are open, for one raid. NEXT is the
/// nearest open objective with a place on the raid's map among the marked quests; where none of them has one, among all.
/// It stays until another of the same set is closer by at least max(15 m, 15 % of its distance), an exact tie keeping it;
/// with none yet a tie goes to the raid card's order, then the objective's. A pin (owner, 2026-12-20) opens its quest in
/// the right-hand pane and leaves the rail with NEXT's; it holds until Unpin or the raid's end. Nothing here runs on a
/// timer: it is decided at a new position, a tick, a mark, a quest starting, completing or failing, and new data.
/// </summary>
public sealed class RaidDetails
{
    /// <summary>The margin's floor in metres, and its share of the shown objective's distance.</summary>
    public const double MarginMetres = 15, MarginShare = 0.15;

    private (string Quest, string Objective)? _next;

    // Whether the marked quests decided the objective above.
    private bool _byMarks;

    /// <summary>The quest pinned into the right-hand pane, or null: no pane.</summary>
    public string? Pinned { get; private set; }

    /// <summary>Closed by Close details or Esc: they stay closed through every later event of this raid.</summary>
    public bool Closed { get; private set; }

    /// <summary>Whether they have opened by themselves this raid (at its first map objective).</summary>
    public bool Opened { get; private set; }

    /// <summary>The objective decided last, or null.</summary>
    public (string Quest, string Objective)? Next => _next;

    /// <summary>
    /// The objective that is next, from <paramref name="candidates"/> (empty before a first fix: "Waiting for your
    /// position", no quest) and the marked quests. Opens the details by themselves at the raid's first map objective.
    /// </summary>
    public (string Quest, string Objective)? Decide(IReadOnlyList<RaidCandidate> candidates, IReadOnlySet<string> marks, bool hasMapObjective)
    {
        if (hasMapObjective && !Opened)
            Opened = true;
        var marked = candidates.Where(c => marks.Contains(c.QuestId)).ToList();
        var byMarks = marked.Count > 0;
        var set = byMarks ? marked : candidates;
        // None yet, it left the set (ticked, done, failed, no longer placed), or marks begin or cease to decide: the
        // nearest at once, without the margin.
        var held = byMarks == _byMarks && _next is { } next ? set.FirstOrDefault(c => c.QuestId == next.Quest && c.ObjectiveId == next.Objective) : null;
        _byMarks = byMarks;
        var best = set.OrderBy(c => c.Distance).ThenBy(c => c.QuestOrder).ThenBy(c => c.ObjectiveOrder).FirstOrDefault();
        if (best is not null && held is not null && held.Distance - best.Distance < Math.Max(MarginMetres, MarginShare * held.Distance))
            best = held;
        _next = best is null ? null : (best.QuestId, best.ObjectiveId);
        return _next;
    }

    /// <summary>Whether the details stand open now.</summary>
    public bool Open => Opened && !Closed;

    private (string Quest, object Details)? _kept;

    /// <summary>
    /// The details to show of <paramref name="quest"/>: the fresh ones where they could be made, kept while it is pinned;
    /// where the catalogue has dropped the pinned quest (<paramref name="fresh"/> null), its last accepted details (§8,
    /// *When it is decided again*: a pin keeps its last accepted quest details if the catalogue removes its id).
    /// </summary>
    public T? DetailsOf<T>(string quest, T? fresh) where T : class
    {
        if (fresh is not null)
        {
            _kept = quest == Pinned ? (quest, fresh) : null;
            return fresh;
        }
        return quest == Pinned && _kept is { } kept && kept.Quest == quest ? kept.Details as T : null;
    }

    /// <summary>A quest's book, a strip tab or Pin: that quest is held in the pane until Unpin or the raid's end; the rail
    /// is not touched.</summary>
    public void Pin(string questId) => Pinned = questId;

    /// <summary>Unpin in the pane: no pane; the rail stays with NEXT.</summary>
    public void Unpin()
    {
        Pinned = null;
        _kept = null;
    }

    /// <summary>Close details or Esc: closed for the rest of the raid; a pin is kept.</summary>
    public void Close() => Closed = true;

    /// <summary>Quest details on the map: open again on NEXT's quest.</summary>
    public void Reopen()
    {
        Closed = false;
        Opened = true;
    }

    /// <summary>A transit without a raid's end: the pin and a closing are kept; NEXT is chosen afresh on the new map.</summary>
    public void Transit() => _next = null;

    /// <summary>A raid's end or a cancelled loading: the next raid starts afresh, opening by itself.</summary>
    public void End()
    {
        Pinned = null;
        _kept = null;
        Closed = false;
        Opened = false;
        _next = null;
    }

    /// <summary>
    /// The quest strip (§8): every picked quest not yet complete, the shown quest first where it isn't picked, After (the
    /// next other quest in NEXT's picked-first order) where it isn't picked; once each; shown, after, then the picks in
    /// pick order; each labelled Pinned, Shown, After or Picked, the first that applies.
    /// </summary>
    /// <param name="picks">The picked quests in pick order, each with its colour's slot.</param>
    /// <param name="complete">Quests complete in the log: no tab.</param>
    /// <param name="next">Open placed objectives as NEXT orders them: among the picks by distance, then the rest by
    /// distance; their quests, in that order (repeats allowed).</param>
    public static IReadOnlyList<RaidTab> Strip(string? shown, string? pinned, IReadOnlyList<(string QuestId, int Slot)> picks, IReadOnlySet<string> complete,
        IReadOnlyList<string> next)
    {
        var slots = picks.GroupBy(p => p.QuestId).ToDictionary(g => g.Key, g => g.First().Slot, StringComparer.Ordinal);
        var after = next.FirstOrDefault(q => q != shown);
        var order = new List<string>();
        if (shown is not null)
            order.Add(shown);
        if (after is not null)
            order.Add(after);
        order.AddRange(picks.Select(p => p.QuestId).Where(q => !complete.Contains(q)));
        RaidTabLabel Label(string q) => q == pinned ? RaidTabLabel.Pinned : q == shown ? RaidTabLabel.Shown : q == after ? RaidTabLabel.After : RaidTabLabel.Picked;
        return order.Distinct(StringComparer.Ordinal)
            .Select(q => new RaidTab(q, Label(q), slots.TryGetValue(q, out var slot) ? slot : null))
            .ToList();
    }
}
