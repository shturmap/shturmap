using Shturmap.Core.Quests;

namespace Shturmap.Session;

/// <summary>A quest's row in the raid's lists (docs/QUESTVIEW.md §8, *A quest's row*).</summary>
/// <param name="Open">What is still open here in a few words, what the distance is of first.</param>
/// <param name="Nearest">Its nearest open place on the raid's map, once there is a position.</param>
/// <param name="Instead">What stands for the distance where no open objective has a place on this map: On this map before
/// Anywhere, as it leads somewhere; else nothing.</param>
public sealed record RaidRow(string QuestId, string Name, ObjectiveKind Kind, string Open, ObjectiveView? Nearest, RaidInstead Instead);

/// <summary>The raid's quest lists, each nearest first.</summary>
public sealed record RaidRowGroups(IReadOnlyList<RaidRow> Marked, IReadOnlyList<RaidRow> Complete, IReadOnlyList<RaidRow> Progress, IReadOnlyList<RaidRow> AnyMap);

/// <summary>
/// The rows of a raid's lists (docs/QUESTVIEW.md §8; owner, 2026-12-22): the marked quests in their own group, those of
/// any map last in it; then what this raid can complete, what it only moves on, and the quests of any map. A quest with
/// nothing open here has no row: a hand-over is done at the trader. A story part that waits for another says so and has no
/// distance, so it stands last in its group (§19).
/// </summary>
public static class RaidRows
{
    /// <param name="objectives">The active quests' objectives on the raid's map, measured from the last fix.</param>
    /// <param name="plan">The raid's map's plan, for what completes there and its rows' words.</param>
    /// <param name="marks">The map's marked quests.</param>
    /// <param name="anyMap">The active quests that move on in any raid.</param>
    /// <param name="instead">What an objective without a place here says (<see cref="RaidDetails.Instead"/>).</param>
    /// <param name="names">How names are ordered where nothing else decides.</param>
    public static RaidRowGroups Of(IEnumerable<ObjectiveView> objectives, MapPlanView? plan, IReadOnlySet<string> marks, IEnumerable<PlanQuestView> anyMap,
        Func<ObjectiveView, RaidInstead> instead, IComparer<string>? names = null)
    {
        var planned = (plan?.Finish ?? []).Concat(plan?.Progress ?? []).Concat(plan?.Waiting ?? []).GroupBy(q => q.QuestId, StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var completes = (plan?.Finish ?? []).Select(q => q.QuestId).ToHashSet(StringComparer.Ordinal);
        var rows = objectives.GroupBy(o => o.QuestId, StringComparer.Ordinal)
            .Where(g => g.Any(o => !o.Done && o.Kind != ObjectiveKind.Trader))
            .Select(g =>
            {
                var first = g.First();
                var open = ToDo(g);
                var inPlan = planned.GetValueOrDefault(g.Key);
                if (inPlan is { Waiting: true })
                    return new RaidRow(g.Key, first.QuestName, inPlan.Kind, inPlan.Synopsis, null, RaidInstead.Nothing);
                var nearest = open.Where(o => o is { HasPlace: true, Distance: not null }).MinBy(o => o.Distance);
                var stands = open.Any(o => o.HasPlace) ? RaidInstead.Nothing : Of(open.Select(instead).ToList());
                var ahead = nearest ?? (stands == RaidInstead.Nothing ? null : open.FirstOrDefault(o => instead(o) == stands));
                return new RaidRow(g.Key, first.QuestName, inPlan?.Kind ?? QuestTaxonomy.QuestKind(g.Select(o => o.Kind)),
                    Words(open.OrderBy(o => o == ahead ? 0 : 1).ToList()), nearest, stands);
            })
            .OrderBy(r => r.Nearest?.Distance ?? double.MaxValue)
            .ThenBy(r => r.Name, names ?? StringComparer.Ordinal)
            .ToList();
        var listed = rows.Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal);
        var any = anyMap.Where(q => !listed.Contains(q.QuestId))
            .Select(q => new RaidRow(q.QuestId, q.Name, q.Kind, q.Synopsis, null, q.Waiting ? RaidInstead.Nothing : RaidInstead.Anywhere)).ToList();
        return new RaidRowGroups(
            [.. rows.Where(r => marks.Contains(r.QuestId)), .. any.Where(r => marks.Contains(r.QuestId))],
            rows.Where(r => !marks.Contains(r.QuestId) && completes.Contains(r.QuestId)).ToList(),
            rows.Where(r => !marks.Contains(r.QuestId) && !completes.Contains(r.QuestId)).ToList(),
            any.Where(r => !marks.Contains(r.QuestId)).ToList());
    }

    /// <summary>
    /// What of one quest is still to do on the raid's map (docs/QUESTVIEW.md §8, *Required before optional*; owner,
    /// 2026-12-22): its open objectives there but for hand-overs; an optional one only where nothing required is open. A
    /// row's words and distance, NEXT and the short card all go by it.
    /// </summary>
    public static IReadOnlyList<ObjectiveView> ToDo(IEnumerable<ObjectiveView> quest)
    {
        var open = quest.Where(o => !o.Done && o.Kind != ObjectiveKind.Trader).ToList();
        var required = open.Where(o => !o.Optional).ToList();
        return required.Count > 0 ? required : open;
    }

    /// <summary>A quest's open objectives in a raid in their order: those of the raid's map first, required before optional,
    /// those with a place nearest first; then the rest. <paramref name="here"/> is null for one not on the raid's map.</summary>
    public static (int Group, int Placeless, double Distance) Order(ObjectiveView? here) =>
        (here is null ? 2 : here.Optional ? 1 : 0, here is { HasPlace: true } ? 0 : 1, here is { HasPlace: true, Distance: { } d } ? d : double.MaxValue);

    // An optional one says so, each for itself; a story objective known by its own words is in the row's name already.
    private static string Words(IReadOnlyList<ObjectiveView> open) =>
        open.Any(o => o.Optional) ? string.Join(" · ", open.Select(o => o.Short).OfType<string>()) : QuestSynopsis.Join(open.Select(o => o.Phrase).OfType<SynopsisPhrase>());

    private static RaidInstead Of(IReadOnlyList<RaidInstead> open) =>
        open.Contains(RaidInstead.OnThisMap) ? RaidInstead.OnThisMap : open.Contains(RaidInstead.Anywhere) ? RaidInstead.Anywhere : RaidInstead.Nothing;
}
