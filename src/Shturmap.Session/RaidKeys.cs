using Shturmap.Core.Planning;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>
/// Which of a quest's keys count on the raid's map (docs/QUESTVIEW.md §8; build ruling, 2026-12-22). A key's place is the
/// map whose locks it opens, by tarkov.dev's lock list; a key no lock names may be needed here and counts as this map's.
/// </summary>
public static class RaidKeys
{
    /// <summary>Alternative keys, any of which will do, parted: those that may open something on this map, the ones with a
    /// lock here first, and those with locks on other maps only.</summary>
    /// <param name="mapIds">The raid's map with its variants (<see cref="GameData.MapIdsSharing"/>).</param>
    public static (IReadOnlyList<string> Here, IReadOnlyList<string> Elsewhere) Part(GameData data, IReadOnlyList<string> keys, IReadOnlySet<string> mapIds)
    {
        var maps = data.Maps.Values.SelectMany(m => (m.Locks ?? []).Where(l => l.Key is not null && keys.Contains(l.Key)).Select(l => (l.Key, m.Id)))
            .ToLookup(l => l.Key!, l => l.Id, StringComparer.Ordinal);
        int Rank(string key) => !maps.Contains(key) ? 1 : maps[key].Any(mapIds.Contains) ? 0 : 2;
        return (keys.Where(k => Rank(k) < 2).OrderBy(Rank).ToList(), keys.Where(k => Rank(k) == 2).ToList());
    }

    /// <summary>Whether all of these keys have their locks on other maps.</summary>
    public static bool AllElsewhere(GameData data, IReadOnlyList<string> keys, IReadOnlySet<string> mapIds) => Part(data, keys, mapIds).Here.Count == 0;

    /// <summary>Alternative keys in an objective's line: this map's named first, the others behind them in brackets.</summary>
    public static string Words(GameData data, IReadOnlyList<string> keys, IReadOnlySet<string> mapIds)
    {
        var (here, elsewhere) = Part(data, keys, mapIds);
        var others = Planning.Or(elsewhere.Select(data.ItemName).Except(here.Select(data.ItemName)));
        var names = Planning.Or((here.Count > 0 ? here : keys).Select(data.ItemName).Distinct());
        return here.Count == 0 || others.Length == 0 ? names : SessionTexts.NeedKeyOtherMaps(here: names, others: others);
    }

    /// <summary>
    /// The rows of KEEP FOR THIS QUEST on this map: a key row names this map's keys, then what would do on other maps; a row
    /// whose keys all lock doors elsewhere, or whose objectives are, stands last. The other rows keep their order.
    /// </summary>
    public static IReadOnlyList<CardNeed> Sorted(GameData data, IReadOnlyList<CardNeed> needs, IReadOnlySet<string> mapIds)
    {
        bool Elsewhere(CardNeed n) => n.Kind == RequirementKind.Key
            && (n.Maps.Count > 0 && !n.Maps.Any(mapIds.Contains) || AllElsewhere(data, n.Alternatives, mapIds));
        return needs.OrderBy(Elsewhere).Select(n => n.Kind == RequirementKind.Key && !Elsewhere(n) ? Named(data, n, mapIds) : n).ToList();
    }

    private static CardNeed Named(GameData data, CardNeed need, IReadOnlySet<string> mapIds)
    {
        var (here, elsewhere) = Part(data, need.Alternatives, mapIds);
        var names = here.Select(data.ItemName).Distinct().ToList();
        var others = elsewhere.Select(data.ItemName).Except(names).ToList();
        if (others.Count == 0)
            return need;
        var where = QuestCards.MapNames(data, need.Maps.Where(mapIds.Contains));
        return need with
        {
            ItemId = here[0], PictureId = here[0], Text = Planning.OneOf(names), Alternatives = [.. here, .. elsewhere],
            Where = string.Join(" · ", new[] { SessionTexts.PurposeKey, where.Length > 0 ? SessionTexts.QuestNeedOn(maps: where) : "",
                SessionTexts.QuestNeedOtherMaps(keys: Planning.Or(others)) }.Where(p => p.Length > 0)),
        };
    }
}
