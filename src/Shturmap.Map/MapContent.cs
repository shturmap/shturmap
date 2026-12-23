using Shturmap.Core;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Map;

/// <summary>An objective of an active quest as it concerns one map.</summary>
/// <param name="Places">Where on this map; empty for objectives with no fixed place (kills, hand-ins).</param>
public sealed record ObjectiveOnMap(ApiTask Quest, ApiObjective Objective, IReadOnlyList<WorldPoint> Places, bool Done);

public sealed record MapContent(IReadOnlyList<MapMarker> Markers, IReadOnlyList<MapZone> Zones, IReadOnlyList<ObjectiveOnMap> Objectives)
{
    /// <summary>Where the map's loot containers stand; drawn only on a sheet (<see cref="MapScene.Containers"/>).</summary>
    public IReadOnlyList<WorldPoint> Containers { get; init; } = [];

    /// <summary>Markers that light with a marker pointed at: a gated extract's switches and lock, a switch's extracts
    /// (<see cref="MapContentBuilder.ExtractSwitchLinks"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Links { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Per quest, the lock groups of the keys it needs on this map (<see cref="MapContentBuilder.QuestKeys"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> QuestKeys { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>Per quest, the groups of the boss markers its open kill objectives target on this map
    /// (<see cref="MapContentBuilder.QuestBosses"/>).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> QuestBosses { get; init; } = new Dictionary<string, IReadOnlyList<string>>();

    /// <summary>
    /// As a PMC raid's map shows it: without the Scav extracts (tarkov.dev's faction "scav"); the PMC's and the shared
    /// ones stay. The app holds the same rule in its own code: GameSession's content in a raid, and
    /// MainWindow.PreviewSceneAsync's <c>pmc</c> (What's New's <c>extracts</c> preview, the tour's PMC chapters).
    /// <c>shturmap-cli frames</c>' scenes, which can't reference the app, use this one, where the tests reach it. Keep
    /// them alike.
    /// </summary>
    public MapContent InPmcRaid() => this with { Markers = Markers.Where(m => m.Kind != MarkerKind.ExtractScav).ToList() };
}

