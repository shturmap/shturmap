using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Text.Json.Serialization;
using Shturmap.Core.Logs;

namespace Shturmap.Data.TarkovDev;

/// <summary>A place on a map as tarkov.dev gives it (metres, y up), to a tenth of a metre.</summary>
public sealed record DriftPoint(double X, double Y, double Z)
{
    public static DriftPoint? Of(ApiPosition? p) => p is null ? null : new(Math.Round(p.X, 1), Math.Round(p.Y, 1), Math.Round(p.Z, 1));

    public double DistanceTo(DriftPoint other) =>
        Math.Sqrt((X - other.X) * (X - other.X) + (Y - other.Y) * (Y - other.Y) + (Z - other.Z) * (Z - other.Z));

    public override string ToString() => string.Create(CultureInfo.InvariantCulture, $"({X:0}, {Z:0})");
}

/// <summary>One thing of a map, a quest or the hideout: its name for the report, where it is, and the facts the app's
/// rules read of it, field by field, as text that compares across languages (ids, numbers, the game's own keys).</summary>
public sealed record DriftThing(string Name, DriftPoint? At, SortedDictionary<string, string> Facts);

/// <summary>A boss on a map: its highest spawn chance (0 to 1) and the zone of its likeliest spawn.</summary>
public sealed record DriftBoss(string Name, double Chance, string? Zone);

/// <param name="Facts">The map's own: its raid time, its access keys.</param>
/// <param name="Spawns">Spawn points by who and what spawns there ("pmc/player"); they carry no ids.</param>
/// <param name="Hazards">Hazards by type ("minefield"); they carry no ids either.</param>
public sealed record DriftMap(
    string Name,
    SortedDictionary<string, string> Facts,
    SortedDictionary<string, DriftThing> Extracts,
    SortedDictionary<string, DriftThing> Transits,
    SortedDictionary<string, DriftThing> Locks,
    SortedDictionary<string, DriftThing> Switches,
    SortedDictionary<string, DriftBoss> Bosses,
    SortedDictionary<string, List<DriftPoint>> Spawns,
    SortedDictionary<string, List<DriftPoint>> Hazards);

/// <param name="Requirements">Its trader, map, level, faction, Kappa and Lightkeeper marks and the quests before it.</param>
/// <param name="Needs">Its needed keys by map.</param>
public sealed record DriftQuest(
    string Name,
    SortedDictionary<string, string> Requirements,
    SortedDictionary<string, string> Needs,
    SortedDictionary<string, DriftThing> Objectives);

/// <summary>
/// What of tarkov.dev's data the app's rules assume (docs/UPDATES.md, "What the rules assume"), kept by a developer build
/// at each load to tell the developer when it changed substantially (<see cref="DataDrift"/>; owner, 2026-11-04, D5).
/// By id, so it compares across the data's languages; names are for the report only. A section is null when the
/// snapshot wasn't made from that file (the hideout's comes with the item sources, after the rest).
/// </summary>
public sealed record DriftSnapshot
{
    /// <summary>The file's shape; a kept snapshot of another shape is taken as none.</summary>
    public const int Shape = 1;

    public int Version { get; init; } = Shape;

    /// <summary>tarkov.dev's name of the mode ("pve", "regular"; <see cref="GameData.Slug"/>).</summary>
    public required string Mode { get; init; }

    /// <summary>The data's language: objectives' wording is compared only between snapshots of one language.</summary>
    public required string Language { get; init; }

    public DateTimeOffset TakenAt { get; init; }

    /// <summary>By the map's normalizedName.</summary>
    public SortedDictionary<string, DriftMap>? Maps { get; init; }

    public SortedDictionary<string, DriftQuest>? Quests { get; init; }

    /// <summary>Mob ids to their names ("bossKilla").</summary>
    public SortedDictionary<string, string>? Mobs { get; init; }

    public SortedDictionary<string, string>? Traders { get; init; }

    /// <summary>Item ids to their names: which items there are, no facts of theirs.</summary>
    public SortedDictionary<string, string>? Items { get; init; }

    /// <summary>Each hideout level's item needs, by "station id:level"; each fact an item id to its count ("2 FIR").</summary>
    public SortedDictionary<string, DriftThing>? Hideout { get; init; }

