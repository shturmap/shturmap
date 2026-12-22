using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>An open objective with a place on the raid's map, measured from the raid-map fix (docs/QUESTVIEW.md §8).</summary>
/// <param name="Distance">The unrounded horizontal distance to its nearest possible place, in metres.</param>
/// <param name="QuestOrder">Its quest's place in the rail's rows; ties of the raid's first choice go by it.</param>
/// <param name="ObjectiveOrder">Its place in its quest's objectives.</param>
public sealed record RaidCandidate(string QuestId, string ObjectiveId, double Distance, int QuestOrder, int ObjectiveOrder);

/// <summary>What of the raid decides whether its pane stands open, and on which quest (§8, *Opening and closing*).</summary>
/// <param name="Running">The raid runs and isn't a Scav's; while one loads, and for a Scav, there is no pane.</param>
/// <param name="Located">Whether there is a position on the raid's map.</param>
/// <param name="HasPlace">Whether an active quest has an open place on the raid's map.</param>
/// <param name="MarkedHere">The first marked quest, in marking order, with something left to do on the raid's map.</param>
/// <param name="Marked">The first marked quest, whether or not it has.</param>
public sealed record RaidPaneFacts(bool Running, bool Located, bool HasPlace, string? MarkedHere, string? Marked);

/// <summary>The raid's pane as it stands (§8).</summary>
/// <param name="Up">Whether it is open.</param>
/// <param name="Quest">The quest it shows, or would once opened; null where it says only that it waits for a position.</param>
/// <param name="Held">Whether it stays on that quest; else it follows NEXT.</param>
/// <param name="Follows">The quest its <c>Next</c> tab leads to, or null.</param>
/// <param name="Waiting">Whether the raid has no position yet.</param>
/// <param name="Offered">Whether Quest details stands at the map's top right.</param>
public sealed record RaidPaneView(bool Up, string? Quest, bool Held, string? Follows, bool Waiting, bool Offered);

/// <summary>What stands in place of the distance of an objective without a place on the raid's map (§8, §11).</summary>
public enum RaidInstead
{
    /// <summary>Done with a trader or in the hideout, once out of the raid.</summary>
    AfterRaid,

    /// <summary>The spot doesn't matter: a kill, a raid survived, an item found on any map.</summary>
    Anywhere,

    /// <summary>At a spot on this map that isn't known.</summary>
    OnThisMap,

    /// <summary>On other maps: their names.</summary>
    OtherMaps,

    /// <summary>Nothing: no map is known for it or it isn't got on one; the line under it says so.</summary>
    Nothing,
}

/// <summary>
/// What NEXT names in a raid (docs/QUESTVIEW.md §8, *Which quest*; owner, 2026-12-22), the one decision behind NEXT's
/// row, the guide line and the pane's <c>Next</c> tab, and which quest the raid's pane shows, for one raid. NEXT is the
/// nearest open objective with a place on the raid's map among the marked quests; where none of them has one, among all.
/// It stays until another of the same set is closer by at least max(15 m, 15 % of its distance), an exact tie keeping it;
/// with none yet a tie goes to the rows' order, then the objective's. The pane follows NEXT until the player shows a
/// quest, which it then holds until <c>Next</c> or the raid's end. Nothing here runs on a timer: it is decided at a new
/// position, a tick, a mark, a quest starting, completing or failing, and new data.
/// </summary>
public sealed class RaidDetails
{
    /// <summary>The margin's floor in metres, and its share of the shown objective's distance.</summary>
    public const double MarginMetres = 15, MarginShare = 0.15;

    /// <summary>What the player must not drop (docs/QUESTVIEW.md §8; owner, 2026-12-22): what the shown quest's open objectives
    /// still need, which is what its BRING lists (<see cref="QuestCards"/> leaves out a ticked objective's), and nothing once
    /// it is done or failed. Without what an item costs or where it lies: that is for planning. Its keys by the raid's map
    /// (<see cref="RaidKeys"/>).</summary>
    /// <param name="mapIds">The raid's map with its variants; empty where the data doesn't know it.</param>
    public static IReadOnlyList<CardNeed> Keep(QuestDetails details, GameData data, IReadOnlySet<string> mapIds)
    {
        if (details.Mark is QuestMark.Done or QuestMark.Failed)
            return [];
        var needs = details.Card.Needs.Select(n => n with { Mark = "", Source = "" }).ToList();
        return mapIds.Count == 0 ? needs : RaidKeys.Sorted(data, needs, mapIds);
    }

