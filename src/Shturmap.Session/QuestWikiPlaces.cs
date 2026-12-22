using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Session;

/// <summary>
/// A quest's pictures and brief by the places they tell of (docs/QUESTVIEW.md §23; build ruling, 2026-12-22): an
/// objective's pictures by map and place, each place under its name where there are several, and in a raid the raid's map
/// first and what is of other maps marked for the details' fold. Maps with the same artwork (Factory by day and by night)
/// are one. The pictures of where a chapter starts are a group of their own, which no objective's row names the map of.
/// </summary>
public static class QuestWikiPlaces
{
    /// <summary>
    /// The sets, each objective's own together: first one that names neither map nor place, a view over them all; then the
    /// raid's map's, then the other maps', each map's sets together in the page's order. A picture whose page names no map is on
    /// its objective's, where that has only one.
    /// </summary>
    /// <param name="raidMap">The raid's map, by id; null out of a raid.</param>
    public static IReadOnlyList<QuestPictureSet> Ordered(GameData data, string quest, IReadOnlyList<QuestPictureSet> sets, string? raidMap)
    {
        var objectives = (data.Tasks.GetValueOrDefault(quest)?.Objectives ?? []).ToDictionary(o => o.Id, StringComparer.Ordinal);
        string? OnlyMap(string objective) => objectives.GetValueOrDefault(objective) is { } o
            && QuestCards.MapIds(o).DistinctBy(m => Shared(data, m)).ToList() is [var only] ? only : null;
        return sets.GroupBy(s => s.Objective, StringComparer.Ordinal).SelectMany(objective =>
        {
            var placed = objective.Select(s => s with { Map = s.Map ?? OnlyMap(objective.Key) })
                .GroupBy(s => (Map: Shared(data, s.Map), s.Place))
                .Select(g => g.Count() == 1 ? g.First() : g.First() with { Pictures = g.SelectMany(s => s.Pictures).ToList() }).ToList();
            var maps = placed.Select(s => Shared(data, s.Map)).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
            var raid = Shared(data, raidMap);
            var here = raid is not null && maps.Contains(raid);
            return placed
                .OrderBy(s => s.Map is null && s.Place is null ? 0 : raid is not null && Shared(data, s.Map) == raid ? 1 : 2)
                .ThenBy(s => maps.IndexOf(Shared(data, s.Map) ?? ""))
                .Select(s => placed.Count == 1 && s.Objective != QuestWiki.Start ? s : s with
                {
                    Head = Head(maps.Count > 1 || s.Objective == QuestWiki.Start ? Name(data, s.Map) : null, s.Place),
                    Elsewhere = here && Shared(data, s.Map) is { } map && map != raid,
                });
        }).ToList();
    }

    /// <summary>The brief in a raid: its opening lines that hold anywhere, then the lines of the raid's map, then the rest,
    /// those that name only other maps last (<see cref="RaidBrief.Elsewhere"/>). A line that names no map follows the raid's
    /// map's line it stands under, and is never among the last.</summary>
    public static RaidBrief Ordered(GameData data, RaidBrief brief, string? raidMap)
    {
        if (Shared(data, raidMap) is not { } raid || !brief.Lines.Any(l => Here(l)))
            return brief;
        // 0 the opening ones, 1 this map's with what stands under them, 2 what stands under another map's, 3 other maps'.
        var under = 0;
        var lines = new List<(RaidBriefLine Line, int Part)>();
        foreach (var line in brief.Lines)
        {
            if (line.Maps.Count > 0)
                under = Here(line) ? 1 : 2;
            lines.Add((line, line.Maps.Count > 0 && under == 2 ? 3 : under));
        }
        return brief with { Lines = lines.OrderBy(l => l.Part).Select(l => l.Line).ToList(), Elsewhere = lines.Count(l => l.Part == 3) };

        bool Here(RaidBriefLine line) => line.Maps.Any(m => Shared(data, m) == raid);
    }

    /// <summary>Where a picture was taken: its map and place, else its objective's maps.</summary>
    /// <param name="maps">The objective's maps, as its row says them.</param>
    public static string Where(GameData data, QuestPictureSet? set, string maps) =>
        Head(set?.Map is { } map ? Name(data, map) : maps, set?.Place) ?? "";

    private static string? Head(string? map, string? place) =>
        string.IsNullOrEmpty(map) ? place : string.IsNullOrEmpty(place) ? map : SessionTexts.QuestViewPicturesAt(map: map, place: place);

    private static string? Name(GameData data, string? map) => map is null ? null : QuestCards.MapNames(data, [map]) is { Length: > 0 } name ? name : null;

    // The map's artwork, which its variants share; a map the data doesn't have is none.
    private static string? Shared(GameData data, string? map) =>
        map is not null && data.Maps.GetValueOrDefault(map) is { } m ? data.DefinitionFor(m.NormalizedName)?.Key ?? m.NormalizedName : null;
}