    /// <summary>The snapshot of the data's maps, quests, mobs, traders and items (no hideout).</summary>
    public static DriftSnapshot Of(GameData data, DateTimeOffset at) => new()
    {
        Mode = GameData.Slug(data.Mode),
        Language = data.Language,
        TakenAt = at,
        Maps = new(data.Maps.Values.GroupBy(m => m.NormalizedName, StringComparer.Ordinal).ToDictionary(g => g.Key, g => MapOf(data, g.First()), StringComparer.Ordinal), StringComparer.Ordinal),
        Quests = new(data.Tasks.Values.ToDictionary(t => t.Id, t => QuestOf(data, t), StringComparer.Ordinal), StringComparer.Ordinal),
        Mobs = new(data.Mobs.Values.ToDictionary(m => m.Id, m => m.Name, StringComparer.Ordinal), StringComparer.Ordinal),
        Traders = new(data.Traders.Values.ToDictionary(t => t.Id, t => t.Name, StringComparer.Ordinal), StringComparer.Ordinal),
        Items = new(data.ItemNames.ToDictionary(StringComparer.Ordinal), StringComparer.Ordinal),
    };

    /// <summary>The snapshot of the item sources' hideout needs (no prices: they change by the minute).</summary>
    public static DriftSnapshot Of(GameMode mode, string language, ItemSources sources, DateTimeOffset at) => new()
    {
        Mode = GameData.Slug(mode),
        Language = language,
        TakenAt = at,
        Hideout = new(sources.HideoutNeeds.GroupBy(n => $"{n.StationId}:{n.Level}", StringComparer.Ordinal).ToDictionary(g => g.Key, g =>
            new DriftThing($"{g.First().Station} {g.First().Level}", null, Facts(g.GroupBy(n => n.ItemId, StringComparer.Ordinal).Select(i =>
                (i.Key, (string?)string.Join("+", i.Select(n => n.Count.ToString(CultureInfo.InvariantCulture) + (n.FoundInRaid ? " FIR" : "")).Order(StringComparer.Ordinal)))))),
            StringComparer.Ordinal), StringComparer.Ordinal),
    };

    /// <summary>This snapshot's sections over the kept one's: what to keep after a load that made only some of them.</summary>
    public DriftSnapshot Over(DriftSnapshot? kept) => kept is null ? this : this with
    {
        Maps = Maps ?? kept.Maps,
        Quests = Quests ?? kept.Quests,
        Mobs = Mobs ?? kept.Mobs,
        Traders = Traders ?? kept.Traders,
        Items = Items ?? kept.Items,
        Hideout = Hideout ?? kept.Hideout,
        Language = Maps is null && Quests is null ? kept.Language : Language,
    };

    private static DriftMap MapOf(GameData data, ApiMap map) => new(
        map.Name,
        Facts(("raidDuration", map.RaidDuration?.ToString(CultureInfo.InvariantCulture)), ("accessKeys", Joined(map.AccessKeys))),
        Things(map.Extracts, e => e.Id, e => new DriftThing(data.EnglishName(e.Id, e.Name), DriftPoint.Of(e.Position), Facts(
            ("faction", e.Faction),
            ("key", data.ExtractKeys.GetValueOrDefault(e.Id)),
            ("switches", Joined(e.Switches)),
            ("transfer", e.TransferItem is { } t ? string.Create(CultureInfo.InvariantCulture, $"{t.Item}×{t.Count}") : null)))),
        Things(map.Transits, t => t.Id, t => new DriftThing(t.Description ?? t.Id, DriftPoint.Of(t.Position), Facts(("to", t.Map)))),
        Things(map.Locks, l => l.Id, l => new DriftThing($"{l.LockType} {(l.Key is { } key ? data.ItemName(key) : "")}".Trim(), DriftPoint.Of(l.Position),
            Facts(("type", l.LockType), ("key", l.Key), ("power", l.NeedsPower ? "yes" : null)))),
        Things(map.Switches, s => s.Id, s => new DriftThing(data.EnglishName(s.Id, s.Name), DriftPoint.Of(s.Position),
            Facts(("activates", Joined(s.Activates?.Select(a => $"{a.Operation}:{a.Switch}")))))),
        new((map.Bosses ?? []).Where(b => b.Mob is not ("pmcUSEC" or "pmcBEAR")).GroupBy(b => b.Mob, StringComparer.Ordinal).ToDictionary(g => g.Key, g =>
        {
            var likeliest = g.MaxBy(b => b.SpawnChance)!;
            var zone = likeliest.SpawnLocations?.MaxBy(l => l.Chance)?.Name;
            return new DriftBoss(data.Mobs.TryGetValue(g.Key, out var mob) ? mob.Name : g.Key, Math.Round(likeliest.SpawnChance, 3), zone);
        }, StringComparer.Ordinal), StringComparer.Ordinal),
        Points(map.Spawns, s => $"{Joined(s.Sides)}/{Joined(s.Categories)}", s => s.Position),
        Points(map.Hazards, h => h.HazardType ?? "", h => h.Position));

