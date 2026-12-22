#if DEVTOOLS
using System.Text.Json.Nodes;
using Shturmap.Core;
using Shturmap.Core.Maps;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.App.Dev.Review;

/// <summary>
/// One place of a quest's objective as tarkov.dev's data gives it (an objective's zone, or one of a quest item's possible
/// spots, as the main window's map marks them), for the review window's map (owner, 2026-11-18, the second slice of
/// option D: the map with draggable places).
/// </summary>
/// <param name="Key">The place among the quest's places, for the answers: the objective's id and the zone's id where
/// tarkov.dev has one, else the spot's number within the objective.</param>
/// <param name="Number">The place's number within its objective, from 1, zones first (as the main window numbers them).</param>
/// <param name="MapId">tarkov.dev's map id as the data names it for this place (the first of the map's variants).</param>
/// <param name="MapKey">The map drawing the place is on (a map definition's key; one for Factory and Night Factory).</param>
/// <param name="Possible">One of several spots a quest item may lie at ("maybe here").</param>
internal sealed record ObjectivePlace(string Key, string ObjectiveId, int Number, string? ZoneId, string MapId, string MapKey, WorldPoint Position,
    bool Possible, IReadOnlyList<WorldPoint>? Outline);

/// <summary>An objective of the quest, in the data's order, with its places (none for kills or hand-overs).</summary>
/// <param name="MapIds">The maps the objective names, its places' and its own; the quest's map where it names none.</param>
internal sealed record ReviewObjective(string Id, int Index, string Text, string? Type, bool Optional, IReadOnlyList<string> MapIds,
    IReadOnlyList<ObjectivePlace> Places)
{
    /// <summary>What it asks the player to do, as the data classifies it; of a quest only the wiki has, the trader's.</summary>
    public ObjectiveKind Kind { get; init; } = ObjectiveKind.Trader;
}

/// <summary>Where a place stands for the review: as tarkov.dev gives it, moved, wrong (no right place known), or added
/// by the developer where tarkov.dev has none.</summary>
internal enum PlaceState { AsGiven, Moved, Wrong, Added }

/// <summary>A place as the review shows it: where it is drawn, where tarkov.dev has it, and the answer that stands.</summary>
/// <param name="Place">The place tarkov.dev gives; null for an added one.</param>
/// <param name="Changed">The answer was given against another record of the quest than tarkov.dev's now.</param>
internal sealed record ShownPlace(string Key, ReviewObjective Objective, ObjectivePlace? Place, string MapKey, WorldPoint Position, PlaceState State,
    ReviewAnswer? Answer, bool Changed)
{
    /// <summary>tarkov.dev's position, where it gives one.</summary>
    public WorldPoint? Old => Place?.Position;
}

/// <summary>
/// The pure parts of the review's map: a quest's objectives and their places from tarkov.dev's record, the place answers
/// folded over them, and the keyboard's nudges in metres as the map is drawn.
/// </summary>
internal static class ReviewPlaces
{
    public const string FactKind = "objective place";

    public const string Moved = "moved", Wrong = "wrong", Added = "added";

    // Two of tarkov.dev's positions this close are one spot listed twice (once per map variant), as the main window's map
    // takes them (MapContentBuilder).
    private const double SameSpot = 0.5;

    /// <summary>The key of an added place: one per objective (a later one replaces it).</summary>
    public static string AddedKey(string objectiveId) => objectiveId + "/added";

    /// <summary>
    /// The quest's objectives with their places, in the data's order: an objective's zones first, then the spots its quest
    /// item may lie at, each counted once (tarkov.dev lists a zone or spot once per map variant). <paramref name="mapKeyOf"/>
    /// names the drawing a map id is drawn with (null for a map that has none: its places are left out).
    /// </summary>
    public static IReadOnlyList<ReviewObjective> Of(ApiTask task, Func<string, string?> mapKeyOf)
    {
        var objectives = new List<ReviewObjective>();
        var index = 0;
        foreach (var o in task.Objectives ?? [])
        {
            var places = new List<ObjectivePlace>();
            foreach (var zone in o.Zones ?? [])
            {
                if (zone.Map is null || zone.Position is null || mapKeyOf(zone.Map) is not { } key)
                    continue;
                var at = zone.Position.ToWorld();
                if (places.Any(p => p.MapKey == key && p.Position.HorizontalDistanceTo(at) < SameSpot))
                    continue;
                var number = places.Count + 1;
                places.Add(new ObjectivePlace($"{o.Id}/{zone.Id ?? "zone:" + number}", o.Id, number, zone.Id, zone.Map, key, at, false,
                    zone.Outline is { Count: >= 3 } outline ? outline.Select(p => p.ToWorld()).ToList() : null));
            }
            var spots = SpotsOf(o);
            foreach (var location in o.PossibleLocations ?? [])
            {
                if (location.Map is null || mapKeyOf(location.Map) is not { } key)
                    continue;
                foreach (var position in location.Positions ?? [])
                {
                    var at = position.ToWorld();
                    if (places.Any(p => p.MapKey == key && p.Position.DistanceTo(at) < SameSpot))
                        continue;
                    var number = places.Count + 1;
                    places.Add(new ObjectivePlace($"{o.Id}/spot:{number}", o.Id, number, null, location.Map, key, at, spots > 1, null));
                }
            }
            var maps = places.Select(p => p.MapId).Concat(o.Maps ?? []).ToList();
            if (maps.Count == 0 && task.Map is not null)
                maps.Add(task.Map);
            objectives.Add(new ReviewObjective(o.Id, index++, o.Description ?? o.Type ?? o.Id, o.Type, o.Optional, maps.Distinct().ToList(), places) { Kind = o.Kind });
        }
        return objectives;
    }

