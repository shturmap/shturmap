using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.Zones;

namespace Shturmap.Cli.QuestRun;

internal static class QuestRunGame
{
    public const double ZoneShipTolerance = 0.25;

    public static List<QuestFact> Facts(QuestRunManifest manifest, string mode, JsonNode tasks, Catalogue cat,
        IReadOnlyList<JsonObject> answers, IReadOnlyDictionary<string, QuestFact> previous)
    {
        var result = new List<QuestFact>();
        var source = manifest.Items.FirstOrDefault(i => i.Source == "game" && i.Key == "zones");
        var game = source?.DataPath is { } path ? File.ReadLines(path).Where(l => l.Length > 0).Select(l => JsonNode.Parse(l)!)
            .Where(n => n["mapId"] is not null && n["corners"] is JsonArray).ToList() : [];
        var tdSource = manifest.Items.Single(i => i.Source == "tarkov.dev" && i.Key == mode + "/tasks");
        var tdZones = ZoneCompare.Zones(tasks);
        var indexes = new Dictionary<string, int>();
        foreach (var group in tdZones.GroupBy(z => (z.MapId, z.Id)).OrderBy(g => g.Key.Id, StringComparer.Ordinal).ThenBy(g => g.Key.MapId, StringComparer.Ordinal))
        {
            var matches = game.Where(g => g["id"]?.GetValue<string>() == group.Key.Id && g["mapId"]?.GetValue<string>() == group.Key.MapId).ToList();
            var tdShape = Shapes(group.Select(td => Shape(td.Outline, td.Top, td.Bottom)));
            var gameShape = matches.Count == 0 ? null : GameShapes(matches);
            double Distance(TdZone td, JsonNode match)
            {
                var points = match["corners"]!.AsArray().Select(c => (c![0]!.GetValue<double>(), c[2]!.GetValue<double>())).Distinct().ToList();
                var height = td.Top is { } top && td.Bottom is { } bottom
                    ? Math.Max(Math.Abs(top - match["top"]!.GetValue<double>()), Math.Abs(bottom - match["bottom"]!.GetValue<double>())) : 0;
                var footprint = td.Outline.Count > 0 && points.Count > 0 ? ZoneCompare.Hausdorff(points, td.Outline) : double.PositiveInfinity;
                return Math.Max(height, footprint);
            }
            var distance = matches.Count == 0 ? double.PositiveInfinity : Math.Max(group.Max(td => matches.Min(g => Distance(td, g))),
                matches.Max(g => group.Min(td => Distance(td, g))));
            var same = distance <= ZoneCompare.Tolerance;
            foreach (var quest in group.SelectMany(td => td.Tasks).Distinct())
            {
                var index = indexes.GetValueOrDefault(quest);
                indexes[quest] = index + 1;
                var f = new QuestFact
                {
                    Fact = $"{quest}|zone shape|{group.Key.MapId}:{group.Key.Id}|{mode}", Quest = quest, QuestName = cat.QuestName(quest),
                    Trader = cat.TraderNames.GetValueOrDefault(cat.Quests.GetValueOrDefault(quest)?.TraderId ?? "", ""),
                    Kind = "zone shape", Target = group.Key.Id, FactIndex = index, Modes = [mode], GameEquivalent = same,
                    MarkOnly = matches.Count > 0 && !same && distance <= ZoneShipTolerance,
                    Values = new FactValues
                    {
                        TarkovDev = new FactSource(tdShape.DeepClone(), new JsonObject { ["file"] = tdSource.Key, ["sha"] = tdSource.Hash, ["map"] = group.Key.MapId }),
                        Game = gameShape is null ? null : new FactSource(gameShape.DeepClone(),
                            new JsonObject { ["file"] = source!.DataPath, ["sha"] = source.Hash, ["map"] = group.Key.MapId }),
                    },
                };
                QuestRunOwner.Apply(f, answers, previous.GetValueOrDefault(f.Fact), cat);
                result.Add(QuestRunRules.Decide(f));
            }
        }
        // Unclaimed game zones are retained as facts, without inventing a quest that uses them.
        var tdKeys = tdZones.Select(z => (z.MapId, z.Id)).ToHashSet();
        foreach (var volumes in game.Where(g => !tdKeys.Contains((g["mapId"]!.GetValue<string>(), g["id"]!.GetValue<string>())))
            .GroupBy(g => (Map: g["mapId"]!.GetValue<string>(), Id: g["id"]!.GetValue<string>())))
        {
            var map = volumes.Key.Map;
            var id = volumes.Key.Id;
            var fact = new QuestFact
            {
                Fact = $"|zone shape|{map}:{id}|{mode}", Kind = "zone shape", Target = id, Modes = [mode], MarkOnly = true,
                Values = new FactValues { Game = new FactSource(GameShapes(volumes), new JsonObject { ["file"] = source!.DataPath, ["sha"] = source.Hash, ["map"] = map }) },
            };
            QuestRunOwner.Apply(fact, answers, previous.GetValueOrDefault(fact.Fact), cat);
            result.Add(QuestRunRules.Decide(fact));
        }
        return result;
    }

    private static JsonArray GameShapes(IEnumerable<JsonNode> volumes) => Shapes(volumes.Select(g =>
        Shape(g["corners"]!.AsArray().Select(c => (c![0]!.GetValue<double>(), c[2]!.GetValue<double>())), g["top"]!.GetValue<double>(), g["bottom"]!.GetValue<double>())));

    private static JsonArray Shapes(IEnumerable<JsonObject> shapes) => new([.. shapes.OrderBy(s => s.ToJsonString(), StringComparer.Ordinal).Select(s => (JsonNode)s)]);

    private static JsonObject Shape(IEnumerable<(double X, double Z)> outline, double? top, double? bottom) => new()
    {
        ["outline"] = new JsonArray([.. outline.Distinct().OrderBy(p => p.X).ThenBy(p => p.Z).Select(p => (JsonNode)new JsonArray(p.X, p.Z))]),
        ["top"] = top, ["bottom"] = bottom,
    };
}