    private static DriftQuest QuestOf(GameData data, ApiTask task) => new(
        task.Name,
        Facts(
            ("trader", task.Trader),
            ("map", task.Map),
            ("level", task.MinPlayerLevel?.ToString(CultureInfo.InvariantCulture)),
            ("faction", task.FactionName),
            ("kappa", task.KappaRequired ? "yes" : null),
            ("lightkeeper", task.LightkeeperRequired ? "yes" : null),
            ("after", Joined(task.TaskRequirements?.Select(r => $"{r.Task}:{Joined(r.Status)}")))),
        Facts((task.NeededKeys ?? []).Where(k => k.Map is not null).GroupBy(k => k.Map!, StringComparer.Ordinal)
            .Select(g => ("neededKeys " + g.Key, Joined(g.SelectMany(k => k.Keys ?? []))))),
        Things(task.Objectives, o => o.Id, o => ObjectiveOf(data, o)));

    private static DriftThing ObjectiveOf(GameData data, ApiObjective o)
    {
        var facts = data.ObjectiveFacts.GetValueOrDefault(o.Id);
        var takesItems = o.Items is { Count: > 0 } || o.QuestItem is not null || o.MarkerItem is not null || o.UseAny is { Count: > 0 };
        return new DriftThing(o.Type ?? "?", null, Facts(
            ("type", o.Type),
            ("optional", o.Optional ? "yes" : null),
            ("maps", Joined(o.Maps)),
            ("zones", Joined(o.Zones?.Select(z => z.Id))),
            ("places", Joined(o.PossibleLocations?.Select(l => $"{l.Map}×{l.Positions?.Count ?? 0}"))),
            (takesItems ? "itemCount" : "count", o.Count?.ToString(CultureInfo.InvariantCulture)),
            ("items", Joined(o.Items)),
            ("questItem", o.QuestItem),
            ("markerItem", o.MarkerItem),
            ("useAny", Joined(o.UseAny)),
            ("requiredKeys", Joined(o.RequiredKeys?.Select(set => string.Join("|", set.Order(StringComparer.Ordinal))))),
            ("foundInRaid", o.FoundInRaid ? "yes" : null),
            ("wearing", Joined(o.Wearing?.Select(set => string.Join("|", set.Select(i => i.Id).Order(StringComparer.Ordinal))))),
            ("notWearing", Joined(o.NotWearing?.Select(i => i.Id))),
            ("usingWeapon", Joined(o.UsingWeapon)),
            ("usingWeaponMods", Joined(o.UsingWeaponMods?.Select(set => string.Join("|", set.Order(StringComparer.Ordinal))))),
            ("targets", Joined(facts?.Targets)),
            ("exitStatus", Joined(facts?.ExitStatus)),
            ("conditions", Joined(facts?.Conditions)),
            ("exit", facts?.Exit),
            (DataDrift.Wording, o.Description is { Length: > 0 } text ? Hash(text) : null)));
    }

    private static SortedDictionary<string, DriftThing> Things<T>(IEnumerable<T>? things, Func<T, string?> id, Func<T, DriftThing> of)
    {
        var all = new SortedDictionary<string, DriftThing>(StringComparer.Ordinal);
        foreach (var thing in things ?? [])
            if (id(thing) is { Length: > 0 } key)
                all.TryAdd(key, of(thing));
        return all;
    }

    private static SortedDictionary<string, List<DriftPoint>> Points<T>(IEnumerable<T>? things, Func<T, string> kind, Func<T, ApiPosition?> at) =>
        new((things ?? []).Select(t => (Kind: kind(t), At: DriftPoint.Of(at(t)))).Where(t => t.At is not null)
            .GroupBy(t => t.Kind, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Select(t => t.At!).ToList(), StringComparer.Ordinal), StringComparer.Ordinal);

