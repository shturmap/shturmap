using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>
/// Which key an objective needs, by its quest's wiki page (docs/QUESTVIEW.md §23; build ruling, 2026-12-22). tarkov.dev
/// lists a quest's keys and each objective's own; a key on the wrong objective leaves the quest's list of what to keep
/// while the player still needs it. A key the page names nowhere is no key of the objective; one the objective's own line
/// links is; what neither settles a review says (<see cref="QuestRunWikiRead"/>), and until then the key is open.
/// </summary>
internal static class QuestRunKeys
{
    public const string Kind = "keys";

    private static readonly Regex KeyName = new(@"\b(key|keycard)\b(?! (tool|ring|case|holder|encryption))", RegexOptions.IgnoreCase);
    private static readonly Regex Needs = new(@"\b(requir|unlock|need|locked|open)", RegexOptions.IgnoreCase);
    private static readonly Regex NeedsNone = new(@"\b(not|no|n't|without)\b[^.]{0,30}\b(requir|need|key)", RegexOptions.IgnoreCase);

    public static bool IsKey(string name) => KeyName.IsMatch(name);

    /// <summary>The keys a section says are needed to get somewhere: its items table's required ones, and those a sentence
    /// of its words links as required, by their page's title. A room's number linked to its key's page is a place's name.</summary>
    public static List<string> Needed(WikiSection section)
    {
        var table = WikiText.ItemTables(section.Body).Where(r => r.Requirement.StartsWith("Required", StringComparison.OrdinalIgnoreCase)).SelectMany(r => r.Items);
        var said = Regex.Split(WikiSections.Prose(section.Body), @"(?<=[.!?])\s+|\n").Where(s => Needs.IsMatch(s) && !NeedsNone.IsMatch(WikiText.StripMarkup(s))).SelectMany(WikiText.Links)
            .Where(l => IsKey(l.Shown));
        return table.Concat(said).Select(l => l.Target).Where(IsKey).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>The keys of a trader quest's objective, or null where tarkov.dev's stay: a review's; without the ones the
    /// page names nowhere, with the one its own line links.</summary>
    /// <param name="current">The objective's keys now: sets of which one key each opens the way.</param>
    /// <param name="wanted">The items the objective is about: a key it finds or stashes is not its way in.</param>
    /// <param name="items">Item id to name.</param>
    /// <param name="ids">Normalised name to item id.</param>
    public static List<List<string>>? For(WikiQuest quest, string objective, List<List<string>> current, IReadOnlyList<string> wanted, IReadOnlyDictionary<string, string> items,
        IReadOnlyDictionary<string, string> ids, QuestRunWikiRead read)
    {
        var sections = WikiSections.Parse(quest.Content);
        if (read.KeysOf(objective, QuestRunWikiRead.GuideHash(sections)) is { } given)
            return Same(given, current) ? null : given;
        var mine = quest.Objectives.FirstOrDefault(o => o["id"]!.GetValue<string>() == objective);
        if (mine is null)
            return null;
        var text = mine["text"]!.GetValue<string>();
        var named = WikiText.Links(quest.Content).SelectMany(l => new[] { l.Target, l.Shown }).Select(Catalogue.Norm).ToHashSet(StringComparer.Ordinal);
        // "Dorm room 214 key" is named by "dorm room 214", though the page links no such key.
        bool Named(string id) => items.GetValueOrDefault(id) is not { } name || named.Contains(Catalogue.Norm(name))
            || Says(name);
        bool Says(string key) => Catalogue.Norm(text).Contains(Catalogue.Norm(KeyName.Replace(key, "")).Trim(), StringComparison.Ordinal);
        var kept = current.Where(set => set.Any(Named)).ToList();
        if (mine["type"]!.GetValue<string>() is "visit" or "findQuestItem" or "plantItem" or "plantQuestItem" or "mark" or "useItem")
            foreach (var link in WikiText.ObjectiveLines(WikiText.Section(quest.Content, "Objectives") ?? "").SelectMany(l => l.Links.Where(k => l.Plain == text || Says(k.Target))))
                if (IsKey(link.Target) && !link.Shown.Equals(link.Target, StringComparison.OrdinalIgnoreCase) && ids.GetValueOrDefault(Catalogue.Norm(link.Target)) is { } id
                    && !wanted.Contains(id) && !kept.Any(set => set.Contains(id)))
                    kept.Add([id]);
        return Same(kept, current) ? null : kept;
    }

    private static bool Same(IEnumerable<List<string>> a, IEnumerable<List<string>> b) => QuestCorrections.Same(Json(a), Json(b));

    private static JsonArray Json(IEnumerable<List<string>> keys) => new([.. keys.Select(set => (JsonNode)new JsonArray([.. set.Select(k => (JsonNode)k)]))]);

    /// <summary>The corrections of the trader quests' objectives' keys, one mode each.</summary>
    public static List<JsonObject> Corrections(IEnumerable<WikiQuest> quests, IReadOnlyDictionary<string, IReadOnlyDictionary<string, ApiTask>> loaded,
        IReadOnlyDictionary<string, string> items, QuestRunWikiRead read)
    {
        var ids = Ids(items);
        var found = new List<JsonObject>();
        foreach (var quest in quests.Where(q => !q.Story))
            foreach (var (mode, tasks) in loaded.OrderBy(l => l.Key, StringComparer.Ordinal))
                foreach (var objective in tasks.GetValueOrDefault(quest.Id)?.Objectives ?? [])
                    if (For(quest, objective.Id, objective.RequiredKeys ?? [], [.. objective.Items ?? [], .. objective.QuestItem is { } q ? new[] { q } : []], items, ids, read) is { } keys)
                        found.Add(new JsonObject
                        {
                            ["quest"] = quest.Id, ["objective"] = objective.Id, ["kind"] = Kind, ["value"] = Json(keys), ["was"] = Json(objective.RequiredKeys ?? []),
                            ["by"] = "wiki", ["wiki"] = quest.Rev, ["modes"] = new JsonArray(mode),
                        });
        return found;
    }

    public static Dictionary<string, string> Ids(IReadOnlyDictionary<string, string> items) => items.OrderBy(i => i.Key, StringComparer.Ordinal)
        .GroupBy(i => Catalogue.Norm(i.Value), StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().Key, StringComparer.Ordinal);
}