    // How many spots a quest item may lie at, counted once each in three dimensions (MapContentBuilder.PlacesItCanBe, which
    // lives in the map's project the review's pure parts can't reference).
    private static int SpotsOf(ApiObjective objective)
    {
        var spots = new List<WorldPoint>();
        foreach (var position in (objective.PossibleLocations ?? []).SelectMany(l => l.Positions ?? []))
        {
            if (!spots.Any(p => p.DistanceTo(position.ToWorld()) < SameSpot))
                spots.Add(position.ToWorld());
        }
        return spots.Count;
    }

    /// <summary>Whether the quest has a place anywhere (the queue's "quests with places").</summary>
    public static bool HasPlaces(IReadOnlyList<ReviewObjective> objectives) => objectives.Any(o => o.Places.Count > 0);

    /// <summary>The maps the quest's places and objectives are on, as drawings, in the order of the objectives.</summary>
    public static IReadOnlyList<string> MapKeys(IReadOnlyList<ReviewObjective> objectives, Func<string, string?> mapKeyOf) =>
        objectives.SelectMany(o => o.Places.Select(p => p.MapKey).Concat(o.MapIds.Select(mapKeyOf).OfType<string>())).Distinct().ToList();

    /// <summary>
    /// The places as the review shows them on one map drawing: each of tarkov.dev's where the standing answer puts it (moved:
    /// the new position; wrong: where it was, marked), and an added one where the developer put it. <paramref name="fingerprint"/>
    /// is the quest record's now, for "changed since your answer".
    /// </summary>
    public static IReadOnlyList<ShownPlace> Shown(IReadOnlyList<ReviewObjective> objectives, IReadOnlyDictionary<string, ReviewAnswer> answers,
        string mapKey, string? fingerprint)
    {
        var shown = new List<ShownPlace>();
        foreach (var o in objectives)
        {
            foreach (var p in o.Places.Where(p => p.MapKey == mapKey))
            {
                var a = answers.GetValueOrDefault(p.Key);
                var (at, state) = a?.Place switch
                {
                    { New: { } to } when a.Answer == Moved => (to, PlaceState.Moved),
                    not null when a.Answer == Wrong => (p.Position, PlaceState.Wrong),
                    _ => (p.Position, PlaceState.AsGiven),
                };
                shown.Add(new ShownPlace(p.Key, o, p, mapKey, at, state, state == PlaceState.AsGiven ? null : a, Changed(a, fingerprint)));
            }
            if (answers.GetValueOrDefault(AddedKey(o.Id)) is { Answer: Added, Place: { New: { } added } fix } addedAnswer && fix.MapKey == mapKey)
                shown.Add(new ShownPlace(AddedKey(o.Id), o, null, mapKey, added, PlaceState.Added, addedAnswer, Changed(addedAnswer, fingerprint)));
        }
        return shown;
    }

    private static bool Changed(ReviewAnswer? a, string? fingerprint) =>
        a is not null && fingerprint is not null && a.Fingerprint.Length > 0 && a.Fingerprint != fingerprint;

    /// <summary>
    /// A place moved by the keyboard: <paramref name="right"/> and <paramref name="up"/> metres as the map is drawn (→ and ↑),
    /// whatever the map's rotation, its height kept. The step's direction on the map is turned into the world's, then scaled
    /// to metres there, so an axis stretched in the drawing (Icebreaker) still moves a metre.
    /// </summary>
    public static WorldPoint Nudge(MapProjection projection, WorldPoint at, double right, double up)
    {
        var m = projection.ToMap(at);
        var origin = projection.ToWorld(m);
        (double X, double Z) Direction(double dx, double dy)
        {
            var to = projection.ToWorld(new MapPoint(m.X + dx, m.Y + dy));
            var (x, z) = (to.X - origin.X, to.Z - origin.Z);
            var length = Math.Sqrt(x * x + z * z);
            return length == 0 ? (0, 0) : (x / length, z / length);
        }
        var r = Direction(1, 0);
        var u = Direction(0, -1);
        return new WorldPoint(at.X + r.X * right + u.X * up, at.Y, at.Z + r.Z * right + u.Z * up);
    }