    // The facts with a value; one without is left out (and compares as none).
    private static SortedDictionary<string, string> Facts(params IEnumerable<(string Key, string? Value)> facts)
    {
        var all = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (key, value) in facts)
            if (!string.IsNullOrEmpty(value))
                all[key] = value;
        return all;
    }

    private static string? Joined(IEnumerable<string?>? values) =>
        values?.Where(v => !string.IsNullOrEmpty(v)).Order(StringComparer.Ordinal).ToList() is { Count: > 0 } list ? string.Join(",", list) : null;

    private static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)))[..12];
}

/// <summary>One change between two snapshots.</summary>
/// <param name="Group">What it is counted under in the line: a map's name, or "maps", "quests", "hideout", "items",
/// "mobs", "traders".</param>
/// <param name="OnMap">The group is a map: the line names it before its counts ("Customs 2 extracts").</param>
/// <param name="Kind">What is counted, plural ("extracts", "bosses' chances", "quests' objectives").</param>
/// <param name="Key">What one counts as one of the kind (an extract's id, a quest's id).</param>
/// <param name="Subject">Its name in the report.</param>
/// <param name="What">What changed, in a few words ("added", "moved 12 m", "faction: scav → pmc").</param>
public sealed record DriftChange(string Group, bool OnMap, string Kind, string Key, string Subject, string What);

/// <summary>What changed between the kept snapshot and the new one: empty when nothing did past the thresholds.</summary>
public sealed partial record DriftReport(DriftSnapshot Was, DriftSnapshot Now, IReadOnlyList<DriftChange> Changes)
{
    /// <summary>The notice's line: "tarkov.dev's PvE data changed: Customs 2 extracts, 3 bosses' chances; 5 quests'
    /// objectives (data-drift report, docs/UPDATES.md)", at most <paramref name="groups"/> groups and "N more".</summary>
    public string Line(int groups = 4)
    {
        var all = Summary().ToList();
        var said = string.Join("; ", all.Take(groups));
        if (all.Count > groups)
            said += $"; {all.Count - groups} more";
        return $"tarkov.dev's {DataDrift.ModeName(Now.Mode)} data changed: {said} (data-drift report, docs/UPDATES.md)";
    }

    /// <summary>Each group's counts: "Customs 2 extracts, 3 bosses' chances", "5 quests' objectives".</summary>
    public IEnumerable<string> Summary() => Changes.GroupBy(c => (c.Group, c.OnMap)).Select(g =>
    {
        var counts = string.Join(", ", g.GroupBy(c => c.Kind).Select(k => Counted(k.Select(c => c.Key).Distinct().Count(), k.Key)));
        return g.Key.OnMap ? $"{g.Key.Group} {counts}" : counts;
    });

    /// <summary>The whole report, as the drift file and <c>shturmap-cli drift</c> write it.</summary>
    public string Text()
    {
        var text = new StringBuilder();
        text.AppendLine(CultureInfo.InvariantCulture, $"tarkov.dev data drift, {DataDrift.ModeName(Now.Mode)}");
        text.AppendLine(CultureInfo.InvariantCulture, $"Kept {When(Was)} against {When(Now)}");
        text.AppendLine();
        if (Changes.Count == 0)
            text.AppendLine("Nothing changed past the thresholds.");
        else
            text.AppendLine(string.Join("; ", Summary()));
        foreach (var group in Changes.GroupBy(c => c.Group))
        {
            text.AppendLine();
            text.AppendLine(group.First().OnMap ? group.Key : char.ToUpperInvariant(group.Key[0]) + group.Key[1..]);
            foreach (var c in group)
                text.AppendLine(CultureInfo.InvariantCulture, $"  {Counted(1, c.Kind)[2..]}: {c.Subject}: {Named(c.What)}");
        }
        text.AppendLine();
        text.AppendLine(DataDrift.Thresholds);
        text.AppendLine();
        text.AppendLine("What the game itself changed, build by build, to read by hand (Shturmap fetches nothing from it):");
        text.AppendLine(CultureInfo.InvariantCulture, $"  {DataDrift.ChangesPage(Now.Mode)}latest, every build at {DataDrift.ChangesPage(Now.Mode)}list");
        text.AppendLine("Then the checks of docs/UPDATES.md: the audits in both modes and the tests against the fresh cache.");
        return text.ToString();
    }

