using Shturmap.Core;
using Shturmap.Core.Logs;
using Shturmap.Core.Maps;

namespace Shturmap.Data.TarkovDev;

/// <summary>A language whose texts couldn't be loaded, and why (<see cref="GameData.LanguageFailure"/>).</summary>
/// <param name="Language">tarkov.dev's code for the language asked for ("de").</param>
public sealed record LanguageFailure(string Language, LoadProblem Why);

/// <summary>Everything Shturmap knows about the game world for one mode and language.</summary>
public sealed class GameData
{
    public required GameMode Mode { get; init; }

    public required string Language { get; init; }

    /// <summary>The language asked for when tarkov.dev gave no texts in it and English came instead, or null.</summary>
    public string? MissingLanguage { get; init; }

    /// <summary>
    /// Set when the texts of the language asked for couldn't be loaded and English came instead: which language, and
    /// why (no connection, a timeout, a server error, with no saved copy). Unlike <see cref="MissingLanguage"/>,
    /// tarkov.dev may well have them: the session says so and asks again later.
    /// </summary>
    public LanguageFailure? LanguageFailure { get; init; }

    public required IReadOnlyDictionary<string, ApiMap> Maps { get; init; }

    public required IReadOnlyDictionary<string, ApiTask> Tasks { get; init; }

    public required IReadOnlyDictionary<string, ApiTrader> Traders { get; init; }

    /// <summary>Bosses and other AI types by id ("bossBoar" → "Kaban").</summary>
    public IReadOnlyDictionary<string, ApiMob> Mobs { get; init; } = new Dictionary<string, ApiMob>();

    /// <summary>Item and quest-item names by id, in the game's language.</summary>
    public IReadOnlyDictionary<string, string> ItemNames { get; init; } = new Dictionary<string, string>();

    public string ItemName(string id) => ItemNames.TryGetValue(id, out var name) ? name : DataTexts.ItemUnknown;

    /// <summary>Items' short names by id, as the game prints them on an item ("TGL MO", "314 marked").</summary>
    public IReadOnlyDictionary<string, string> ItemShortNames { get; init; } = new Dictionary<string, string>();

    /// <summary>An item's short name, else its full name.</summary>
    public string ItemShortName(string id) => ItemShortNames.TryGetValue(id, out var name) ? name : ItemName(id);

    /// <summary>
    /// Items' English names by id, when the data is in another language; empty when it is in English (then
    /// <see cref="ItemNames"/> are). What a picture of the English game names an item by (an operational hand-over's
    /// quoted "SSD drive") is matched against these, whatever the app's language (QA, 2026-10-19: a German app found
    /// none).
    /// </summary>
    public IReadOnlyDictionary<string, string> EnglishItemNames { get; init; } = new Dictionary<string, string>();

    /// <summary>Items' names as the English game writes them: <see cref="EnglishItemNames"/>, or the data's own when it
    /// is in English.</summary>
    public IReadOnlyDictionary<string, string> ItemNamesInEnglish =>
        EnglishItemNames.Count > 0 ? EnglishItemNames : ItemNames;

    /// <summary>Extracts' internal names by id ("Alpinist" for Cliff Descent), from before translation.</summary>
    public IReadOnlyDictionary<string, string> ExtractKeys { get; init; } = new Dictionary<string, string>();

    /// <summary>
    /// Extracts' and switches' English names by id, whatever the game's language. A rule that reads a name's words
    /// ("(Flare)", "(Co-op)", a switch named after its extract) reads these: other languages translate the words away
    /// or drop them (German has "Mira-Allee" for "Mira Ave (Flare)").
    /// </summary>
    public IReadOnlyDictionary<string, string> EnglishNames { get; init; } = new Dictionary<string, string>();

    /// <summary>An extract's or switch's English name: as recorded at load, else the name it carries (English data).</summary>
    public string EnglishName(string id, string? name) => EnglishNames.TryGetValue(id, out var english) ? english : name ?? "";

    /// <summary>
    /// Extracts' names by id in the game's own language, when the data is in another (the player chose another language
    /// for Shturmap, or the pseudo-language): the game's extract list in a screenshot names them so. Empty when the data
    /// is in the game's language, the game's is English, or its texts couldn't be had.
    /// </summary>
    public IReadOnlyDictionary<string, string> GameNames { get; init; } = new Dictionary<string, string>();

