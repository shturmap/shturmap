using System.Globalization;
using System.Runtime.CompilerServices;
using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>The kinds of the search's suggestions, in the order their groups stand (docs/QUESTVIEW.md §18).</summary>
public enum QuestSuggestionKind
{
    Item,
    Map,
    Quest,
    Trader,

    /// <summary>"Search all text for …", always last.</summary>
    Text,
}

/// <summary>
/// One suggestion under the search field (docs/QUESTVIEW.md §18).
/// </summary>
/// <param name="Key">An item's, a quest's or a trader's id, a map's key (<see cref="QuestMapChoice.Key"/>), or the text.</param>
/// <param name="Info">An item's category in the data's language; a map's or a trader's quest count; a quest's
/// "{trader} · {state}" or the honest words; empty for the text's row.</param>
public sealed record QuestSuggestion(QuestSuggestionKind Kind, string Key, string Name, string Info)
{
    /// <summary>An item's picture (a gun's default preset).</summary>
    public string? PictureId { get; init; }

    /// <summary>A quest's or a trader's trader, for the portrait letter; null for a story quest, which shows the book.</summary>
    public string? TraderId { get; init; }
}

/// <summary>What a quest's search looks in (§4, §18), field by field, in the order the match line names them.</summary>
public enum QuestSearchField
{
    /// <summary>Its name, trader and Story word: a match there needs no line.</summary>
    Name,
    Objective,
    Brief,
    Item,
    Map,
    Unlock,
}

/// <summary>
/// The search's suggestions and the item filter (docs/QUESTVIEW.md §18): items the quests name, maps, quests and traders
/// whose names hold every word of the text, ranked, and the quests that need an item.
/// </summary>
public static class QuestSearchSuggestions
{
    /// <summary>At most this many of each kind (§18).</summary>
    public const int MaxItems = 5, MaxMaps = 3, MaxQuests = 5, MaxTraders = 3;

    /// <summary>
    /// The suggestions for <paramref name="text"/>, grouped by kind in §18's order, each group ranked (<see cref="Rank"/>),
    /// with "Search all text" last; none but that row for an empty text.
    /// </summary>
    public static IReadOnlyList<QuestSuggestion> For(GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests, string text)
    {
        var query = text.Trim();
        var list = new List<QuestSuggestion>();
        if (query.Length > 0)
        {
            var index = Index.Of(data, sources);
            list.AddRange(Best(index.Items, id => data.ItemName(id), query, MaxItems, shorterFirst: true, id =>
                new QuestSuggestion(QuestSuggestionKind.Item, id, data.ItemName(id), Category(data, sources, id)) { PictureId = ItemSources.PictureOf(sources, id) }));
            var facts = QuestFacts.Of(data);
            list.AddRange(Best(facts.Maps, m => m.Name, query, MaxMaps, shorterFirst: false, m => new QuestSuggestion(QuestSuggestionKind.Map, m.Key, m.Name,
                SessionTexts.QuestSuggestQuests(count: data.Tasks.Values.Count(t => QuestList.OnMap(t, m.Ids) > 0)))));
            list.AddRange(Best(data.Tasks.Values, t => QuestList.Label(data, t), query, MaxQuests, shorterFirst: false, t => QuestRowOf(data, quests, t)));
            var traders = data.Tasks.Values.Where(t => t.Story is null && t.Trader is not null).GroupBy(t => t.Trader!).ToDictionary(g => g.Key, g => g.Count(), StringComparer.Ordinal);
            list.AddRange(Best(data.Traders.Keys.Where(traders.ContainsKey), id => data.TraderName(id), query, MaxTraders, shorterFirst: false, id =>
                new QuestSuggestion(QuestSuggestionKind.Trader, id, data.TraderName(id), SessionTexts.QuestSuggestQuests(count: traders[id])) { TraderId = id }));
        }
        list.Add(new QuestSuggestion(QuestSuggestionKind.Text, query, SessionTexts.QuestSuggestAllText(text: query), ""));
        return list;
    }