    /// <summary>A place kept inside the map's edges: moved by the keys, dragged or added, it stops at the edge.</summary>
    public static WorldPoint Inside(WorldBox bounds, WorldPoint p) =>
        new(Math.Clamp(p.X, Math.Min(bounds.X1, bounds.X2), Math.Max(bounds.X1, bounds.X2)), p.Y,
            Math.Clamp(p.Z, Math.Min(bounds.Z1, bounds.Z2), Math.Max(bounds.Z1, bounds.Z2)));

    /// <summary>
    /// A quest only the wiki has, as objectives for the map: the page's objective lines (the top level of its list), each
    /// on every map the wiki names for the quest, none with a place (they are added on the map). Ids from the quest's.
    /// </summary>
    public static IReadOnlyList<ReviewObjective> OfWiki(string questId, IReadOnlyList<string> lines, IReadOnlyList<string> mapIds) =>
        lines.Select((text, i) => new ReviewObjective($"{questId}/objective:{i + 1}", i, text, null,
            text.Contains("optional", StringComparison.OrdinalIgnoreCase), mapIds, [])).ToList();

    /// <summary>
    /// A place's height where the drawing can't say one (a drag or the keys move it on the map only): the old position's, or
    /// for an added place the shown floor's (the lowest height of its band, a metre up), else none known (0). Says which.
    /// </summary>
    public static (double Y, string From) HeightFor(WorldPoint? old, MapLayer? floor, WorldPoint at)
    {
        if (old is { } o)
            return (o.Y, "old");
        var bands = (floor?.Extents ?? []).Where(e => e.Boxes.Count == 0 || e.Boxes.Any(b => b.Contains(at.X, at.Z)))
            .Select(e => e.Height.Min).Where(double.IsFinite).ToList();
        if (bands.Count > 0)
            return (bands.Min() + 1, "floor");
        return (0, "none");
    }

    /// <summary>A place answer: what was said of one place, with the same provenance as a claim's answer (the quest record's
    /// fingerprint, tarkov.dev's file, the time).</summary>
    public static ReviewAnswer Answer(string questId, string questName, string answer, ReviewObjective objective, ObjectivePlace? place, string mapId,
        string mapKey, string floor, WorldPoint? to, string heightFrom, DateTimeOffset at, string fingerprint, JsonNode? tarkovDevFile)
    {
        var key = place?.Key ?? AddedKey(objective.Id);
        var fix = new ReviewPlaceFix(key, objective.Id, objective.Text, place?.ZoneId, mapId, mapKey, floor, place?.Position, to, heightFrom);
        return new ReviewAnswer(questId, questName, FactKind, objective.Index, answer, null, null, null, at, "", 0, null, tarkovDevFile?.DeepClone(),
            fingerprint, "", "", "") { Place = fix };
    }
}

/// <summary>What a place answer says of the place: which it is (the objective, its text and tarkov.dev's zone id), on which
/// map and floor, tarkov.dev's position and the new one (x, y, z as tarkov.dev writes them), and where the new height came
/// from (the old position's, the floor's, or none known).</summary>
internal sealed record ReviewPlaceFix(string Key, string ObjectiveId, string ObjectiveText, string? ZoneId, string MapId, string MapKey, string Floor,
    WorldPoint? Old, WorldPoint? New, string HeightFrom)
{
    public JsonObject ToJson() => new()
    {
        ["key"] = Key, ["objectiveId"] = ObjectiveId, ["objectiveText"] = ObjectiveText, ["zoneId"] = ZoneId, ["map"] = MapId, ["mapKey"] = MapKey,
        ["floor"] = Floor, ["old"] = Point(Old), ["new"] = Point(New), ["height"] = HeightFrom,
    };

    private static JsonObject? Point(WorldPoint? p) => p is { } v ? new JsonObject { ["x"] = Math.Round(v.X, 3), ["y"] = Math.Round(v.Y, 3), ["z"] = Math.Round(v.Z, 3) } : null;

    public static ReviewPlaceFix? Parse(JsonNode? node)
    {
        if (node is not JsonObject o || o["key"]?.GetValue<string>() is not { } key)
            return null;
        string S(string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        static WorldPoint? P(JsonNode? n) => n is JsonObject p ? new WorldPoint(p["x"]!.GetValue<double>(), p["y"]!.GetValue<double>(), p["z"]!.GetValue<double>()) : null;
        return new ReviewPlaceFix(key, S("objectiveId"), S("objectiveText"), o["zoneId"]?.GetValue<string>(), S("map"), S("mapKey"), S("floor"), P(o["old"]),
            P(o["new"]), S("height"));
    }
}
#endif
