using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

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

/// <summary>What stands in place of the distance of an objective without a place on the raid's map (§8, §11).</summary>
public enum RaidInstead
{
    /// <summary>Done with a trader or in the hideout, once out of the raid.</summary>
    AfterRaid,

    /// <summary>Anywhere on this map.</summary>
    Anywhere,

    /// <summary>On other maps: their names.</summary>
    OtherMaps,

    /// <summary>Nothing: no map is known for it or it isn't got on one; the line under it says so.</summary>
    Nothing,
}

/// <summary>
/// Which quest the raid's details show (docs/QUESTVIEW.md §8, *Which quest: Nearest and Pinned*; owner, 2026-12-12) and
/// whether they are open, for one raid. Nearest is the default: the quest of the nearest open objective with a place on
/// the raid's map; the shown objective stays until another is closer by at least max(15 m, 15 % of its distance), an
/// exact tie keeping it; with none shown yet a tie goes to the raid card's order, then the objective's. A pin (owner,
/// 2026-12-20) opens its quest in the right-hand pane and leaves the rail in Nearest; it holds until Unpin or the raid's end. Nothing here runs on a timer: it is decided at a new position, a tick, a quest
/// starting, completing or failing, and new data.
/// </summary>
public sealed class RaidDetails
{
    /// <summary>The margin's floor in metres, and its share of the shown objective's distance.</summary>
    public const double MarginMetres = 15, MarginShare = 0.15;

    /// <summary>
    /// What an open objective without a distance says instead. A story objective without a map is never "Anywhere" unless
    /// it was read to be, and a note to get is no hand-over for after the raid.
    /// </summary>
    /// <param name="here">Whether the raid's map lists it.</param>
    public static RaidInstead Instead(ApiTask task, ApiObjective? objective, ObjectiveKind kind, bool here, string? raidMap)
    {
        var note = objective is { Type: "condition" } && !QuestCards.Placeless(objective);
        if (kind == ObjectiveKind.Trader && !note)
            return RaidInstead.AfterRaid;
        var maps = objective?.Maps ?? [];
        if (task.Story is not null && objective is not null && maps.Count == 0 && !here)
            return objective.NoMap == NoMapReason.Anywhere ? RaidInstead.Anywhere : RaidInstead.Nothing;
        return maps.Count == 0 || here || raidMap is not null && maps.Contains(raidMap) ? RaidInstead.Anywhere : RaidInstead.OtherMaps;
    }

    private (string Quest, string Objective)? _incumbent;

    /// <summary>The quest pinned into the right-hand pane, or null: no pane.</summary>
    public string? Pinned { get; private set; }

    /// <summary>Closed by Close details or Esc: they stay closed through every later event of this raid.</summary>
    public bool Closed { get; private set; }

    /// <summary>Whether they have opened by themselves this raid (at its first map objective).</summary>
    public bool Opened { get; private set; }

    /// <summary>The objective Nearest shows, or null.</summary>
    public (string Quest, string Objective)? Incumbent => _incumbent;

    /// <summary>
    /// The quest shown in the rail: Nearest decided from <paramref name="candidates"/> (empty before a first fix:
    /// "Waiting for your position", no quest). Opens the details by themselves at the raid's first map objective.
    /// </summary>
    public string? Decide(IReadOnlyList<RaidCandidate> candidates, bool hasMapObjective)
    {
        if (hasMapObjective && !Opened)
            Opened = true;
        return Nearest(candidates);
    }

    /// <summary>Whether the details stand open now.</summary>
    public bool Open => Opened && !Closed;

    // Nearest with its margin (§8, *The 15 m and 15 % rule*).
    private string? Nearest(IReadOnlyList<RaidCandidate> candidates)
    {
        if (candidates.Count == 0)
        {
            _incumbent = null;
            return null;
        }
        var best = candidates.OrderBy(c => c.Distance).ThenBy(c => c.QuestOrder).ThenBy(c => c.ObjectiveOrder).First();
        var shown = _incumbent is { } inc ? candidates.FirstOrDefault(c => c.QuestId == inc.Quest && c.ObjectiveId == inc.Objective) : null;
        if (shown is null)
        {
            // None shown yet, or it left the candidates (ticked, done, failed, no longer placed): the nearest at once.
            _incumbent = (best.QuestId, best.ObjectiveId);
            return best.QuestId;
        }
        // Another objective of the same quest updates the contents without changing the quest.
        var sameQuest = candidates.Where(c => c.QuestId == shown.QuestId).MinBy(c => c.Distance)!;
        var challenger = candidates.Where(c => c.QuestId != shown.QuestId).OrderBy(c => c.Distance).ThenBy(c => c.QuestOrder).ThenBy(c => c.ObjectiveOrder)
            .FirstOrDefault();
        var held = sameQuest.Distance < shown.Distance ? sameQuest : shown;
        if (challenger is not null && held.Distance - challenger.Distance >= Math.Max(MarginMetres, MarginShare * held.Distance))
        {
            _incumbent = (challenger.QuestId, challenger.ObjectiveId);
            return challenger.QuestId;
        }
        _incumbent = (held.QuestId, held.ObjectiveId);
        return held.QuestId;
    }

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

    /// <summary>Unpin in the pane: no pane; the rail stays in Nearest.</summary>
    public void Unpin()
    {
        Pinned = null;
        _kept = null;
    }

    /// <summary>Close details or Esc: closed for the rest of the raid; a pin is kept.</summary>
    public void Close() => Closed = true;

    /// <summary>Quest details on the map: open again on the pinned or nearest quest.</summary>
    public void Reopen()
    {
        Closed = false;
        Opened = true;
    }

    /// <summary>A transit without a raid's end: the pin and a closing are kept; Nearest starts afresh on the new map.</summary>
    public void Transit() => _incumbent = null;

    /// <summary>A raid's end or a cancelled loading: the next raid starts afresh, in Nearest, opening by itself.</summary>
    public void End()
    {
        Pinned = null;
        _kept = null;
        Closed = false;
        Opened = false;
        _incumbent = null;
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
