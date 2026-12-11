using System.Text.Json.Nodes;

namespace Shturmap.Cli.Zones;

/// <summary>A tarkov.dev map: its id, normalized name and the preset bundle its scenePath names ("maps/x.bundle" → "x.bundle").</summary>
internal sealed record TdMap(string Id, string Name, string? Bundle);

/// <summary>One zone volume of tarkov.dev's task objectives (the same map, id and position once, with every task that names it).</summary>
internal sealed record TdZone(string MapId, string Id, V3 Position, IReadOnlyList<(double X, double Z)> Outline, double? Top, double? Bottom, IReadOnlyList<string> Tasks);

/// <summary>A line of diff.jsonl.</summary>
internal sealed record ZoneDiff(string Against, string? Mode, string Kind, string Map, string Id, JsonObject Detail);

/// <summary>Per map and mode, how tarkov.dev's zones compare with the game's.</summary>
internal sealed record MapComparison(string Map, int Pairs, int PairsFound, int Compared, int Same, int CentersWithin, double MaxCenter,
    int FootprintsDiffer, double MaxFootprint, int HeightsDiffer, double MaxHeight, int GameOnlyIds, IReadOnlyList<string> TarkovDevOnlyIds);

/// <summary>
/// The zones command's comparisons: the game's zones against tarkov.dev's (per mode, from the shared cache's tasks and
/// maps files) and against the previous run's. Same place: center, footprint and top and bottom each within
/// <see cref="Tolerance"/>.
/// </summary>
internal static class ZoneCompare
{
    /// <summary>1 cm: what counts as the same place or the same shape.</summary>
    public const double Tolerance = 0.01;

    public static IReadOnlyList<TdMap> Maps(JsonNode mapsFile) =>
        Entries(mapsFile["data"]?["maps"])
            .Select(m => new TdMap(m["id"]!.GetValue<string>(), m["normalizedName"]?.GetValue<string>() ?? m["id"]!.GetValue<string>(),
                m["scenePath"]?.GetValue<string>() is { Length: > 0 } p ? p.Split('/')[^1] : null))
            .ToList();

    public static IReadOnlyList<TdZone> Zones(JsonNode tasksFile)
    {
        var zones = new Dictionary<(string, string, V3), (JsonObject Zone, List<string> Tasks)>();
        foreach (var task in Entries(tasksFile["data"]?["tasks"]))
        {
            var taskId = task["id"]?.GetValue<string>() ?? "";
            foreach (var objective in task["objectives"]?.AsArray().OfType<JsonObject>() ?? [])
            {
                foreach (var z in objective["zones"]?.AsArray().OfType<JsonObject>() ?? [])
                {
                    if (z["id"]?.GetValue<string>() is not { } id || z["map"]?.GetValue<string>() is not { } map || Vec(z["position"]) is not { } at)
                        continue;
                    var key = (map, id, at);
                    if (!zones.TryGetValue(key, out var seen))
                        zones[key] = seen = (z, []);
                    if (!seen.Tasks.Contains(taskId))
                        seen.Tasks.Add(taskId);
                }
            }
        }
        return zones.Select(kv => new TdZone(kv.Key.Item1, kv.Key.Item2, kv.Key.Item3,
            (kv.Value.Zone["outline"]?.AsArray().OfType<JsonObject>() ?? []).Select(p => (Num(p["x"]) ?? 0, Num(p["z"]) ?? 0)).ToList(),
            Num(kv.Value.Zone["top"]), Num(kv.Value.Zone["bottom"]), kv.Value.Tasks)).ToList();
    }

    // tarkov.dev's files keep maps and tasks as an object by id (json.tarkov.dev) or as an array (GraphQL's shape).
    private static IEnumerable<JsonObject> Entries(JsonNode? node) => node switch
    {
        JsonObject o => o.Select(kv => kv.Value).OfType<JsonObject>(),
        JsonArray a => a.OfType<JsonObject>(),
        _ => [],
    };

    private static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;