/// <summary>Builds what to draw on a map: extracts, transits, and the active quests' objectives.</summary>
public static class MapContentBuilder
{
    /// <param name="mapId">The map being played (its own extracts are shown).</param>
    /// <param name="activeQuests">Quests in progress; their objectives on this map are drawn.</param>
    /// <param name="doneObjectives">Objective ids already completed.</param>
    public static MapContent Build(GameData data, string mapId, IEnumerable<string> activeQuests, IReadOnlySet<string> doneObjectives)
    {
        var markers = new List<MapMarker>();
        var zones = new List<MapZone>();
        var objectives = new List<ObjectiveOnMap>();
        if (!data.Maps.TryGetValue(mapId, out var map))
            return new MapContent(markers, zones, objectives);
        var sameArtwork = data.MapIdsSharing(map.NormalizedName);

        // Landmarks first, so everything else draws over them (owner, 2026-10-03: locked doors with their keys,
        // switches, and on a sheet the containers, all from tarkov.dev's data).
        markers.AddRange(Landmarks(data, map));
        zones.AddRange(Hazards(map));

        foreach (var extract in map.Extracts ?? [])
        {
            if (extract.Position is null)
                continue;
            var kind = extract.Faction switch
            {
                "pmc" => MarkerKind.ExtractPmc,
                "scav" => MarkerKind.ExtractScav,
                _ => MarkerKind.ExtractShared,
            };
            markers.Add(new MapMarker("extract:" + extract.Id, kind, extract.Position.ToWorld(), extract.Name ?? MapTexts.MarkerExtract)
            {
                SwitchSteps = SwitchSteps(data, map, extract),
            });
        }

        foreach (var transit in map.Transits ?? [])
        {
            if (transit.Position is null)
                continue;
            var label = transit.Map is not null && data.Maps.TryGetValue(transit.Map, out var t)
                ? MapTexts.MarkerTransitTo(map: t.Name)
                : MapTexts.MarkerTransitElsewhere;
            markers.Add(new MapMarker("transit:" + transit.Id, MarkerKind.Transit, transit.Position.ToWorld(), label));
        }

        // Spawns, one marker per spawn zone at the centroid of the zone's points, or per group where the zone lies
        // apart (owner, 2026-10-02: the player needs to know which area has Scavs, where bosses and snipers are, not
        // every spawn point).
        markers.AddRange(SpawnZones(data, map));

        var targets = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var questId in activeQuests)
        {
            if (!data.Tasks.TryGetValue(questId, out var quest))
                continue;
            foreach (var objective in quest.Objectives ?? [])
            {
                var done = doneObjectives.Contains(objective.Id);
                var kind = objective.Kind;
                var optional = Handovers.Optional(quest, objective);
                var places = new List<WorldPoint>();

                foreach (var zone in objective.Zones ?? [])
                {
                    if (zone.Map is null || !sameArtwork.Contains(zone.Map) || zone.Position is null)
                        continue;
                    // The same zone is listed once per map variant; draw it once.
                    if (places.Any(p => p.HorizontalDistanceTo(zone.Position.ToWorld()) < 0.5))
                        continue;
                    places.Add(zone.Position.ToWorld());
                    markers.Add(new MapMarker($"objective:{objective.Id}:{places.Count}", done ? MarkerKind.ObjectiveDone : MarkerKind.Objective,
                        zone.Position.ToWorld(), quest.Name, quest.Id, kind, optional));
                    if (zone.Outline is { Count: >= 3 } outline)
                        zones.Add(new MapZone($"zone:{objective.Id}:{places.Count}", done ? MarkerKind.ObjectiveDone : MarkerKind.Objective,
                            outline.Select(p => p.ToWorld()).ToList(), quest.Id));
                }

                // "Maybe here" only where the thing has several places: tarkov.dev lists every quest item's spot as a
                // possible location, also where there is just one (owner, 2026-10-06: Population Census's journal had a
                // "?"; 57 of 109 such objectives in PvE have one place). One place is a place like any other.
                var possible = PlacesItCanBe(data, objective) is null or > 1;
                foreach (var location in objective.PossibleLocations ?? [])
                {
                    if (location.Map is null || !sameArtwork.Contains(location.Map))
                        continue;
                    foreach (var position in location.Positions ?? [])
                    {
                        // The same spot is listed once per map variant (Factory and Night Factory); draw it once.
                        if (places.Any(p => p.DistanceTo(position.ToWorld()) < SameSpot))
                            continue;
                        places.Add(position.ToWorld());
                        markers.Add(new MapMarker($"objective:{objective.Id}:{places.Count}",
                            done ? MarkerKind.ObjectiveDone : possible ? MarkerKind.PossibleLocation : MarkerKind.Objective,
                            position.ToWorld(), quest.Name, quest.Id, kind, optional));
                    }
                }

                var onThisMap = places.Count > 0 || (objective.Maps ?? []).Any(sameArtwork.Contains) ||
                                ((objective.Maps ?? []).Count == 0 && quest.Map is not null && sameArtwork.Contains(quest.Map));
                if (onThisMap)
                    objectives.Add(new ObjectiveOnMap(quest, objective, places, done));

                // Whom a kill objective still open asks for here: on this map, or on any (it names none).
                if (!done && objective.Type == "shoot" && data.ObjectiveFacts.TryGetValue(objective.Id, out var facts) && facts.Targets.Count > 0
                    && ((objective.Maps ?? []).Count == 0 || objective.Maps!.Any(sameArtwork.Contains)))
                {
                    if (!targets.TryGetValue(quest.Id, out var named))
                        targets[quest.Id] = named = [];
                    named.AddRange(facts.Targets);
                }
            }
        }
        return new MapContent(markers, zones, objectives)
        {
            Containers = Containers(map),
            Links = ExtractSwitchLinks(data, map),
            QuestKeys = QuestKeys(objectives, sameArtwork),
            QuestBosses = QuestBosses(data, targets, markers),
        };
    }

    /// <summary>
    /// The bosses and AI squads each quest's open kill objectives target on this map, as the groups of their markers
    /// (<see cref="BossGroup"/>; a zone two bosses share counts for each). A target is a mob's id in the data, as the
    /// objective's facts give it from before translation ("bossKilla", "ExUsec", "sectantPriest"), or its name; an
    /// objective for any boss lists them all, and lights them all. A guard ("followerBully") is not its boss. A quest
    /// picked, pointed at or held lights those zones, which otherwise rest stepped back (owner, 2026-10-17, from a panel
    /// of four: "A").
    /// </summary>
    /// <param name="targets">Per quest, the targets of its kill objectives still open that count on this map.</param>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> QuestBosses(GameData data, IReadOnlyDictionary<string, List<string>> targets,
        IReadOnlyList<MapMarker> markers)
    {
        var groups = markers.Where(m => m.Kind == MarkerKind.BossSpawn).Select(m => m.Group).OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        var bosses = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var (quest, named) in targets)
        {
            bool Targeted(string mob) => named.Any(t => t == mob
                || (data.Mobs.TryGetValue(mob, out var m) && string.Equals(t, m.Name, StringComparison.OrdinalIgnoreCase)));
            var lit = groups.Where(g => BossesOf(g).Any(Targeted)).ToList();
            if (lit.Count > 0)
                bosses[quest] = lit;
        }
        return bosses;
    }

    /// <summary>
    /// The keys each quest with something on this map needs here, as lock groups (<see cref="KeyGroup"/>): the
    /// quest's <c>neededKeys</c> for this map and its objectives' own keys, the same sources BRING's "key for …"
    /// reads. A picked or pointed-at quest lights those locks too (owner, 2026-10-03: Golden Swag's trailer park cabin
    /// door didn't light with the quest).
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> QuestKeys(IReadOnlyList<ObjectiveOnMap> objectives, IReadOnlySet<string> sameArtwork)
    {
        var keys = new Dictionary<string, IReadOnlyList<string>>(StringComparer.Ordinal);
        foreach (var quest in objectives.GroupBy(o => o.Quest.Id))
        {
            var task = quest.First().Quest;
            var ids = (task.NeededKeys ?? []).Where(k => k.Map is not null && sameArtwork.Contains(k.Map)).SelectMany(k => k.Keys ?? [])
                .Concat(quest.SelectMany(o => (o.Objective.RequiredKeys ?? []).SelectMany(k => k)))
                .Distinct(StringComparer.Ordinal)
                .Select(KeyGroup)
                .ToList();
            if (ids.Count > 0)
                keys[quest.Key] = ids;
        }
        return keys;
    }

    /// <summary>
    /// A marker's English name, whatever the data's language: an extract's or a switch's as tarkov.dev names it in
    /// English (<see cref="GameData.EnglishName"/>), any other marker's label. For code that picks a marker by its name
    /// (the previews' examples): the label is in the data's language, so an English name matches nothing in German.
    /// </summary>
    public static string EnglishName(GameData data, MapMarker marker)
    {
        var colon = marker.Id.IndexOf(':');
        return colon > 0 && marker.Id[..colon] is "extract" or "switch" ? data.EnglishName(marker.Id[(colon + 1)..], marker.Label) : marker.Label;
    }

    /// <summary>
    /// An extract and what leaving there takes light together (owner, 2026-10-03, from the map audit: you have to find
    /// the switch to leave; 2026-10-17, from a panel of three: "A", a badge on the extract and the link on pointing).
    /// The steps are the hand-kept table's (<see cref="SwitchExits"/>: tarkov.dev's own switches tell no extract apart,
    /// the verification of 2026-10-17), else the data's switches where they tell the extract apart (a switch that unlocks
    /// one of those counts too; <see cref="SwitchExits.FromData"/>). Only steps the data places have markers; the chain
    /// runs through the others. Marker ids: "extract:&lt;id&gt;", "switch:&lt;id&gt;" and, for a keycard's panel on the way,
    /// "lock:&lt;id&gt;".
    /// </summary>
    public static IReadOnlyDictionary<string, IReadOnlyList<string>> ExtractSwitchLinks(GameData data, ApiMap map)
    {
        var links = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        void Link(string a, string b)
        {
            if (!links.TryGetValue(a, out var set))
                links[a] = set = new HashSet<string>(StringComparer.Ordinal);
            set.Add(b);
        }
        foreach (var extract in map.Extracts ?? [])
        {
            if (extract.Position is null)
                continue;
            foreach (var step in SwitchSteps(data, map, extract) ?? [])
            {
                Link("extract:" + extract.Id, step);
                Link(step, "extract:" + extract.Id);
            }
        }
        return links.ToDictionary(l => l.Key, l => (IReadOnlyList<string>)l.Value.Order(StringComparer.Ordinal).ToList(), StringComparer.Ordinal);
    }

    /// <summary>
    /// The markers of the steps an extract takes, in the order of use (<see cref="MapMarker.SwitchSteps"/>): those of
    /// <see cref="SwitchExits.Of"/> the data places, a switch's or a lock's that has a marker (<see cref="Landmarks"/>).
    /// Null for an extract no switch gates.
    /// </summary>
    public static IReadOnlyList<string>? SwitchSteps(GameData data, ApiMap map, ApiExtract extract)
    {
        var steps = SwitchExits.Of(data, map, extract);
        if (steps.Count == 0)
            return null;
        bool Placed(SwitchExits.Step step) => step.Lock
            ? (map.Locks ?? []).Any(l => l.Id == step.Id && l.Position is not null && l.LockType is "door" or "trunk")
            : (map.Switches ?? []).Any(s => s.Id == step.Id && s.Position is not null);
        return steps.Where(Placed).Select(s => s.MarkerId).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>The group a lock's marker carries: pointing at its key (anywhere in the window) lights it.</summary>
    public static string KeyGroup(string keyId) => "key:" + keyId;

    /// <summary>
    /// How many places, on every map, the thing an objective is about can be at (tarkov.dev's possible locations): more
    /// than one makes each a "maybe here" place, with a "?" on the map and a line on the quest's card saying so. A spot
    /// counts once: tarkov.dev lists it once per map variant (Factory and Night Factory, Ground Zero and Ground Zero 21+),
    /// and once more where it names a map twice (2026-10-13: One Less Loose End's 5 spots read "One of 10 places", and
    /// Possessor's one spot had a "?"). In three dimensions, so that spots above one another on two floors stay two.
    /// Null where it has a known spot but also names a map without one: there are more places than known spots, and no
    /// number says how many (build ruling, 2026-12-23: Batya's patch lies on four maps, three of them with a known spot).
    /// </summary>
    public static int? PlacesItCanBe(GameData data, ApiObjective objective)
    {
        var spots = new List<WorldPoint>();
        foreach (var position in (objective.PossibleLocations ?? []).SelectMany(l => l.Positions ?? []))
        {
            if (!spots.Any(p => p.DistanceTo(position.ToWorld()) < SameSpot))
                spots.Add(position.ToWorld());
        }
        // A map's variants are one map, and one the data doesn't have counts for none.
        string? Shared(string? map) => map is not null && data.Maps.GetValueOrDefault(map) is { } m ? data.DefinitionFor(m.NormalizedName)?.Key ?? m.NormalizedName : null;
        var known = (objective.PossibleLocations ?? []).Where(l => l.Positions is { Count: > 0 }).Select(l => Shared(l.Map)).ToHashSet();
        return spots.Count > 0 && (objective.Maps ?? []).Select(Shared).Any(m => m is not null && !known.Contains(m)) ? null : spots.Count;
    }

    // Two of tarkov.dev's positions this close are one spot listed twice.
    private const double SameSpot = 0.5;

    /// <summary>The key a lock marker's group names, or null for any other group.</summary>
    public static string? KeyOf(string? group) =>
        group is not null && group.StartsWith("key:", StringComparison.Ordinal) ? group["key:".Length..] : null;

    /// <summary>
    /// The map's locks and switches as markers, from tarkov.dev's data (owner, 2026-10-03). A lock (a door, or a car's
    /// trunk: both need a key) is labelled with its key's short name, as printed on the key ("TGL MO"), and "needs
    /// power" where the data says so; its group is the key, so pointing at the key lights every lock it opens. A
    /// switch is labelled with its name (power, alarm, elevator, trap switches); a name the data leaves untranslated is
    /// just "Switch". Container locks would mark containers, which on a sheet are dots already; the data has none.
    /// </summary>
    public static IReadOnlyList<MapMarker> Landmarks(GameData data, ApiMap map)
    {
        var markers = new List<MapMarker>();
        foreach (var l in map.Locks ?? [])
        {
            if (l.Position is null || l.LockType is not ("door" or "trunk"))
                continue;
            var label = (l.Key, l.NeedsPower) switch
            {
                ({ } key, false) => data.ItemShortName(key),
                ({ } key, true) => MapTexts.MarkerLockNeedsPower(key: data.ItemShortName(key)),
                (null, false) => MapTexts.MarkerLocked,
                (null, true) => MapTexts.MarkerLockedNeedsPower,
            };
            markers.Add(new MapMarker("lock:" + (l.Id ?? markers.Count.ToString(System.Globalization.CultureInfo.InvariantCulture)), MarkerKind.Lock,
                l.Position.ToWorld(), label, l.Key is { } k ? KeyGroup(k) : null));
        }
        foreach (var s in map.Switches ?? [])
        {
            if (s.Position is null)
                continue;
            var name = s.Name is { Length: > 0 } n && !n.StartsWith("switch_", StringComparison.Ordinal) ? n : MapTexts.MarkerSwitch;
            markers.Add(new MapMarker("switch:" + s.Id, MarkerKind.Switch, s.Position.ToWorld(), name));
        }
        return markers;
    }

    /// <summary>
    /// Hazards tarkov.dev outlines: Labyrinth's traps ("hazard"), trap-sized only, up to <see cref="HazardMaxArea"/>,
    /// and minefields ("minefield"), whatever their size. Labyrinth's 18 traps are 2–27 m²; its 19th "hazard" is
    /// 54 × 58 m, below the central hall's floor, and the data doesn't say what it is, so it is left out rather than
    /// hatching the whole hall. Minefields are drawn where the artwork doesn't draw them itself (owner, 2026-10-03):
    /// Woods, Shoreline, Lighthouse, Streets and Terminal have "mines" layers, Customs, Reserve, Interchange and Ground
    /// Zero don't; the renderer leaves them out over artwork that shows them (<see cref="MinefieldGroup"/>,
    /// <see cref="MapArtwork.ShowsMinefields"/>). "sniper" zones are the border snipers' kill zones (owner, 2026-10-03,
    /// from the map audit), not sniper-Scav spawns: all 107 are named "ScavRole/Marksman", five of their eight maps
    /// have no sniper Scavs at all, and they lie at the map's edges, where the artwork of Customs, Ground Zero, Streets
    /// and Interchange draws them as "danger" groups. They are drawn the same way, where the artwork doesn't
    /// (<see cref="SniperZoneGroup"/>, <see cref="MapArtwork.ShowsSniperZones"/>): the hatch means "this area kills you".
    /// </summary>
    public static IReadOnlyList<MapZone> Hazards(ApiMap map)
    {
        var hazards = map.Hazards ?? [];
        var traps = hazards
            .Where(h => h.HazardType == "hazard" && h.Outline is { Count: >= 3 } outline && Area(outline) <= HazardMaxArea)
            .Select((h, i) => new MapZone($"hazard:{i}", MarkerKind.Hazard, h.Outline!.Select(p => p.ToWorld()).ToList()));
        var minefields = hazards
            .Where(h => h.HazardType == "minefield" && h.Outline is { Count: >= 3 })
            .Select((h, i) => new MapZone($"minefield:{i}", MarkerKind.Hazard, h.Outline!.Select(p => p.ToWorld()).ToList(), MinefieldGroup));
        var snipers = hazards
            .Where(h => h.HazardType == "sniper" && h.Outline is { Count: >= 3 })
            .Select((h, i) => new MapZone($"sniper-zone:{i}", MarkerKind.Hazard, h.Outline!.Select(p => p.ToWorld()).ToList(), SniperZoneGroup));
        return [.. traps, .. minefields, .. snipers];
    }

    /// <summary>The group of a minefield's zone, so the renderer can leave it out over artwork that draws minefields.</summary>
    public const string MinefieldGroup = "minefield";

    /// <summary>The group of a border sniper's kill zone, left out over artwork that draws them; labelled "Sniper zone".</summary>
    public const string SniperZoneGroup = "sniper-zone";

    /// <summary>The largest hazard drawn, in m² (a trap; see <see cref="Hazards"/>).</summary>
    public const double HazardMaxArea = 50;

    // A polygon's area on the ground (x, z), shoelace formula.
    private static double Area(IReadOnlyList<ApiPosition> outline)
    {
        var sum = 0.0;
        for (var i = 0; i < outline.Count; i++)
        {
            var (a, b) = (outline[i], outline[(i + 1) % outline.Count]);
            sum += a.X * b.Z - b.X * a.Z;
        }
        return Math.Abs(sum) / 2;
    }

    /// <summary>Where the map's loot containers stand (each place once).</summary>
    public static IReadOnlyList<WorldPoint> Containers(ApiMap map) =>
        (map.LootContainers ?? []).Where(c => c.Position is not null).Select(c => c.Position!.ToWorld()).Distinct().ToList();

    /// <summary>
    /// One marker per spawn zone, at the centroid (the mean of X, Y and Z) of the zone's points: AI Scav zones
    /// (side "scav", category "bot" or "all", not "sniper"), sniper zones (side "scav", categories "bot" and
    /// "sniper") and, per boss, each of its spawn locations. The data gives zones by name; a zone whose points lie
    /// apart is split into its groups (<see cref="Groups"/>), one marker each, so no marker stands where nothing
    /// spawns. A boss marker says the boss's chance on the map, as Plan does, and what applies to this zone when it
    /// is less ("Kollontay 75% · 50% here"; <see cref="SpawnLabel"/>), on the zone's largest group only; that is its label
    /// while lit. At rest only each boss's likeliest zone is named, with the chance on the map alone ("Kollontay 75%";
    /// <see cref="MapMarker.RestLabel"/>). Bosses whose groups have the same centroid (Customs' Stronghold lists the same
    /// points for Reshala and Knight) share one marker.
    /// </summary>
    public static IReadOnlyList<MapMarker> SpawnZones(GameData data, ApiMap map)
    {
        var markers = new List<MapMarker>();
        var spawns = (map.Spawns ?? []).Where(s => s.Position is not null && s.Sides?.Contains("scav") == true).ToList();
        foreach (var zone in spawns.Where(s => s.Categories?.Any(c => c is "bot" or "all") == true && s.Categories?.Contains("sniper") != true)
                     .GroupBy(s => s.ZoneName ?? ""))
            foreach (var (group, i) in Groups(Distinct(zone.Select(s => s.Position!.ToWorld()))).Select((g, i) => (g, i)))
                markers.Add(new MapMarker(GroupId("scav:" + zone.Key, i), MarkerKind.ScavSpawn, Centroid(group), ""));
        foreach (var zone in spawns.Where(s => s.Categories?.Contains("bot") == true && s.Categories?.Contains("sniper") == true).GroupBy(s => s.ZoneName ?? ""))
            foreach (var (group, i) in Groups(Distinct(zone.Select(s => s.Position!.ToWorld()))).Select((g, i) => (g, i)))
                markers.Add(new MapMarker(GroupId("sniper:" + zone.Key, i), MarkerKind.SniperSpawn, Centroid(group), MapTexts.MarkerSniper));

        // Per boss or AI squad and zone: the label parts and the zone's points (the payload can list one boss several
        // times). Bosses and the AI squads the bosses list carries (owner, 2026-10-03, from the map audit): Rogues,
        // Raiders, cultists, Black Division and AF are as deadly and have spawn zones and chances in the data. Only the
        // AI PMCs (pmcUSEC, pmcBEAR) and the infected crowd are left out: they come everywhere and are no squad with a place.
        var zones = new List<(string Mob, string Zone, List<SpawnPart> Parts, List<WorldPoint> Points)>();
        // A boss's or squad's chance on the map is its likeliest entry's, as Plan says it (GameData.BossMobsOn): The
        // Lab lists Raider groups from 60 % down to 35 %.
        var onMap = (map.Bosses ?? []).GroupBy(b => b.Mob).ToDictionary(g => g.Key, g => Percent(g.Max(b => b.SpawnChance)));
        foreach (var boss in map.Bosses ?? [])
        {
            if (boss.Mob is "pmcUSEC" or "pmcBEAR" || GameData.IsInfectedCrowd(boss.Mob))
                continue;
            var name = data.Mobs.TryGetValue(boss.Mob, out var mob) ? mob.Name : boss.Mob;
            var chance = onMap[boss.Mob];
            foreach (var location in boss.SpawnLocations ?? [])
            {
                if (location.Positions is not { Count: > 0 } positions)
                    continue;
                var key = location.Name ?? "";
                var index = zones.FindIndex(z => z.Mob == boss.Mob && z.Zone == key);
                if (index < 0)
                {
                    zones.Add((boss.Mob, key, [], []));
                    index = zones.Count - 1;
                }
                // What the data gives this zone, when it is less than the chance on the map: the zone's share of a spawn
                // with several zones, or a group's own chance where likelier groups spawn elsewhere.
                int? here = location.Chance < 0.995 ? Percent(location.Chance)
                    : Percent(boss.SpawnChance) < chance ? Percent(boss.SpawnChance)
                    : null;
                var part = new SpawnPart(name, chance, here);
                if (!zones[index].Parts.Contains(part))
                    zones[index].Parts.Add(part);
                zones[index].Points.AddRange(positions.Select(p => p.ToWorld()));
            }
        }
        // Each boss's likeliest zone, the one that names it at rest (owner, 2026-10-17, from a panel of four: "A", stepped
        // back until it matters): the largest share, the data's first on a tie.
        var likeliest = zones.Select((zone, z) => (zone.Mob, Share: Share(zone.Parts), z)).GroupBy(x => x.Mob)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.Share).First().z, StringComparer.Ordinal);
        var placed = new List<(WorldPoint At, List<string> Mobs, List<SpawnPart> Parts, List<SpawnPart> AtRest, string Id)>();
        foreach (var (zone, z) in zones.Select((zone, z) => (zone, z)))
        {
            foreach (var (group, i) in Groups(Distinct(zone.Points)).Select((g, i) => (g, i)))
            {
                var at = Centroid(group);
                // The zone's share is said once, on its largest group; at rest only the likeliest zone's largest group is
                // named, with the chance on the map alone ("Killa 75%").
                List<SpawnPart> parts = i == 0 ? zone.Parts : [];
                List<SpawnPart> rest = i == 0 && likeliest[zone.Mob] == z ? [.. zone.Parts.Select(p => p with { Here = null }).Distinct()] : [];
                var same = placed.FindIndex(p => p.At.HorizontalDistanceTo(at) < 3 && Math.Abs(p.At.Y - at.Y) < 3);
                if (same < 0)
                {
                    placed.Add((at, [zone.Mob], [.. parts], rest, GroupId($"boss:{zone.Mob}:{zone.Zone}", i)));
                    continue;
                }
                if (!placed[same].Mobs.Contains(zone.Mob))
                    placed[same].Mobs.Add(zone.Mob);
                placed[same].Parts.AddRange(parts.Where(p => !placed[same].Parts.Contains(p)));
                placed[same].AtRest.AddRange(rest.Where(p => !placed[same].AtRest.Contains(p)));
            }
        }
        foreach (var p in placed)
            markers.Add(new MapMarker(p.Id, MarkerKind.BossSpawn, p.At, SpawnLabel(p.Parts), BossGroup(p.Mobs)) { RestLabel = SpawnLabel(p.AtRest) });
        return markers;
    }

    // How much of a boss's chance a zone has: all of it where no part says less, else the most a part says ("· 40% here").
    private static int Share(List<SpawnPart> parts) => parts.Any(p => p.Here is null) ? int.MaxValue : parts.Max(p => p.Here!.Value);

    /// <summary>One entry of a boss or AI squad at a place: its name, its chance on the map, and what the data gives
    /// this place when it is less (a zone's share, or a less likely group's own chance), else null.</summary>
    public sealed record SpawnPart(string Name, int Chance, int? Here);

    /// <summary>
    /// A boss marker's label, in one format with Plan's line ("Kollontay 75%"): the name, its chance on the map, and
    /// "· N% here" when less applies to this place: "Kollontay 75% · 50% here", "Reshala 75% · 33% here / Knight
    /// 25%". Several entries of one name at one place say one figure for the place, the highest: The Lab's 2nd floor
    /// has Raider groups at 60, 45 and 35 % ("Raider 60%"), its basement at 45 and 40 % ("Raider 60% · 45% here").
    /// Until 2026-10-09 such a place listed every chance ("Raider 60%, 45%, 35%"), a third format beside these two.
    /// </summary>
    public static string SpawnLabel(IEnumerable<SpawnPart> parts) =>
        string.Join(" / ", parts.GroupBy(p => (p.Name, p.Chance)).Select(g => g.All(p => p.Here is not null)
            ? MapTexts.MarkerBossChanceHere(boss: g.Key.Name, chance: g.Key.Chance, here: g.Max(p => p.Here))
            : MapTexts.MarkerBossChance(boss: g.Key.Name, chance: g.Key.Chance)));

    // A marker must stand among its points: within 25 m across and 3 m (about a floor) in height of one of them.
    // tarkov.dev's zones can span 450 m (Customs, Interchange) or reach into a bunker (Reserve), and one marker at
    // the mean of all their points stood up to 250 m from the nearest one (owner, 2026-10-02: the centroid, but no
    // marker where nothing spawns).
    private const double GroupReach = 25, GroupFloor = 3;
    // In the gap between two points a floor of height weighs like 17 m across.
    private const double HeightWeight = 5;

    /// <summary>
    /// A zone's points in groups, as few as can be: a group whose centroid doesn't stand among its points (see
    /// <see cref="GroupReach"/>) is cut in two at its widest gap, until every group's does. Largest group first.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<WorldPoint>> Groups(IReadOnlyList<WorldPoint> points)
    {
        var done = new List<IReadOnlyList<WorldPoint>>();
        var open = new Stack<IReadOnlyList<WorldPoint>>();
        if (points.Count > 0)
            open.Push(points);
        while (open.TryPop(out var group))
        {
            var centre = Centroid(group);
            if (group.Any(p => p.HorizontalDistanceTo(centre) <= GroupReach && Math.Abs(p.Y - centre.Y) <= GroupFloor))
            {
                done.Add(group);
                continue;
            }
            var (a, b) = SplitAtWidestGap(group);
            open.Push(b);
            open.Push(a);
        }
        return done.OrderByDescending(g => g.Count).ToList();
    }

    // Cuts the longest edge of the points' minimum spanning tree: the two sides are the groups with the widest gap
    // between them.
    private static (List<WorldPoint> A, List<WorldPoint> B) SplitAtWidestGap(IReadOnlyList<WorldPoint> points)
    {
        static double Gap(WorldPoint a, WorldPoint b) =>
            Math.Sqrt(Math.Pow(a.HorizontalDistanceTo(b), 2) + Math.Pow(HeightWeight * (a.Y - b.Y), 2));
        var n = points.Count;
        var inTree = new bool[n];
        var best = Enumerable.Repeat(double.MaxValue, n).ToArray();
        var from = new int[n];
        best[0] = 0;
        from[0] = -1;
        for (var k = 0; k < n; k++)
        {
            var u = -1;
            for (var v = 0; v < n; v++)
                if (!inTree[v] && (u < 0 || best[v] < best[u]))
                    u = v;
            inTree[u] = true;
            for (var v = 0; v < n; v++)
            {
                if (inTree[v])
                    continue;
                var gap = Gap(points[u], points[v]);
                if (gap < best[v])
                {
                    best[v] = gap;
                    from[v] = u;
                }
            }
        }
        var cut = Enumerable.Range(1, n - 1).MaxBy(v => best[v]);
        // The side of the cut edge that hangs from "cut": every point whose path to the tree's root passes it.
        var side = new bool[n];
        for (var v = 0; v < n; v++)
        {
            var w = v;
            while (w >= 0 && w != cut)
                w = from[w];
            side[v] = w == cut;
        }
        return (Enumerable.Range(0, n).Where(v => !side[v]).Select(v => points[v]).ToList(),
                Enumerable.Range(0, n).Where(v => side[v]).Select(v => points[v]).ToList());
    }

    // The first group keeps the zone's id; further groups count on from 2.
    private static string GroupId(string id, int index) => index == 0 ? id : $"{id}:{index + 1}";

    /// <summary>The group of a boss marker: "boss:" and the bosses that share it, joined by "+".</summary>
    public static string BossGroup(IEnumerable<string> mobs) => "boss:" + string.Join("+", mobs);

    /// <summary>The bosses of a boss marker's group.</summary>
    public static IReadOnlyList<string> BossesOf(string group) =>
        group.StartsWith("boss:", StringComparison.Ordinal) ? group["boss:".Length..].Split('+') : [];

    /// <summary>The mean of the points, in all three coordinates.</summary>
    public static WorldPoint Centroid(IReadOnlyList<WorldPoint> points) =>
        new(points.Average(p => p.X), points.Average(p => p.Y), points.Average(p => p.Z));

    // The same point listed twice (one zone repeated in the payload) must not pull the centroid toward it.
    private static List<WorldPoint> Distinct(IEnumerable<WorldPoint> points)
    {
        var kept = new List<WorldPoint>();
        foreach (var p in points)
        {
            if (!kept.Any(k => k.HorizontalDistanceTo(p) < 0.5 && Math.Abs(k.Y - p.Y) < 0.5))
                kept.Add(p);
        }
        return kept;
    }

    private static int Percent(double share) => (int)Math.Round(share * 100);
}