    // Item, quest and trader ids in a change said with their names: "5c94bbff86f7747ee735c08f" as "TerraGroup Labs access
    // keycard"; an id neither snapshot names stays as it is.
    private string Named(string what) => Ids().Replace(what, m => Name(Now, m.Value) ?? Name(Was, m.Value) ?? m.Value);

    private static string? Name(DriftSnapshot s, string id) =>
        s.Items?.GetValueOrDefault(id) ?? s.Quests?.GetValueOrDefault(id)?.Name ?? s.Traders?.GetValueOrDefault(id);

    [GeneratedRegex(@"\b[0-9a-f]{24}\b", RegexOptions.CultureInvariant)]
    private static partial Regex Ids();

    private static string When(DriftSnapshot s) =>
        string.Create(CultureInfo.InvariantCulture, $"{s.TakenAt.ToLocalTime():yyyy-MM-dd HH:mm} ({s.Language})");

    private static string Counted(int count, string kind) =>
        count == 1 ? $"1 {DataDrift.Singular.GetValueOrDefault(kind, kind)}" : $"{count} {kind}";
}

/// <summary>
/// The developer build's check of tarkov.dev's data against the snapshot it kept last (owner, 2026-11-04, decision page:
/// D5, "get a notification when things change substantially that means we need to adapt the app"; docs/DESIGN.md §8,
/// "Developer aids", <i>tarkov.dev's data changed</i>). Compares the fields docs/UPDATES.md lists as the rules'
/// assumptions, never prices. What counts: a map, extract, transit, lock, switch, boss, quest, objective, mob, trader,
/// item or hideout level added or removed; an extract, transit, lock or switch moved <see cref="MovedMetres"/> or more;
/// a spawn point or hazard with none of its kind within that distance on the other side; a boss's chance changed by
/// <see cref="ChanceStep"/> or more, or its likeliest zone; any change of a compared field (a faction, a key, the switches
/// an extract needs, a transit's target, the raid time; a quest's trader, level, prerequisites, needed keys; an
/// objective's type, count, maps, zones, items, targets, conditions; a hideout level's needs); an objective's wording
/// between snapshots of one language.
/// </summary>
public static class DataDrift
{
    /// <summary>A thing with an id that moved this far or more has moved; a spawn point or hazard is matched within it.</summary>
    public const double MovedMetres = 5;

    /// <summary>A boss's spawn chance changed by this much or more (10 points) has changed.</summary>
    public const double ChanceStep = 0.10;

    /// <summary>The objective fact that holds a hash of its wording, compared only within one language.</summary>
    public const string Wording = "wording";

    /// <summary>The thresholds, as the report says them.</summary>
    public static readonly string Thresholds = string.Create(CultureInfo.InvariantCulture,
        $"Counted: anything added or removed; moved {MovedMetres:0} m or more (a spawn point or hazard: none of its kind within ") +
        string.Create(CultureInfo.InvariantCulture, $"{MovedMetres:0} m); a boss's chance by {ChanceStep * 100:0} points or more, or its likeliest zone; ") +
        "any change of the facts the rules read (docs/UPDATES.md, \"What the rules assume\"); wording within one language. " +
        "Prices are never compared.";

    // An objective's facts that are what it takes rather than what it asks.
    private static readonly HashSet<string> NeedFacts = new(StringComparer.Ordinal)
        { "itemCount", "items", "questItem", "markerItem", "useAny", "requiredKeys", "foundInRaid" };

    internal static readonly Dictionary<string, string> Singular = new(StringComparer.Ordinal)
    {
        ["extracts"] = "extract", ["transits"] = "transit", ["locks"] = "lock", ["switches"] = "switch",
        ["spawns"] = "spawn", ["hazards"] = "hazard", ["bosses"] = "boss", ["bosses' chances"] = "boss's chance",
        ["maps added"] = "map added", ["maps removed"] = "map removed",
        ["quests added"] = "quest added", ["quests removed"] = "quest removed",
        ["quests' objectives"] = "quest's objectives", ["quests' needed items"] = "quest's needed items",
        ["quests' requirements"] = "quest's requirements", ["objectives' wording"] = "objective's wording",
        ["hideout levels' needs"] = "hideout level's needs",
        ["items added"] = "item added", ["items removed"] = "item removed",
        ["mobs added"] = "mob added", ["mobs removed"] = "mob removed",
        ["traders added"] = "trader added", ["traders removed"] = "trader removed",
        ["map facts"] = "map fact",
    };