    private static V3? Vec(JsonNode? n) => Num(n?["x"]) is { } x && Num(n?["y"]) is { } y && Num(n?["z"]) is { } z ? new V3(x, y, z) : null;

    /// <summary>The largest distance from a point of one set to the nearest of the other (both ways), on the ground (x, z).</summary>
    public static double Hausdorff(IReadOnlyList<(double X, double Z)> a, IReadOnlyList<(double X, double Z)> b)
    {
        static double D((double X, double Z) p, (double X, double Z) q) => Math.Sqrt((p.X - q.X) * (p.X - q.X) + (p.Z - q.Z) * (p.Z - q.Z));
        static double OneWay(IReadOnlyList<(double X, double Z)> from, IReadOnlyList<(double X, double Z)> to) => from.Max(p => to.Min(q => D(p, q)));
        return Math.Max(OneWay(a, b), OneWay(b, a));
    }

    /// <summary>
    /// The game's zones against one mode's tarkov.dev zones, map by map: each game volume whose map and id tarkov.dev has
    /// against tarkov.dev's nearest volume of that id (same or differs), the ids only one side has once per map.
    /// </summary>
    public static (IReadOnlyList<ZoneDiff> Lines, IReadOnlyList<MapComparison> Maps) AgainstTarkovDev(
        string mode, IReadOnlyList<ZoneVolume> game, IReadOnlyList<TdMap> maps, IReadOnlyList<TdZone> td)
    {
        var lines = new List<ZoneDiff>();
        var stats = new List<MapComparison>();
        var byBundle = maps.Where(m => m.Bundle is not null).GroupBy(m => m.Bundle!).ToDictionary(g => g.Key, g => g.First());
        var mapNames = maps.ToDictionary(m => m.Id, m => m.Name);
        var gameByMap = game.Where(v => byBundle.ContainsKey(v.Bundle)).GroupBy(v => byBundle[v.Bundle].Id).ToDictionary(g => g.Key, g => g.ToList());
        var tdByMap = td.GroupBy(z => z.MapId).ToDictionary(g => g.Key, g => g.ToList());

        foreach (var mapId in gameByMap.Keys.Union(tdByMap.Keys).OrderBy(id => mapNames.GetValueOrDefault(id, id), StringComparer.Ordinal))
        {
            var map = mapNames.GetValueOrDefault(mapId, mapId);
            var gameIds = (gameByMap.GetValueOrDefault(mapId) ?? []).GroupBy(v => v.Id).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            var tdIds = (tdByMap.GetValueOrDefault(mapId) ?? []).GroupBy(z => z.Id).ToDictionary(g => g.Key, g => g.ToList(), StringComparer.Ordinal);
            int compared = 0, same = 0, within = 0, footprints = 0, heights = 0;
            double maxCenter = 0, maxFootprint = 0, maxHeight = 0;

            foreach (var (id, volumes) in gameIds.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            {
                if (!tdIds.TryGetValue(id, out var theirs))
                {
                    lines.Add(new ZoneDiff("tarkov.dev", mode, "only in the game files", map, id, new JsonObject
                    {
                        ["volumes"] = volumes.Count,
                        ["sources"] = new JsonArray([.. volumes.Select(v => (JsonNode)$"level{v.Level}:{v.Components[0]}")]),
                        ["center"] = ZoneJson.Vec(volumes[0].Center),
                    }));
                    continue;
                }
                foreach (var v in volumes)
                {
                    var nearest = theirs.MinBy(z => V3.Distance(z.Position, v.Center))!;
                    var center = V3.Distance(nearest.Position, v.Center);
                    double? footprint = nearest.Outline.Count > 0 ? Hausdorff(v.Corners.Select(c => (c.X, c.Z)).ToList(), nearest.Outline) : null;
                    double? height = nearest.Top is { } top && nearest.Bottom is { } bottom ? Math.Max(Math.Abs(v.Top - top), Math.Abs(v.Bottom - bottom)) : null;
                    var isSame = center <= Tolerance && (footprint ?? 0) <= Tolerance && (height ?? 0) <= Tolerance;
                    compared++;
                    same += isSame ? 1 : 0;
                    within += center <= Tolerance ? 1 : 0;
                    footprints += footprint > Tolerance ? 1 : 0;
                    heights += height > Tolerance ? 1 : 0;
                    maxCenter = Math.Max(maxCenter, center);
                    maxFootprint = Math.Max(maxFootprint, footprint ?? 0);
                    maxHeight = Math.Max(maxHeight, height ?? 0);
                    lines.Add(new ZoneDiff("tarkov.dev", mode, isSame ? "same place" : "position or shape differs", map, id, new JsonObject
                    {
                        ["source"] = $"level{v.Level}:{v.Components[0]}",
                        ["center"] = ZoneJson.Vec(v.Center),
                        ["tarkovDevPosition"] = ZoneJson.Vec(nearest.Position),
                        ["centerMetres"] = Math.Round(center, 4),
                        ["footprintMetres"] = footprint is { } f ? Math.Round(f, 4) : null,
                        ["topBottomMetres"] = height is { } h ? Math.Round(h, 4) : null,
                        ["tasks"] = new JsonArray([.. nearest.Tasks.Select(t => (JsonNode)t)]),
                    }));
                }
            }

            var tdOnly = tdIds.Keys.Where(id => !gameIds.ContainsKey(id)).Order(StringComparer.Ordinal).ToList();
            foreach (var id in tdOnly)
            {
                lines.Add(new ZoneDiff("tarkov.dev", mode, "only in tarkov.dev", map, id, new JsonObject
                {
                    ["volumes"] = tdIds[id].Count,
                    ["position"] = ZoneJson.Vec(tdIds[id][0].Position),
                    ["tasks"] = new JsonArray([.. tdIds[id].SelectMany(z => z.Tasks).Distinct().Select(t => (JsonNode)t)]),
                }));
            }
            stats.Add(new MapComparison(map, tdIds.Count, tdIds.Count - tdOnly.Count, compared, same, within, maxCenter, footprints, maxFootprint,
                heights, maxHeight, gameIds.Keys.Count(id => !tdIds.ContainsKey(id)), tdOnly));
        }
        return (lines, stats);
    }

    /// <summary>
    /// This run's zones against the previous run's, per bundle and id: volumes paired nearest first; one left over in this
    /// run is new, in the previous one gone; a pair whose center or size moved by more than <see cref="Tolerance"/> moved.
    /// </summary>
    public static IReadOnlyList<ZoneDiff> AgainstPrevious(IReadOnlyList<ZoneVolume> previous, IReadOnlyList<ZoneVolume> now, Func<string, string> mapOf)
    {
        var lines = new List<ZoneDiff>();
        var before = previous.GroupBy(v => (v.Bundle, v.Id)).ToDictionary(g => g.Key, g => g.ToList());
        var after = now.GroupBy(v => (v.Bundle, v.Id)).ToDictionary(g => g.Key, g => g.ToList());
        foreach (var key in before.Keys.Union(after.Keys).OrderBy(k => k.Bundle, StringComparer.Ordinal).ThenBy(k => k.Id, StringComparer.Ordinal))
        {
            var old = before.GetValueOrDefault(key)?.ToList() ?? [];
            var current = after.GetValueOrDefault(key)?.ToList() ?? [];
            var pairs = (from o in old from c in current select (o, c, d: V3.Distance(o.Center, c.Center))).OrderBy(p => p.d).ToList();
            var map = mapOf(key.Bundle);
            while (pairs.Count > 0)
            {
                var (o, c, d) = pairs[0];
                old.RemoveAll(x => ReferenceEquals(x, o));
                current.RemoveAll(x => ReferenceEquals(x, c));
                pairs.RemoveAll(p => ReferenceEquals(p.o, o) || ReferenceEquals(p.c, c));
                var resized = V3.Distance(o.Size, c.Size);
                if (d > Tolerance || resized > Tolerance)
                    lines.Add(new ZoneDiff("previous run", null, "moved", map, key.Id, new JsonObject
                    {
                        ["bundle"] = key.Bundle, ["center"] = ZoneJson.Vec(c.Center), ["previousCenter"] = ZoneJson.Vec(o.Center),
                        ["movedMetres"] = Math.Round(d, 4), ["sizeChangedMetres"] = Math.Round(resized, 4),
                        ["source"] = $"level{c.Level}:{c.Components[0]}", ["previousSource"] = $"level{o.Level}:{o.Components[0]}",
                    }));
            }
            foreach (var c in current)
                lines.Add(new ZoneDiff("previous run", null, "new", map, key.Id, new JsonObject
                    { ["bundle"] = key.Bundle, ["center"] = ZoneJson.Vec(c.Center), ["source"] = $"level{c.Level}:{c.Components[0]}" }));
            foreach (var o in old)
                lines.Add(new ZoneDiff("previous run", null, "gone", map, key.Id, new JsonObject
                    { ["bundle"] = key.Bundle, ["previousCenter"] = ZoneJson.Vec(o.Center), ["previousSource"] = $"level{o.Level}:{o.Components[0]}" }));
        }
        return lines;
    }
}

/// <summary>zones.jsonl and diff.jsonl lines, written and read back.</summary>
internal static class ZoneJson
{
    public static JsonArray Vec(V3 v) => [Math.Round(v.X, 6), Math.Round(v.Y, 6), Math.Round(v.Z, 6)];

