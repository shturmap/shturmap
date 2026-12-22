using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Shturmap.Cli.Wiki;

/// <summary>A prerequisite as tarkov.dev gives it: the quest and the states of it that will do ("complete",
/// "active", "failed").</summary>
internal sealed record TdRequirement(string QuestId, IReadOnlyList<string> Status)
{
    /// <summary>"started" where an active quest will do (it then does whether or not it is also completed),
    /// "completed" where only completion will, "failed" where only failure will.</summary>
    public string State => Status.Contains("active") ? "started" : Status.Contains("complete") ? "completed" : Status.Contains("failed") ? "failed" : string.Join("/", Status);
}

internal sealed record TdVariable(string VariableId, string Compare, int Value);

/// <summary>An objective; its English text (Description) only to check the record against itself.</summary>
internal sealed record TdObjective(string Id, string Type, bool Optional, IReadOnlyList<string> MapIds, IReadOnlyList<string> ItemIds, int? Count, bool? FoundInRaid,
    string? Description = null);

/// <summary>One quest's facts as tarkov.dev's task record gives them (pve_tasks.json, before translation), with its
/// English name, and a fingerprint of the record so a later run can tell that it changed.</summary>
internal sealed record TdQuest(
    string Id, string Name, string? WikiTitle, string? TraderId, int MinLevel, bool Kappa, bool Lightkeeper,
    IReadOnlyList<TdRequirement> Requires, int? TraderLevel, IReadOnlyList<TdVariable> Variables,
    IReadOnlyList<TdObjective> Objectives, IReadOnlyList<string> NeededKeys, string Fingerprint)
{
    public static TdQuest FromJson(JsonObject task, string name, IReadOnlyDictionary<string, string>? descriptions = null)
    {
        var id = task["id"]!.GetValue<string>();
        var trader = task["trader"]?.GetValue<string>();
        static IEnumerable<JsonObject> Objects(JsonNode? array) => (array as JsonArray ?? []).OfType<JsonObject>();
        static List<string> Strings(JsonNode? array) => (array as JsonArray ?? []).Select(s => s?.GetValue<string>()).OfType<string>().ToList();
        static int? Int(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? (int)d : null;
        return new TdQuest(
            id,
            name,
            WikiTitleOf(task["wikiLink"]?.GetValue<string>()),
            trader,
            Int(task["minPlayerLevel"]) ?? 0,
            task["kappaRequired"]?.GetValue<bool>() ?? false,
            task["lightkeeperRequired"]?.GetValue<bool>() ?? false,
            Objects(task["taskRequirements"]).Where(r => r["task"] is not null)
                .Select(r => new TdRequirement(r["task"]!.GetValue<string>(), Strings(r["status"]))).ToList(),
            Objects(task["traderRequirements"])
                .Where(r => r["trader"]?.GetValue<string>() == trader && r["requirementType"]?.GetValue<string>() == "level")
                .Select(r => Int(r["value"])).FirstOrDefault(),
            Objects(task["otherRequirements"]).Where(r => r["type"]?.GetValue<string>() == "globalVariable")
                .Select(r => new TdVariable(r["variableId"]?.GetValue<string>() ?? "", r["compareMethod"]?.GetValue<string>() ?? "", Int(r["value"]) ?? 0)).ToList(),
            Objects(task["objectives"]).Select(o => new TdObjective(
                o["id"]?.GetValue<string>() ?? "",
                o["type"]?.GetValue<string>() ?? "",
                o["optional"]?.GetValue<bool>() ?? false,
                Strings(o["maps"]),
                (o["questItem"] ?? o["item"]) is JsonValue qi ? [qi.GetValue<string>()] : Strings(o["items"]),
                Int(o["count"]),
                o["foundInRaid"] is JsonValue fir ? fir.GetValue<bool>() : null,
                descriptions?.GetValueOrDefault(o["id"]?.GetValue<string>() ?? ""))).ToList(),
            Objects(task["neededKeys"]).SelectMany(k => Strings(k["keys"])).Distinct().ToList(),
            FingerprintOf(task));
    }

    /// <summary>The first 16 hex digits of the SHA-256 of the record as tarkov.dev's file holds it.</summary>
    public static string FingerprintOf(JsonNode record) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(record.ToJsonString())))[..16];

    /// <summary>The page title in a wiki address (https://escapefromtarkov.fandom.com/wiki/The_Title).</summary>
    public static string? WikiTitleOf(string? link)
    {
        if (link is null)
            return null;
        var at = link.IndexOf("/wiki/", StringComparison.Ordinal);
        return at < 0 ? null : WikiText.Title(Uri.UnescapeDataString(link[(at + 6)..].Split('#', '?')[0]));
    }

    /// <summary>The objectives that hand something over: an item, a quest item, a weapon built to a specification.</summary>
    public static readonly IReadOnlySet<string> HandOverTypes = new HashSet<string> { "giveItem", "giveQuestItem", "buildWeapon" };
}