    /// <summary>The mode as the report names it.</summary>
    public static string ModeName(string slug) => slug switch
    {
        "pve" => "PvE",
        "regular" => "PvP",
        "pvp-season" => "seasonal",
        _ => slug,
    };

    /// <summary>tarkov-changes.com's changes of the mode, for the human to read (a pointer only: nothing is fetched).</summary>
    public static string ChangesPage(string slug) =>
        slug == "pve" ? "https://pve.tarkov-changes.com/" : "https://changes.tarkov-changes.com/";

    /// <summary>The folder in a data folder that holds the kept snapshots and the reports.</summary>
    public static string FolderIn(string dataRoot) => Path.Combine(dataRoot, "data-drift");

    /// <summary>The kept snapshot of a mode in that folder.</summary>
    public static string KeptPath(string folder, string slug) => Path.Combine(folder, $"{slug}-kept.json");

    /// <summary>The reports kept in the folder; older ones go.</summary>
    public const int ReportsKept = 20;

    /// <summary>What changed from <paramref name="was"/> to <paramref name="now"/>, in the sections both have.</summary>
    public static DriftReport Compare(DriftSnapshot was, DriftSnapshot now)
    {
        var changes = new List<DriftChange>();
        if (was.Maps is { } wasMaps && now.Maps is { } nowMaps)
        {
            AddedRemoved(changes, "maps", "maps", wasMaps.ToDictionary(m => m.Key, m => m.Value.Name), nowMaps.ToDictionary(m => m.Key, m => m.Value.Name));
            foreach (var (key, map) in nowMaps)
                if (wasMaps.TryGetValue(key, out var old))
                    Map(changes, old, map);
        }
        if (was.Quests is { } wasQuests && now.Quests is { } nowQuests)
        {
            var wording = string.Equals(was.Language, now.Language, StringComparison.OrdinalIgnoreCase);
            AddedRemoved(changes, "quests", "quests", wasQuests.ToDictionary(q => q.Key, q => q.Value.Name), nowQuests.ToDictionary(q => q.Key, q => q.Value.Name));
            foreach (var (id, quest) in nowQuests)
                if (wasQuests.TryGetValue(id, out var old))
                    Quest(changes, id, old, quest, wording);
        }
        if (was.Hideout is { } wasHideout && now.Hideout is { } nowHideout)
            Things(changes, "hideout", false, _ => "hideout levels' needs", wasHideout, nowHideout);
        if (was.Items is { } wasItems && now.Items is { } nowItems)
            AddedRemoved(changes, "items", "items", wasItems, nowItems);
        if (was.Mobs is { } wasMobs && now.Mobs is { } nowMobs)
            AddedRemoved(changes, "mobs", "mobs", wasMobs, nowMobs);
        if (was.Traders is { } wasTraders && now.Traders is { } nowTraders)
            AddedRemoved(changes, "traders", "traders", wasTraders, nowTraders);
        return new DriftReport(was, now, changes);
    }

    private static void Map(List<DriftChange> changes, DriftMap was, DriftMap now)
    {
        var name = now.Name;
        Facts(changes, name, true, _ => "map facts", name, name, "", was.Facts, now.Facts);
        Things(changes, name, true, _ => "extracts", was.Extracts, now.Extracts);
        Things(changes, name, true, _ => "transits", was.Transits, now.Transits);
        Things(changes, name, true, _ => "locks", was.Locks, now.Locks);
        Things(changes, name, true, _ => "switches", was.Switches, now.Switches);
        foreach (var (mob, boss) in now.Bosses)
        {
            if (!was.Bosses.TryGetValue(mob, out var old))
                changes.Add(new(name, true, "bosses", mob, boss.Name, string.Create(CultureInfo.InvariantCulture, $"added, {boss.Chance:P0}")));
            else
            {
                if (Math.Abs(boss.Chance - old.Chance) >= ChanceStep - 1e-9)
                    changes.Add(new(name, true, "bosses' chances", mob, boss.Name, string.Create(CultureInfo.InvariantCulture, $"{old.Chance:P0} → {boss.Chance:P0}")));
                if (old.Zone is not null && boss.Zone is not null && old.Zone != boss.Zone)
                    changes.Add(new(name, true, "bosses", mob, boss.Name, $"likeliest zone {old.Zone} → {boss.Zone}"));
            }
        }
        foreach (var (mob, boss) in was.Bosses)
            if (!now.Bosses.ContainsKey(mob))
                changes.Add(new(name, true, "bosses", mob, boss.Name, "removed"));
        Points(changes, name, "spawns", "spawn point", was.Spawns, now.Spawns);
        Points(changes, name, "hazards", "hazard", was.Hazards, now.Hazards);
    }