    /// <summary>tarkov.dev's code for the language of <see cref="GameNames"/> ("de"), or null when there are none.</summary>
    public string? GameNamesLanguage { get; init; }

    /// <summary>
    /// What the general rules for the defects in tarkov.dev's extracts did as the data loaded (<see cref="TarkovDev.ExtractRepairs"/>:
    /// a copy outside its map dropped, a variant's factions and extracts from its base map, a faction by hand), for the
    /// <c>bring</c> audit. Empty for data made by hand.
    /// </summary>
    public IReadOnlyList<ExtractRepairs.Done> ExtractRepairs { get; init; } = [];

    /// <summary>The local quest overlay and its per-entry outcomes, or null when no file was supplied.</summary>
    public QuestCorrections.Result? QuestCorrections { get; init; }

    /// <summary>The quest's raid brief in the language (a UI language's code), else its English one; null without one
    /// (docs/QUESTVIEW.md §9, §11).</summary>
    public Wiki.RaidBrief? RaidBrief(string quest, string language) =>
        Wiki.QuestWiki.BriefOf(QuestCorrections?.Briefs ?? [], quest, language);

    /// <summary>The wiki's pictures of the quest's objectives' places, a set per objective and place (docs/QUESTVIEW.md §10);
    /// before them, of where a story chapter starts (<see cref="Wiki.QuestWiki.Start"/>), on its first part and on the
    /// chapter itself.</summary>
    public IReadOnlyList<Wiki.QuestPictureSet> PictureSets(string quest)
    {
        var pictures = QuestCorrections?.Pictures ?? [];
        return Wiki.QuestWiki.SetsOf(Tasks.GetValueOrDefault(quest)?.Story?.Steps is { } steps
            ? pictures.Where(p => p.Objective == Wiki.QuestWiki.Start && steps.Contains(p.Quest)).Select(p => p with { Quest = quest }) : pictures, quest);
    }

    private Dictionary<string, string>? _extractsFrom;

    /// <summary>
    /// The maps whose extracts are their base map's, by normalizedName, to the base's (The Lab (Dark) → The Lab;
    /// <see cref="TarkovDev.ExtractRepairs"/>). The extracts keep their ids, so the hand-kept tables name them by the base.
    /// </summary>
    public IReadOnlyDictionary<string, string> ExtractsFrom => LazyInitializer.EnsureInitialized(ref _extractsFrom, () =>
        ExtractRepairs.Where(r => r is { Rule: global::Shturmap.Data.TarkovDev.ExtractRepairs.Rule.ExtractsFromBase, From: not null })
            .ToDictionary(r => r.Map, r => r.From!, StringComparer.OrdinalIgnoreCase));

    /// <summary>The map name the hand-kept tables (<see cref="SwitchExits"/>, <see cref="ExitFacts"/>) give a map's
    /// extracts under: its base map's where it took that map's extracts (<see cref="ExtractsFrom"/>), else its own.</summary>
    public string ExtractMapName(ApiMap map) => ExtractsFrom.GetValueOrDefault(map.NormalizedName) ?? map.NormalizedName;

    /// <summary>The fields tarkov.dev's extracts carried (with a value) as the data loaded, for <see cref="ExitFacts.Drift"/>:
    /// a new one may be a fact the table keeps by hand. Empty for data made by hand.</summary>
    public IReadOnlySet<string> ExtractFields { get; init; } = new HashSet<string>();

    /// <summary>Objectives' kill targets, exit statuses and set kill conditions by objective id, from before translation.</summary>
    public IReadOnlyDictionary<string, ObjectiveFacts> ObjectiveFacts { get; init; } = new Dictionary<string, ObjectiveFacts>();

    /// <summary>The one named boss among the infected: his id doesn't start "boss".</summary>
    public const string InfectedTagilla = "infectedTagilla";

    /// <summary>
    /// One of the infected crowd of the Halloween event ("infectedAssault", "infectedPmc", "infectedScreamer"...), which the
    /// data's bosses list carries by the dozen on the event's maps and at 88 % on Factory: to a player no boss and no squad
    /// with a place, so, like the AI PMCs, it has no name in a line and no spawn zone on the map (coordinator, 2026-10-31).
    /// Infected Tagilla is a boss.
    /// </summary>
    public static bool IsInfectedCrowd(string mob) => mob.StartsWith("infected", StringComparison.Ordinal) && mob != InfectedTagilla;

