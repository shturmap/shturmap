using System.Text.Json.Nodes;

namespace Shturmap.Cli.QuestRun;

internal static partial class QuestRunStory
{
    /// <summary>Item positions already in the run's source snapshot, PvE first: loose loot and quest-item locations.
    /// No game files or downloads are opened here.</summary>
    internal static Dictionary<string, List<GameZone>> ReadItemPlaces(QuestRunManifest manifest)
    {
        var found = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal);
        foreach (var mode in new[] { "pve", "regular" })
        {
            var current = new Dictionary<string, List<GameZone>>(StringComparer.Ordinal);
            void Add(string item, string map, JsonNode? position)
            {
                if (position is not JsonObject p || p["x"] is null || p["y"] is null || p["z"] is null)
                    return;
                if (!current.TryGetValue(item, out var list))
                    current[item] = list = [];
                list.Add(new GameZone(map, p["x"]!.GetValue<double>(), p["y"]!.GetValue<double>(), p["z"]!.GetValue<double>()));
            }
            foreach (var map in QuestRunFacts.Entries(QuestRunPictures.Data(manifest, mode + "/maps")?["data"]?["maps"]))
                foreach (var loot in (map["lootLoose"] as JsonArray ?? []).OfType<JsonObject>())
                    foreach (var item in (loot["items"] as JsonArray ?? []).OfType<JsonValue>())
                        Add(item.GetValue<string>(), map["id"]!.GetValue<string>(), loot["position"]);
            foreach (var task in QuestRunFacts.Entries(QuestRunPictures.Data(manifest, mode + "/tasks")?["data"]?["tasks"]))
                foreach (var objective in (task["objectives"] as JsonArray ?? []).OfType<JsonObject>().Where(o =>
                    o["type"]?.GetValue<string>() is "findItem" or "findQuestItem"))
                {
                    var items = (objective["items"] as JsonArray ?? []).Select(i => i!.GetValue<string>())
                        .Concat(objective["questItem"]?.GetValue<string>() is { } item ? [item] : []).Distinct().ToList();
                    foreach (var location in (objective["possibleLocations"] as JsonArray ?? []).OfType<JsonObject>())
                        foreach (var position in (location["positions"] as JsonArray ?? []).OfType<JsonObject>())
                            foreach (var id in items)
                                Add(id, location["map"]!.GetValue<string>(), position);
                    foreach (var zone in (objective["zones"] as JsonArray ?? []).OfType<JsonObject>())
                        foreach (var id in items)
                            if (zone["map"]?.GetValue<string>() is { } map)
                                Add(id, map, zone["position"]);
                }
            foreach (var (item, positions) in current)
                found.TryAdd(item, positions.DistinctBy(p => (p.Map, p.X, p.Y, p.Z)).ToList());
        }
        return found;
    }

    internal static JsonArray ItemPlaces(SptObjective objective, IReadOnlyList<string> maps,
        IReadOnlyDictionary<string, List<GameZone>>? places)
    {
        if (places is null || !(objective.Type == "findItem" || objective.Kind == "CompletableItem"))
            return [];
        return new JsonArray([.. objective.Items.SelectMany(i => places.GetValueOrDefault(i) ?? [])
            .Where(p => maps.Count == 0 || maps.Contains(p.Map)).DistinctBy(p => (p.Map, p.X, p.Y, p.Z))
            .OrderBy(p => p.Map, StringComparer.Ordinal).ThenBy(p => p.X).ThenBy(p => p.Y).ThenBy(p => p.Z)
            .GroupBy(p => p.Map).Select(g => (JsonNode)new JsonObject
            {
                ["map"] = g.Key,
                ["positions"] = new JsonArray([.. g.Select(p => (JsonNode)new JsonObject { ["x"] = p.X, ["y"] = p.Y, ["z"] = p.Z })]),
            })]);
    }
}