    private static V3 ReadVec(JsonNode? n) => new(n![0]!.GetValue<double>(), n[1]!.GetValue<double>(), n[2]!.GetValue<double>());

    public static JsonObject Line(ZoneVolume v, TdMap? map) => new()
    {
        ["map"] = map?.Name,
        ["mapId"] = map?.Id,
        ["bundle"] = v.Bundle,
        ["id"] = v.Id,
        ["families"] = new JsonArray([.. v.Families.Select(f => (JsonNode)f)]),
        ["center"] = Vec(v.Center),
        ["size"] = Vec(v.Size),
        ["axes"] = new JsonArray([.. v.Axes.Select(a => (JsonNode)Vec(a))]),
        ["corners"] = new JsonArray([.. v.Corners.Select(c => (JsonNode)Vec(c))]),
        ["top"] = Math.Round(v.Top, 6),
        ["bottom"] = Math.Round(v.Bottom, 6),
        ["isTrigger"] = v.IsTrigger,
        ["gameObject"] = v.GameObject,
        ["source"] = new JsonObject
        {
            ["level"] = $"level{v.Level}",
            ["scene"] = v.Scene,
            ["gameObject"] = v.GameObjectPathId,
            ["components"] = new JsonArray([.. v.Components.Select(c => (JsonNode)c)]),
            ["collider"] = v.Collider,
        },
    };

