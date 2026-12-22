using System.Globalization;
using System.Text.Json.Nodes;

namespace Shturmap.Cli.QuestRun;

/// <summary>A known coordinate on a map, by id.</summary>
internal sealed record Spot(string Map, double X, double Y, double Z)
{
    public double To(Spot other) => Math.Sqrt(Math.Pow(X - other.X, 2) + Math.Pow(Y - other.Y, 2) + Math.Pow(Z - other.Z, 2));
}

/// <summary>
/// The spots of a story objective that can be done at several places, or whose place only its wiki page tells
/// (docs/QUESTVIEW.md §20; build ruling, 2026-12-22). The wiki says which places count: a coordinate only pins one of them,
/// on a map the objective is on, and none is made up. For each map the first of these that knows one: the objectives a review
/// of the page says are at the same place (<c>spotsOf</c>), the game's boxes of its zones, the locks its keys open, and a
/// picture that also shows another objective's one known place.
/// </summary>
internal static class QuestRunSpots
{
    // Two coordinates this close are one place (a room and its door).
    private const double OnePlace = 15;

    /// <summary>Gives every story objective on a map, and without a place of its own, the spots known for it.</summary>
    /// <param name="quests">The story's quests and the parts under ids of ours; their objectives are filled in.</param>
    /// <param name="traders">The trader quests' objectives' spots, by objective.</param>
    /// <param name="locks">Where each key's locks are, by the key's item id.</param>
    /// <returns>A line for each contradiction: a place of the game's on a map that isn't the objective's.</returns>
    public static List<string> Fill(IEnumerable<JsonObject> quests, IReadOnlyDictionary<string, List<GameZone>> zones, IReadOnlyDictionary<string, List<Spot>> traders,
        IReadOnlyDictionary<string, List<Spot>> locks, IReadOnlyList<JsonObject> pictures, QuestRunWikiRead read)
    {
        var notes = new List<string>();
        var objectives = quests.SelectMany(q => (q["objectives"] as JsonArray ?? []).OfType<JsonObject>()).ToList();
        var known = traders.ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
        foreach (var o in objectives)
            if (Own(o) is { Count: > 0 } own)
                known.TryAdd(Id(o), own);
        // First what an objective's own zones say, for the others to read.
        var open = objectives.Where(o => !known.ContainsKey(Id(o)) && Maps(o).Count > 0).ToList();
        var found = open.ToDictionary(Id, _ => new List<Spot>(), StringComparer.Ordinal);
        foreach (var o in open)
        {
            var boxes = Strings(o["zones"]).SelectMany(z => zones.GetValueOrDefault(z) ?? []).Select(z => new Spot(z.Map, z.X, z.Y, z.Z)).ToList();
            Add(o, boxes);
            foreach (var map in boxes.Select(b => b.Map).Distinct().Except(Maps(o)).Order(StringComparer.Ordinal))
                notes.Add($"story, spots left out: {Id(o)}: the game has {boxes.Count(b => b.Map == map).ToString(CultureInfo.InvariantCulture)} on {map}, not one of its maps");
            if (found[Id(o)].Count > 0)
                known[Id(o)] = found[Id(o)];
        }
        foreach (var o in open)
            Add(o, (o["keys"] as JsonArray ?? []).OfType<JsonArray>().SelectMany(Strings).SelectMany(k => locks.GetValueOrDefault(k) ?? []));
        var shows = pictures.ToLookup(p => p["file"]!.GetValue<string>(), StringComparer.Ordinal);
        var pictured = open.ToDictionary(Id, o => pictures.Where(p => p["objective"]!.GetValue<string>() == Id(o)).SelectMany(p =>
        {
            var map = p["map"]?.GetValue<string>() ?? (Maps(o) is [var only] ? only : null);
            var others = shows[p["file"]!.GetValue<string>()].Select(x => x["objective"]!.GetValue<string>()).Where(x => x != Id(o)).Distinct()
                .SelectMany(x => known.GetValueOrDefault(x) ?? []).Where(s => s.Map == map).ToList();
            return others.Count > 0 && others.All(s => s.To(others[0]) <= OnePlace) ? [others[0]] : (List<Spot>)[];
        }).ToList(), StringComparer.Ordinal);
        foreach (var o in open)
        {
            Add(o, pictured[Id(o)]);
            if (found[Id(o)].Count > 0)
                known.TryAdd(Id(o), [.. found[Id(o)]]);
        }
        foreach (var o in open)
        {
            var spots = found[Id(o)];
            // What the page says counts more than the game's own boxes.
            var same = read.SpotsOf(Id(o)).SelectMany(s => known.GetValueOrDefault(s) ?? []).ToList();
            spots.RemoveAll(s => same.Any(r => r.Map == s.Map));
            Add(o, same);
            if (spots.Count == 0)
                continue;
            o["possibleLocations"] = new JsonArray([.. spots.OrderBy(s => s.Map, StringComparer.Ordinal).ThenBy(s => s.X).ThenBy(s => s.Y).ThenBy(s => s.Z).GroupBy(s => s.Map)
                .Select(g => (JsonNode)new JsonObject
                {
                    ["map"] = g.Key,
                    ["positions"] = new JsonArray([.. g.Select(s => (JsonNode)new JsonObject { ["x"] = s.X, ["y"] = s.Y, ["z"] = s.Z })]),
                })]);
        }
        return notes;

        // Only on maps the objective is on that have none yet; one place once.
        void Add(JsonObject o, IEnumerable<Spot> spots)
        {
            var mine = found[Id(o)];
            var had = mine.Select(s => s.Map).ToHashSet(StringComparer.Ordinal);
            var maps = Maps(o);
            foreach (var spot in spots.Where(s => maps.Contains(s.Map) && !had.Contains(s.Map)).Select(s => new Spot(s.Map, Math.Round(s.X, 2), Math.Round(s.Y, 2), Math.Round(s.Z, 2))))
                if (!mine.Any(s => s.Map == spot.Map && s.To(spot) <= OnePlace))
                    mine.Add(spot);
        }
    }