    /// <summary>
    /// How well a name matches the text, or null where it doesn't (§18, build ruling): every word of the text somewhere
    /// in the name, ignoring case. 0: the name starts with the text; 1: each word starts a word of the name; 2: elsewhere.
    /// Ties keep the catalogue's order; among items the shorter name comes first (the round before its ammo packs).
    /// </summary>
    public static int? Rank(string name, string text)
    {
        var compare = UiLanguage.Culture.CompareInfo;
        var pieces = QuestList.Pieces(text);
        if (pieces.Count == 0 || !pieces.All(p => compare.IndexOf(name, p, CompareOptions.IgnoreCase) >= 0))
            return null;
        if (compare.IsPrefix(name, text.Trim(), CompareOptions.IgnoreCase))
            return 0;
        var words = name.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
        return pieces.All(p => words.Any(w => compare.IsPrefix(w, p, CompareOptions.IgnoreCase))) ? 1 : 2;
    }

    /// <summary>The quests that need an item (§18, *Choosing*): an objective hands it over, finds it, places it or uses
    /// it, or the quest's Bring names it (keys, gear, weapons); a sale objective's list of what the trader takes names
    /// none.</summary>
    public static IReadOnlySet<string> Needing(GameData data, string itemId) =>
        Index.Of(data, null).Needs.TryGetValue(itemId, out var quests) ? quests : new HashSet<string>(StringComparer.Ordinal);

    /// <summary>A quest's search fields (§4, §18) in the language in use: name, objectives with the pictures' captions (the
    /// corrections file's places), the raid brief in the language shown, objective and Bring items, maps; the unlocks are
    /// the caller's, by sources.</summary>
    internal static IReadOnlyList<(QuestSearchField Field, string Text)> Fields(GameData data, ApiTask task) =>
        Index.Of(data, null).Fields.GetValueOrDefault(task.Id) ?? [];

    private static IEnumerable<QuestSuggestion> Best<T>(IEnumerable<T> candidates, Func<T, string> name, string query, int max, bool shorterFirst,
        Func<T, QuestSuggestion> make) =>
        candidates.Select((c, i) => (c, i, rank: Rank(name(c), query))).Where(x => x.rank is not null)
            .OrderBy(x => x.rank).ThenBy(x => shorterFirst ? name(x.c).Length : 0).ThenBy(x => x.i).Take(max).Select(x => make(x.c));

    private static QuestSuggestion QuestRowOf(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task)
    {
        var mark = QuestList.Mark(data, quests, task);
        var trader = task.Story is not null ? SessionTexts.QuestViewStory : data.TraderName(task.Trader);
        var info = mark == QuestMark.Story ? QuestList.StateWord(mark) : $"{trader} · {QuestList.StateWord(mark)}";
        return new QuestSuggestion(QuestSuggestionKind.Quest, task.Id, QuestList.Label(data, task), info) { TraderId = task.Story is null ? task.Trader : null };
    }

    // The item's most specific category, named as the data names items; empty where the item file doesn't know it (a
    // quest item).
    private static string Category(GameData data, ItemSources? sources, string itemId) =>
        sources?.Items.GetValueOrDefault(itemId)?.Categories is [var category, ..] && data.ItemNames.TryGetValue(category, out var name) ? name : "";

    /// <summary>A catalogue's search index: what each quest's search looks in, the items the quests name in catalogue
    /// order and the quests that need each. Made once per catalogue, language and item file.</summary>
    private sealed class Index
    {
        private static readonly ConditionalWeakTable<GameData, Index> Cache = new();

        public required string Language { get; init; }

        public ItemSources? Sources { get; init; }

        public required IReadOnlyDictionary<string, IReadOnlyList<(QuestSearchField, string)>> Fields { get; init; }

        public required IReadOnlyDictionary<string, HashSet<string>> Needs { get; init; }

        public required IReadOnlyList<string> Items { get; init; }

        // Sources null asks for what doesn't depend on them: any index of the language serves.
        public static Index Of(GameData data, ItemSources? sources)
        {
            if (Cache.TryGetValue(data, out var index) && index.Language == UiLanguage.Code && (sources is null || ReferenceEquals(index.Sources, sources)))
                return index;
            index = Make(data, sources ?? index?.Sources);
            Cache.AddOrUpdate(data, index);
            return index;
        }