    private static void Quest(List<DriftChange> changes, string id, DriftQuest was, DriftQuest now, bool wording)
    {
        Facts(changes, "quests", false, _ => "quests' requirements", id, now.Name, "", was.Requirements, now.Requirements);
        Facts(changes, "quests", false, _ => "quests' needed items", id, now.Name, "", was.Needs, now.Needs);
        foreach (var (objective, thing) in now.Objectives)
        {
            var what = $"objective {thing.Name} {Short(objective)}";
            if (!was.Objectives.TryGetValue(objective, out var old))
                changes.Add(new("quests", false, "quests' objectives", id, now.Name, what + " added"));
            else
            {
                var facts = wording ? old.Facts : new SortedDictionary<string, string>(old.Facts.Where(f => f.Key != Wording).ToDictionary(), StringComparer.Ordinal);
                var nowFacts = wording ? thing.Facts : new SortedDictionary<string, string>(thing.Facts.Where(f => f.Key != Wording).ToDictionary(), StringComparer.Ordinal);
                foreach (var key in facts.Keys.Union(nowFacts.Keys).Order(StringComparer.Ordinal))
                {
                    var a = facts.GetValueOrDefault(key);
                    var b = nowFacts.GetValueOrDefault(key);
                    if (a == b)
                        continue;
                    if (key == Wording)
                        changes.Add(new("quests", false, "objectives' wording", objective, now.Name, what + ": wording changed"));
                    else
                        changes.Add(new("quests", false, NeedFacts.Contains(key) ? "quests' needed items" : "quests' objectives", id, now.Name,
                            $"{what}: {key} {a ?? "none"} → {b ?? "none"}"));
                }
            }
        }
        foreach (var (objective, thing) in was.Objectives)
            if (!now.Objectives.ContainsKey(objective))
                changes.Add(new("quests", false, "quests' objectives", id, now.Name, $"objective {thing.Name} {Short(objective)} removed"));
    }

    private static void Things(List<DriftChange> changes, string group, bool onMap, Func<string, string> kind,
        SortedDictionary<string, DriftThing> was, SortedDictionary<string, DriftThing> now)
    {
        foreach (var (id, thing) in now)
        {
            if (!was.TryGetValue(id, out var old))
            {
                changes.Add(new(group, onMap, kind(""), id, thing.Name, thing.At is { } at ? $"added at {at}" : "added"));
                continue;
            }
            if (old.At is { } a && thing.At is { } b && a.DistanceTo(b) >= MovedMetres)
                changes.Add(new(group, onMap, kind(""), id, thing.Name, string.Create(CultureInfo.InvariantCulture, $"moved {a.DistanceTo(b):0} m, {a} → {b}")));
            else if ((old.At is null) != (thing.At is null))
                changes.Add(new(group, onMap, kind(""), id, thing.Name, thing.At is null ? "no longer placed" : $"placed at {thing.At}"));
            Facts(changes, group, onMap, kind, id, thing.Name, "", old.Facts, thing.Facts);
        }
        foreach (var (id, thing) in was)
            if (!now.ContainsKey(id))
                changes.Add(new(group, onMap, kind(""), id, thing.Name, "removed"));
    }

    private static void Facts(List<DriftChange> changes, string group, bool onMap, Func<string, string> kind, string key, string subject,
        string prefix, SortedDictionary<string, string> was, SortedDictionary<string, string> now)
    {
        foreach (var field in was.Keys.Union(now.Keys).Order(StringComparer.Ordinal))
        {
            var a = was.GetValueOrDefault(field);
            var b = now.GetValueOrDefault(field);
            if (a != b)
                changes.Add(new(group, onMap, kind(field), key, subject, $"{prefix}{field} {a ?? "none"} → {b ?? "none"}"));
        }
    }