/// <summary>An item as tarkov.dev names it in English, its wiki page's title where it has one, and whether it is a key.</summary>
internal sealed record TdItem(string Id, string Name, string? ShortName, string? WikiTitle, bool IsKey);

/// <summary>What the comparison looks names up in: every quest (all traders, for prerequisites and the reverse of
/// "leads to"), items and maps, keyed by the wiki's titles and tarkov.dev's English names.</summary>
internal sealed class Catalogue
{
    public IReadOnlyDictionary<string, TdQuest> Quests { get; }
    public IReadOnlyDictionary<string, TdItem> Items { get; }
    /// <summary>Map id to the map's wiki title (Night Factory to Factory).</summary>
    public IReadOnlyDictionary<string, string> MapTitles { get; }
    public IReadOnlyDictionary<string, string> TraderNames { get; }

    private readonly Dictionary<string, string> _questByTitle = new(StringComparer.OrdinalIgnoreCase);
    private readonly ILookup<string, string> _itemsByKey;
    private readonly HashSet<string> _mapTitles;
    private readonly ILookup<string, string> _requiredBy;
    private readonly ILookup<string, string> _variants;

    private readonly IReadOnlyDictionary<string, string> _questItemNames;

    /// <param name="questItemNames">tarkov.dev's quest items by id, English names; only <see cref="ItemName"/> and
    /// <see cref="NamesQuestItem"/> read them.</param>
    public Catalogue(IEnumerable<TdQuest> quests, IEnumerable<TdItem> items, IReadOnlyDictionary<string, string> mapTitles,
        IReadOnlyDictionary<string, string>? traderNames = null, IReadOnlyDictionary<string, string>? questItemNames = null)
    {
        _questItemNames = questItemNames ?? new Dictionary<string, string>();
        Quests = quests.ToDictionary(q => q.Id);
        Items = items.ToDictionary(i => i.Id);
        MapTitles = mapTitles;
        TraderNames = traderNames ?? new Dictionary<string, string>();
        foreach (var q in Quests.Values)
        {
            if (q.WikiTitle is { } t)
                _questByTitle.TryAdd(t, q.Id);
            _questByTitle.TryAdd(q.Name, q.Id);
        }
        // An item's wiki title and English name first; its short name only where neither found one.
        _itemsByKey = Items.Values
            .SelectMany(i => new[] { i.WikiTitle, i.Name }.OfType<string>().Select(k => (Key: Norm(k), i.Id)))
            .Concat(Items.Values.Where(i => i.ShortName is not null).Select(i => (Key: "short:" + Norm(i.ShortName!), i.Id)))
            .Distinct()
            .ToLookup(k => k.Key, k => k.Id);
        _mapTitles = new HashSet<string>(mapTitles.Values, StringComparer.OrdinalIgnoreCase);
        _requiredBy = Quests.Values.SelectMany(q => q.Requires.Select(r => (r.QuestId, By: q.Id))).ToLookup(r => r.QuestId, r => r.By);
        _variants = Quests.Values.OrderBy(q => q.Id, StringComparer.Ordinal).ToLookup(PageOf, q => q.Id, StringComparer.OrdinalIgnoreCase);
    }