        private static Index Make(GameData data, ItemSources? sources)
        {
            var fields = new Dictionary<string, IReadOnlyList<(QuestSearchField, string)>>(StringComparer.Ordinal);
            var needs = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
            var items = new List<string>();
            var listed = new HashSet<string>(StringComparer.Ordinal);
            void Need(string item, string quest)
            {
                if (!data.ItemNames.ContainsKey(item))
                    return;
                if (listed.Add(item))
                    items.Add(item);
                if (!needs.TryGetValue(item, out var set))
                    needs[item] = set = new HashSet<string>(StringComparer.Ordinal);
                set.Add(quest);
            }
            foreach (var task in data.Tasks.Values)
            {
                var list = new List<(QuestSearchField, string)> { (QuestSearchField.Name, task.Name), (QuestSearchField.Name, data.TraderName(task.Trader)) };
                // A story step by the name it shows, "{chapter} · part {number}", and a story quest by the Story word.
                if (task.Story is not null)
                    list.AddRange([(QuestSearchField.Name, QuestList.Label(data, task)), (QuestSearchField.Name, SessionTexts.QuestViewStory)]);
                // A part of a chapter with endings by the name the list gives it (§21).
                if (task.Story?.Chapter is { } chapter && data.QuestCorrections?.StoryEndings.FirstOrDefault(e => e.Chapter == chapter)?.Words is { } words)
                    list.AddRange(new[] { words.Titles.GetValueOrDefault(task.Id), words.Forks.Values.FirstOrDefault(f => f.Part == task.Id)?.Question }
                        .OfType<string>().Select(t => (QuestSearchField.Name, t)));
                var maps = new List<string>();
                if (task.Map is { } map)
                    maps.Add(map);
                var itemIds = new List<string>();
                foreach (var o in task.Objectives ?? [])
                {
                    if (o.Description is { Length: > 0 } text)
                        list.Add((QuestSearchField.Objective, text));
                    maps.AddRange(QuestCards.MapIds(o));
                    // A sale's list is every item the trader takes (thousands): no item of it is needed.
                    if (o.Type != "sellItem")
                        itemIds.AddRange((o.Items ?? []).Concat(o.UseAny ?? []).Concat(new[] { o.QuestItem, o.MarkerItem }.OfType<string>()));
                }
                // The places the corrections file names, as its pictures' captions.
                list.AddRange(data.PictureSets(task.Id).SelectMany(s => s.Pictures).Select(p => p.Caption).OfType<string>().Distinct()
                    .Select(c => (QuestSearchField.Objective, c)));
                if (data.RaidBrief(task.Id, UiLanguage.Code) is { } brief)
                    list.AddRange(brief.Lines.Select(l => (QuestSearchField.Brief, l.Text)));
                // Bring's keys, gear, weapons and what is planted or left at an exit.
                foreach (var plan in Planning.ToPlan(task, data).Objectives)
                {
                    itemIds.AddRange(plan.Keys.SelectMany(k => k));
                    itemIds.AddRange(plan.Bring.Select(b => b.ItemId));
                    itemIds.AddRange((plan.Wear ?? []).SelectMany(w => w));
                    itemIds.AddRange(plan.Weapons ?? []);
                    itemIds.AddRange((plan.Mods ?? []).SelectMany(m => m));
                    itemIds.AddRange((plan.ExitItems ?? []).Select(e => e.ItemId));
                }
                itemIds.AddRange((task.NeededKeys ?? []).SelectMany(k => k.Keys ?? []));
                foreach (var item in itemIds.Distinct(StringComparer.Ordinal))
                {
                    Need(item, task.Id);
                    if (data.ItemNames.TryGetValue(item, out var name))
                        list.Add((QuestSearchField.Item, name));
                }
                list.AddRange(QuestCards.MapNameList(data, maps).Select(m => (QuestSearchField.Map, m)));
                fields[task.Id] = list;
            }
            // Then what the quests unlock, in the catalogue's order of offers.
            foreach (var unlock in QuestList.Unlocks(data, sources))
                if (listed.Add(unlock.ItemId))
                    items.Add(unlock.ItemId);
            return new Index { Language = UiLanguage.Code, Sources = sources, Fields = fields, Needs = needs, Items = items };
        }
    }
}