    /// <summary>
    /// What an open objective without a distance says instead (§11; owner, 2026-12-22): "Anywhere" only where the spot
    /// doesn't matter. A story objective without a map says it only where it was read to be so, and a note to get is no
    /// hand-over for after the raid.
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
        if (maps.Count > 0 && !here && !(raidMap is not null && maps.Contains(raidMap)))
            return RaidInstead.OtherMaps;
        return kind is ObjectiveKind.Elimination or ObjectiveKind.Survive || kind == ObjectiveKind.FindInRaid && maps.Count == 0 ? RaidInstead.Anywhere
            : here || maps.Count > 0 ? RaidInstead.OnThisMap
            : RaidInstead.Nothing;
    }

    private (string Quest, string Objective)? _next;

    /// <summary>Whether the marked quests decided what is next.</summary>
    public bool ByMarks { get; private set; }

    /// <summary>The quest the player clicked, which the pane holds; null while it follows NEXT.</summary>
    public string? Held { get; private set; }

    /// <summary>Closed by ×: it stays closed through every later event of this raid, until the player shows a quest or
    /// opens it again.</summary>
    public bool Closed { get; private set; }

    /// <summary>The objective decided last, or null.</summary>
    public (string Quest, string Objective)? Next => _next;

    /// <summary>The objective that is next, from <paramref name="candidates"/> (empty before a first fix) and the marked
    /// quests.</summary>
    public (string Quest, string Objective)? Decide(IReadOnlyList<RaidCandidate> candidates, IReadOnlySet<string> marks)
    {
        var marked = candidates.Where(c => marks.Contains(c.QuestId)).ToList();
        var byMarks = marked.Count > 0;
        var set = byMarks ? marked : candidates;
        // None yet, it left the set (ticked, done, failed, no longer placed), or marks begin or cease to decide: the
        // nearest at once, without the margin.
        var held = byMarks == ByMarks && _next is { } next ? set.FirstOrDefault(c => c.QuestId == next.Quest && c.ObjectiveId == next.Objective) : null;
        ByMarks = byMarks;
        var best = set.OrderBy(c => c.Distance).ThenBy(c => c.QuestOrder).ThenBy(c => c.ObjectiveOrder).FirstOrDefault();
        if (best is not null && held is not null && held.Distance - best.Distance < Math.Max(MarginMetres, MarginShare * held.Distance))
            best = held;
        _next = best is null ? null : (best.QuestId, best.ObjectiveId);
        return _next;
    }

    /// <summary>The pane as it stands now. Following with a position and nothing left to go to it is closed and opens by
    /// itself when a place appears; before the first position it shows the first marked quest with something to do here,
    /// else no quest.</summary>
    public RaidPaneView View(RaidPaneFacts raid)
    {
        if (!raid.Running)
            return new RaidPaneView(false, null, false, null, !raid.Located, false);
        var follows = raid.Located ? _next?.Quest : raid.HasPlace ? raid.MarkedHere : null;
        if (Held is null && (raid.Located ? follows is null : !raid.HasPlace))
            return new RaidPaneView(false, null, false, null, !raid.Located, raid.Marked is not null);
        return new RaidPaneView(!Closed, Held ?? follows, Held is not null, follows, !raid.Located, Closed);
    }

    /// <summary>A quest clicked, or something of the quest shown opened: the pane shows it and stays on it.</summary>
    public void Show(string questId)
    {
        Held = questId;
        Closed = false;
    }

    /// <summary>The <c>Next</c> tab: the pane follows NEXT again.</summary>
    public void Follow()
    {
        Held = null;
        _kept = null;
        Closed = false;
    }

    /// <summary>×: closed for this raid; what it held is kept.</summary>
    public void Close() => Closed = true;

    /// <summary>Quest details on the map: as it was, following or held; where there was nothing left to go to, the first
    /// marked quest.</summary>
    public void Open(RaidPaneFacts raid)
    {
        if (!Closed && View(raid) is { Up: false } && raid.Marked is { } marked)
            Show(marked);
        Closed = false;
    }

    private (string Quest, object Details)? _kept;

    /// <summary>
    /// The details to show of <paramref name="quest"/>: the fresh ones where they could be made, kept while it is held;
    /// where the catalogue has dropped the held quest (<paramref name="fresh"/> null), its last ones (§8, *A quest the
    /// catalogue drops while held*).
    /// </summary>
    public T? DetailsOf<T>(string quest, T? fresh) where T : class
    {
        if (fresh is not null)
        {
            if (quest == Held)
                _kept = (quest, fresh);
            return fresh;
        }
        return quest == Held && _kept is { } kept && kept.Quest == quest ? kept.Details as T : null;
    }

    /// <summary>A transit without a raid's end: what is held and a closing are kept; NEXT is chosen afresh on the new map.</summary>
    public void Transit() => _next = null;

    /// <summary>A raid's end or a cancelled loading: the next raid starts afresh, following.</summary>
    public void End()
    {
        Follow();
        _next = null;
        ByMarks = false;
    }
}