    // The wiki page a quest belongs to: its wikiLink's title, else its name.
    private static string PageOf(TdQuest q) => q.WikiTitle ?? q.Name;

    /// <summary>The quest of this wiki title; a title the wiki tells apart from another page with " (quest)" ("X (quest)")
    /// is also found by the bare name tarkov.dev gives it.</summary>
    public string? QuestByTitle(string title) =>
        _questByTitle.GetValueOrDefault(title)
        ?? (title.EndsWith(" (quest)", StringComparison.OrdinalIgnoreCase) ? _questByTitle.GetValueOrDefault(title[..^8]) : null);

    /// <summary>The quests tarkov.dev keeps apart that share one wiki page (one per faction, say), by id; just the quest
    /// itself where it has none. A quest unknown here is its own.</summary>
    public IReadOnlyList<string> Variants(string questId) =>
        Quests.TryGetValue(questId, out var q) ? _variants[PageOf(q)].ToList() : [questId];

    /// <summary>The first of a quest's variants: one key for the page all of them share.</summary>
    public string Canonical(string questId) => Variants(questId)[0];

    public string QuestName(string id) => Quests.TryGetValue(id, out var q) ? q.Name : id;

    public string ItemName(string id) => Items.TryGetValue(id, out var i) ? i.Name : _questItemNames.GetValueOrDefault(id, id);

    public bool IsMap(string title) => _mapTitles.Contains(title);

    /// <summary>The quests that name this one among their prerequisites.</summary>
    public IEnumerable<string> RequiredBy(string questId) => _requiredBy[questId];

    /// <summary>The items a wiki link target names: by wiki title or English name, else (unless shortNames is false)
    /// by short name.</summary>
    public IReadOnlyList<string> ResolveItem(string target, bool shortNames = true)
    {
        var key = Norm(target);
        var found = _itemsByKey[key].ToList();
        // A map's or a quest's title is no item's short name ("Factory" for the Factory emergency exit key).
        return found.Count > 0 || !shortNames || IsMap(target) || QuestByTitle(target) is not null ? found : _itemsByKey["short:" + key].ToList();
    }

    /// <summary>Whether a wiki link names one of these items: resolved to one of them, or, for a page title tarkov.dev
    /// spells otherwise ("PM pistol" for "Makarov PM 9x18PM pistol"), every word of the title in its name.</summary>
    public bool Names(string target, IReadOnlyCollection<string> itemIds)
    {
        if (ResolveItem(target).Any(itemIds.Contains))
            return true;
        // A page title the wiki tells apart by its quest ("Sealed letter (The Hermit)") names the item without it.
        if (Regex.Match(target, @"^(.+?) \([^()]+\)$") is { Success: true } bare && ResolveItem(bare.Groups[1].Value, shortNames: false).Any(itemIds.Contains))
            return true;
        var words = Words(target);
        return words.Count > 0 && itemIds.Any(id => Items.TryGetValue(id, out var item)
                                                     && (words.IsSubsetOf(Words(item.Name)) || item.ShortName is { } s && words.SetEquals(Words(s))));
    }

    /// <summary>Whether a wiki link names one of these quest items, by its whole name, without what the wiki adds in
    /// brackets to tell pages apart ("Test drive (2)").</summary>
    public bool NamesQuestItem(string target, IReadOnlyCollection<string> itemIds) =>
        itemIds.Any(id => _questItemNames.TryGetValue(id, out var name)
            && (Norm(name) == Norm(target) || Norm(name) == Norm(Regex.Replace(target, @" \([^()]+\)$", ""))));

    // "#" goes: tarkov.dev's "Military documents #1" is the wiki's "Military documents 1".
    public static string Norm(string s) => Regex.Replace(s.Replace('_', ' ').Replace("#", "").ToLowerInvariant(), @"\s+", " ").Trim();

    public static HashSet<string> Words(string s) =>
        Regex.Split(Norm(s), @"[\s(),;""]+").Where(w => w.Length > 0).ToHashSet();
}
