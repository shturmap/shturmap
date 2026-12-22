using System.Text.Json.Nodes;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>
/// A quest fact the wiki and tarkov.dev give different values for, as the details say it (docs/QUESTVIEW.md §7.4;
/// DESIGN.md, "Quest cards", *Sources differ*; owner, 2026-12-18): its mark, which names the wiki's value, and its line,
/// which says both values and which one is shown.
/// </summary>
/// <param name="Objective">The objective whose block it closes; null for a fact of the quest (a prerequisite, its level,
/// its keys), whose mark closes Needs.</param>
public sealed record SourcesDifference(string? Objective, string Kind, string Mark, string Line);

/// <summary>The differences the corrections file names for a quest, worded from the data in its language.</summary>
public static class QuestSources
{
    /// <summary>Every difference of the quest the file applied (the wiki's value shown) or only marked (tarkov.dev's
    /// shown, the app's data can't hold the wiki's); none where the file has none, or the sources agree.</summary>
    public static IReadOnlyList<SourcesDifference> Of(GameData data, string quest)
    {
        if (data.QuestCorrections is not { } corrections || !data.Tasks.TryGetValue(quest, out var task))
            return [];
        var list = new List<SourcesDifference>();
        foreach (var done in corrections.Done)
        {
            var entry = done.Entry;
            if (entry["quest"]?.GetValue<string>() != quest || entry["kind"]?.GetValue<string>() is not { } kind)
                continue;
            var objective = entry["objective"]?.GetValue<string>();
            bool wikiShown;
            JsonNode? wiki, tarkovDev;
            if (done.Status == "applied" && done.SourcesDiffer)
                (wikiShown, wiki, tarkovDev) = (true, entry["value"], done.Other);
            else if (done.Status == "mark only")
                (wikiShown, wiki, tarkovDev) = (false, done.Other ?? entry["other"], QuestCorrections.ValueOf(task, kind, objective));
            else
                continue;
            var alternatives = kind == "unlockedBy" && !wikiShown;
            var number = kind is "count" or "minLevel";
            var wikiWords = Value(data, kind, wiki, alternatives);
            // A hand-over only the wiki has: tarkov.dev's data has none, whatever the find's items.
            var tarkovWords = kind == "handOverItem" ? SessionTexts.SourcesDifferNoHandover : Value(data, kind, tarkovDev, alternatives: false);
            if (kind == "maps")
                (wikiWords, tarkovWords) = wikiShown ? (wikiWords, Also(data, tarkovDev, wiki) ?? tarkovWords) : (Also(data, wiki, tarkovDev) ?? wikiWords, tarkovWords);
            var line = (number, wikiShown) switch
            {
                (true, true) => SessionTexts.SourcesDifferNumberWiki(wiki: wikiWords, tarkovDev: tarkovWords),
                (true, false) => SessionTexts.SourcesDifferNumberTarkovDev(wiki: wikiWords, tarkovDev: tarkovWords),
                (false, true) => SessionTexts.SourcesDifferWordsWiki(wiki: wikiWords, tarkovDev: tarkovWords),
                _ => SessionTexts.SourcesDifferWordsTarkovDev(wiki: wikiWords, tarkovDev: tarkovWords),
            };
            var markValue = kind == "maps" ? Value(data, kind, wiki, alternatives) : wikiWords;
            list.Add(new SourcesDifference(objective, kind, SessionTexts.SourcesDifferMark(value: markValue), line));
        }
        return list;
    }

    // A value in the words the facts are shown in: a number, quests, maps or items by their names in the data's language,
    // a hand-over by its count and found in raid, found in raid as yes or no; an empty list as "none".
    private static string Value(GameData data, string kind, JsonNode? value, bool alternatives)
    {
        var none = kind == "handOverItem" ? SessionTexts.SourcesDifferNoHandover : SessionTexts.SourcesDifferNone;
        switch (kind)
        {
            case "count" or "minLevel":
                return value is JsonValue v && v.TryGetValue<int>(out var n) ? n.ToString("N0", Shturmap.Core.UiLanguage.Culture) : none;
            case "foundInRaid":
                return value is JsonValue b && b.TryGetValue<bool>(out var fir) ? fir ? SessionTexts.SourcesDifferFoundInRaid : SessionTexts.SourcesDifferNotFoundInRaid : none;
            case "handOverItem":
                if (value is not JsonObject handOver)
                    return value is JsonArray { Count: > 0 } items ? Join(items.Select(i => data.ItemName(i!.GetValue<string>()))) : none;
                var count = handOver["count"]?.GetValue<int>() ?? 1;
                return handOver["foundInRaid"]?.GetValue<bool>() == true
                    ? SessionTexts.SourcesDifferHandoverFoundInRaid(count: count)
                    : SessionTexts.SourcesDifferHandover(count: count);
            case "unlockedBy":
                var quests = (value as JsonArray ?? []).Select(p => p is JsonArray { Count: > 0 } pair ? pair[0]!.GetValue<string>() : null).OfType<string>()
                    .Distinct().Select(q => QuestList.Named(data, q)).ToList();
                return quests.Count == 0 ? none : alternatives ? string.Join(SessionTexts.QuestViewOr, quests) : Join(quests);
            case "maps":
                var maps = Ids(value).Select(m => data.Maps.GetValueOrDefault(m)?.Name ?? m).Distinct().ToList();
                return maps.Count == 0 ? none : Join(maps);
            case "keys":
                // A key per lock; one lock may take any of several.
                var locks = (value as JsonArray ?? []).Select(l => string.Join(SessionTexts.QuestViewOr, Ids(l).Select(data.ItemName))).Where(l => l.Length > 0).ToList();
                return locks.Count == 0 ? none : Join(locks);
            default:
                var names = Ids(value).Select(data.ItemName).ToList();
                return names.Count == 0 ? none : Join(names);
        }
    }

    // Maps compare by what one source adds: the source not shown is "also {maps}" where its list holds the shown one and
    // more (DESIGN.md, "Quest cards", *Sources differ*, *Maps*); null otherwise.
    private static string? Also(GameData data, JsonNode? other, JsonNode? shown)
    {
        var mine = Ids(other).ToHashSet(StringComparer.Ordinal);
        var theirs = Ids(shown).ToHashSet(StringComparer.Ordinal);
        if (theirs.Count == 0 || !theirs.IsSubsetOf(mine) || mine.Count == theirs.Count)
            return null;
        return SessionTexts.SourcesDifferAlso(maps: Join(mine.Except(theirs).Select(m => data.Maps.GetValueOrDefault(m)?.Name ?? m)));
    }

    private static IEnumerable<string> Ids(JsonNode? value) => (value as JsonArray ?? []).Select(v => v?.GetValue<string>()).OfType<string>();

    private static string Join(IEnumerable<string> names) => string.Join(SessionTexts.QuestViewListSeparator, names);
}