    /// <summary>The spots of the run's trader quests' objectives and of its maps' locks, PvE's first.</summary>
    public static (Dictionary<string, List<Spot>> Traders, Dictionary<string, List<Spot>> Locks) Read(QuestRunManifest manifest)
    {
        var (traders, locks) = (new Dictionary<string, List<Spot>>(StringComparer.Ordinal), new Dictionary<string, List<Spot>>(StringComparer.Ordinal));
        foreach (var mode in new[] { "pve", "regular" })
        {
            foreach (var o in QuestRunFacts.Entries(QuestRunPictures.Data(manifest, mode + "/tasks")?["data"]?["tasks"]).SelectMany(t => (t["objectives"] as JsonArray ?? []).OfType<JsonObject>()))
                if (Places(o) is { Count: > 0 } spots)
                    traders.TryAdd(Id(o), spots);
            foreach (var map in QuestRunFacts.Entries(QuestRunPictures.Data(manifest, mode + "/maps")?["data"]?["maps"]))
                foreach (var one in (map["locks"] as JsonArray ?? []).OfType<JsonObject>())
                    if (one["key"]?.GetValue<string>() is { } key && At(map["id"]!.GetValue<string>(), one["position"]) is { } spot)
                    {
                        if (!locks.TryGetValue(key, out var list))
                            locks[key] = list = [];
                        list.Add(spot);
                    }
        }
        return (traders, locks);

        static List<Spot> Places(JsonObject o) => [.. (o["zones"] as JsonArray ?? []).OfType<JsonObject>().Select(z => At(z["map"]?.GetValue<string>(), z["position"]))
            .Concat((o["possibleLocations"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(l => (l["positions"] as JsonArray ?? []).Select(p => At(l["map"]?.GetValue<string>(), p))))
            .OfType<Spot>()];
    }

    // The place a story objective has already: its zone's one box, or the spots of its item.
    private static List<Spot> Own(JsonObject o)
    {
        if (o["place"] is JsonObject place && place["center"] is JsonArray { Count: 3 } c)
            return [new(place["map"]!.GetValue<string>(), c[0]!.GetValue<double>(), c[1]!.GetValue<double>(), c[2]!.GetValue<double>())];
        return [.. (o["possibleLocations"] as JsonArray ?? []).OfType<JsonObject>()
            .SelectMany(l => (l["positions"] as JsonArray ?? []).Select(p => At(l["map"]!.GetValue<string>(), p))).OfType<Spot>()];
    }

    private static Spot? At(string? map, JsonNode? p) => map is null || p?["x"] is null || p["y"] is null || p["z"] is null
        ? null : new(map, p["x"]!.GetValue<double>(), p["y"]!.GetValue<double>(), p["z"]!.GetValue<double>());

    private static string Id(JsonObject o) => o["id"]!.GetValue<string>();

    private static List<string> Maps(JsonObject o) => Strings(o["maps"]);

    private static List<string> Strings(JsonNode? node) => [.. (node as JsonArray ?? []).Select(n => n!.GetValue<string>())];
}