    public static ZoneVolume Read(JsonNode line)
    {
        var source = line["source"]!;
        return new ZoneVolume(
            line["bundle"]!.GetValue<string>(),
            int.Parse(source["level"]!.GetValue<string>()["level".Length..], System.Globalization.CultureInfo.InvariantCulture),
            source["scene"]!.GetValue<string>(),
            line["id"]!.GetValue<string>(),
            line["families"]!.AsArray().Select(f => f!.GetValue<long>()).ToList(),
            line["gameObject"]!.GetValue<string>(),
            source["gameObject"]!.GetValue<long>(),
            source["components"]!.AsArray().Select(c => c!.GetValue<long>()).ToList(),
            source["collider"]!.GetValue<long>(),
            ReadVec(line["center"]),
            ReadVec(line["size"]),
            line["axes"]!.AsArray().Select(ReadVec).ToList(),
            line["corners"]!.AsArray().Select(ReadVec).ToList(),
            line["isTrigger"]!.GetValue<bool>());
    }

    public static JsonObject Line(ZoneDiff d)
    {
        var o = new JsonObject { ["against"] = d.Against };
        if (d.Mode is not null)
            o["mode"] = d.Mode;
        o["kind"] = d.Kind;
        o["map"] = d.Map;
        o["id"] = d.Id;
        foreach (var (k, v) in d.Detail)
            o[k] = v?.DeepClone();
        return o;
    }
}