    /// <summary>Bosses that can spawn on a map, strongest chance first (AI PMC squads are left out).</summary>
    public IReadOnlyList<(string Name, double Chance)> BossesOn(string mapId) =>
        BossMobsOn(mapId).Select(b => (b.Name, b.Chance)).ToList();

    /// <summary>The same list with each boss's id in the data ("bossBoar"), which its markers' groups are made of:
    /// a boss's name in a line of text can then light its spawn zones on the map.</summary>
    public IReadOnlyList<(string Mob, string Name, double Chance)> BossMobsOn(string mapId) =>
        Maps.TryGetValue(mapId, out var map) && map.Bosses is { } bosses
            ? bosses.Where(b => b.Mob.StartsWith("boss", StringComparison.Ordinal) || b.Mob == InfectedTagilla)
                .GroupBy(b => b.Mob)
                .Select(g => (Mob: g.Key, Name: Mobs.TryGetValue(g.Key, out var mob) ? mob.Name : g.Key, Chance: g.Max(b => b.SpawnChance)))
                .OrderByDescending(b => b.Chance)
                .ToList()
            : [];

    public required IReadOnlyList<MapDefinition> MapDefinitions { get; init; }

    /// <summary>When the data was last confirmed current with tarkov.dev.</summary>
    public required DateTimeOffset CheckedAt { get; init; }

    /// <summary>True if tarkov.dev could not be reached and cached data is shown.</summary>
    public bool Offline { get; init; }

    public MapResolver CreateResolver() =>
        new(Maps.Values.Select(m => new MapIdentity(m.Id, m.NormalizedName, m.NameId, m.ScenePath, m.Name)));

    /// <summary>
    /// The artwork definition for a map. Variants without their own entry use their base map's
    /// ("ground-zero-tutorial" → "ground-zero").
    /// </summary>
    public MapDefinition? DefinitionFor(string normalizedName) => DefinitionFor(MapDefinitions, normalizedName);

    /// <summary>The same lookup in a list of definitions (the loader's, before the data is made).</summary>
    public static MapDefinition? DefinitionFor(IReadOnlyList<MapDefinition> definitions, string normalizedName) =>
        definitions.FirstOrDefault(d => d.Matches(normalizedName)) ??
        definitions.Where(d => normalizedName.StartsWith(d.Key + "-", StringComparison.OrdinalIgnoreCase))
            .MaxBy(d => d.Key.Length);

    public ApiMap? MapByNormalizedName(string normalizedName) =>
        Maps.Values.FirstOrDefault(m => string.Equals(m.NormalizedName, normalizedName, StringComparison.OrdinalIgnoreCase));

    /// <summary>Map ids drawn with the same artwork (e.g. Ground Zero and Ground Zero 21+).</summary>
    public IReadOnlySet<string> MapIdsSharing(string normalizedName)
    {
        var definition = DefinitionFor(normalizedName);
        return Maps.Values
            .Where(m => definition is null ? m.NormalizedName == normalizedName : definition.Matches(m.NormalizedName))
            .Select(m => m.Id)
            .ToHashSet();
    }

    public string TraderName(string? traderId) =>
        traderId is not null && Traders.TryGetValue(traderId, out var t) ? t.Name : "";

    private Dictionary<string, List<(string MapId, WorldPoint Position)>>? _spawns;

    /// <summary>Where an item can spawn as loose loot, per map (from the maps payload).</summary>
    public IReadOnlyList<(string MapId, WorldPoint Position)> SpawnsOf(string itemId)
    {
        var spawns = LazyInitializer.EnsureInitialized(ref _spawns, () =>
        {
            var index = new Dictionary<string, List<(string, WorldPoint)>>(StringComparer.Ordinal);
            foreach (var map in Maps.Values)
            {
                foreach (var spawn in map.LootLoose ?? [])
                {
                    if (spawn.Position is not { } p)
                        continue;
                    foreach (var item in spawn.Items ?? [])
                    {
                        if (!index.TryGetValue(item, out var list))
                            index[item] = list = [];
                        list.Add((map.Id, p.ToWorld()));
                    }
                }
            }
            return index;
        });
        return spawns.TryGetValue(itemId, out var found) ? found : [];
    }

    public static string Slug(GameMode mode) => mode switch
    {
        GameMode.Pve => "pve",
        GameMode.Seasonal => "pvp-season",
        _ => "regular",
    };
}