    // Things without ids (spawn points, hazards): one with none of its kind within MovedMetres on the other side is new
    // or gone; a point moved that far is one gone and one new.
    private static void Points(List<DriftChange> changes, string group, string kind, string what,
        SortedDictionary<string, List<DriftPoint>> was, SortedDictionary<string, List<DriftPoint>> now)
    {
        foreach (var type in was.Keys.Union(now.Keys).Order(StringComparer.Ordinal))
        {
            var before = was.GetValueOrDefault(type) ?? [];
            var after = now.GetValueOrDefault(type) ?? [];
            foreach (var p in after.Where(p => !before.Any(o => o.DistanceTo(p) < MovedMetres)))
                changes.Add(new(group, true, kind, $"+{type}{p}", $"{what} {type}", $"added at {p}"));
            foreach (var p in before.Where(p => !after.Any(o => o.DistanceTo(p) < MovedMetres)))
                changes.Add(new(group, true, kind, $"-{type}{p}", $"{what} {type}", $"removed at {p}"));
        }
    }

    private static void AddedRemoved(List<DriftChange> changes, string group, string kind,
        IReadOnlyDictionary<string, string> was, IReadOnlyDictionary<string, string> now)
    {
        foreach (var (id, name) in now.Where(n => !was.ContainsKey(n.Key)).OrderBy(n => n.Value, StringComparer.Ordinal))
            changes.Add(new(group, false, kind + " added", id, $"{name} ({id})", "added"));
        foreach (var (id, name) in was.Where(n => !now.ContainsKey(n.Key)).OrderBy(n => n.Value, StringComparer.Ordinal))
            changes.Add(new(group, false, kind + " removed", id, $"{name} ({id})", "removed"));
    }

    private static string Short(string id) => id.Length > 8 ? id[..8] : id;

    /// <summary>The kept snapshot in that file, or null when there is none, it can't be read, or it is of another shape.</summary>
    public static DriftSnapshot? Read(string path)
    {
        try
        {
            if (!File.Exists(path))
                return null;
            using var file = File.OpenRead(path);
            return JsonSerializer.Deserialize(file, DriftJson.Default.DriftSnapshot) is { Version: DriftSnapshot.Shape } kept ? kept : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>Writes a snapshot whole (through a temporary file, so a crash leaves the old one).</summary>
    public static void Write(string path, DriftSnapshot snapshot)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        using (var file = File.Create(temp))
            JsonSerializer.Serialize(file, snapshot, DriftJson.Default.DriftSnapshot);
        File.Move(temp, path, overwrite: true);
    }

    /// <summary>What a load did to the kept snapshot: the first kept, or compared (with the report written when something
    /// changed).</summary>
    public sealed record Seen(bool First, DriftReport? Report, string? ReportPath);

    /// <summary>
    /// A load's snapshot against the folder's kept one of its mode: the first is only kept; after that what changed is
    /// written to a report file (<c>&lt;mode&gt;-&lt;time&gt;.txt</c>, the newest <see cref="ReportsKept"/> kept) and the new
    /// snapshot is kept over the old (sections the load didn't make stay as they were), so a change is said once.
    /// </summary>
    public static Seen See(string folder, DriftSnapshot now)
    {
        var path = KeptPath(folder, now.Mode);
        var kept = Read(path);
        Write(path, now.Over(kept));
        if (kept is null)
            return new Seen(true, null, null);
        var report = Compare(kept, now);
        if (report.Changes.Count == 0)
            return new Seen(false, report, null);
        var file = Path.Combine(folder, $"{now.Mode}-{now.TakenAt.ToLocalTime().ToString("yyyy-MM-dd_HH-mm-ss", CultureInfo.InvariantCulture)}.txt");
        File.WriteAllText(file, report.Text());
        foreach (var old in new DirectoryInfo(folder).GetFiles($"{now.Mode}-*.txt").OrderByDescending(f => f.Name, StringComparer.Ordinal).Skip(ReportsKept))
            old.Delete();
        return new Seen(false, report, file);
    }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(DriftSnapshot))]
internal sealed partial class DriftJson : JsonSerializerContext;
