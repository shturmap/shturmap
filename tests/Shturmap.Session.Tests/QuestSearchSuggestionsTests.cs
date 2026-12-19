using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Session.Tests;

// The search's suggestions and what choosing one does (docs/QUESTVIEW.md §18): groups in their order with their limits,
// matching by every word and ranking a name that starts with the text first, then one whose words start with the
// text's, then the catalogue's order; an item chosen filters to the quests that need it and the unlocks of its offers;
// free text also searches raid briefs, Bring's keys and the corrections file's places, each match saying what matched.
// Every name and id is made up.
public class QuestSearchSuggestionsTests
{
    private const string Bosun = "t-bosun", Vera = "t-vera";
    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0);

    private static ApiObjective Objective(string id, string type, string text, string? map = null, string? item = null) =>
        new(id, type, text, false, map is null ? null : [map], null, null, 1, null, item is null ? null : [item], null, null, null, false);

    private static ApiTask Quest(string id, string name, string? trader, params ApiObjective[] objectives) =>
        new(id, name, null, trader, null, 1, false, false, null, null, null, false, null, [.. objectives], null);

    // Catalogue order q1 … q10. Dry Archive and Glass Archive name "Archive" as a word, Archives at Dawn starts with it,
    // Rearchived holds it inside a word. Cold Storage hands over the water pump; Dry Archive needs the cellar key brought
    // (its own key list); Night Shift's brief says "lighthouse"; Glass Archive's place is "the boathouse". The chapter
    // Long Road is a story quest the logs never showed. Market Day's sale lists the old radio among what the trader takes.
    private static GameData Data() => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = new Dictionary<string, ApiMap>
        {
            ["m-harbour"] = new("m-harbour", "Grey Harbour", "grey-harbour", "harbour", null, null, 40, null, null, null, null, null),
            ["m-shore"] = new("m-shore", "Shore Fields", "shore-fields", "shore", null, null, 40, null, null, null, null, null),
        },
        Tasks = new[]
        {
            Quest("q1", "Cold Storage", Bosun, Objective("o1", "giveItem", "Hand over the water pump", item: "i-pump")),
            Quest("q2", "Dry Archive", Bosun, Objective("o2", "visit", "Visit the cellar", map: "m-harbour")) with
                { NeededKeys = [new("m-harbour", ["i-key"])] },
            Quest("q3", "Glass Archive", Bosun, Objective("o3", "visit", "Look around", map: "m-shore")),
            Quest("q4", "Archives at Dawn", Vera, Objective("o4", "findItem", "Find the water pump", item: "i-pump")),
            Quest("q5", "Rearchived", Vera, Objective("o5", "visit", "Walk", map: "m-shore")),
            Quest("q6", "Night Shift", Vera, Objective("o6", "visit", "Stand watch", map: "m-harbour")),
            Quest("q7", "Paper Ground", Vera, Objective("o7", "plantItem", "Plant the AR-3 AP rounds", item: "i-ammo")),
            Quest("q8", "Long Road", null, Objective("o8", "visit", "Go")) with { Story = new ApiStory(null, []) },
            Quest("q9", "Shore Leave", Vera, Objective("o9", "visit", "Rest", map: "m-shore")),
            Quest("q10", "Market Day", Vera, Objective("o10", "sellItem", "Sell anything", item: "i-radio")),
        }.ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Bosun] = new(Bosun, "Bosun", null, null), [Vera] = new(Vera, "Vera", null, null) },
        ItemNames = new Dictionary<string, string>
        {
            ["i-pump"] = "Water pump", ["i-ammo"] = "AR-3 AP rounds", ["i-ammo2"] = "AR-3 HP rounds", ["i-key"] = "Cellar key", ["i-radio"] = "Old radio",
            ["c-ammo"] = "Rounds", ["c-tool"] = "Tools",
        },
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
        QuestCorrections = new QuestCorrections.Result(new Dictionary<string, ApiTask>(), [])
        {
            Briefs = [new RaidBrief("q6", "en", 1, 1, "Night Shift", "CC BY-NC-SA", [new RaidBriefLine("Climb the lighthouse at dusk.", "Guide", "Guide")])],
            Pictures = [new QuestPicture("q3", "o3", null, "Glass Archive", "File:Made up.png", new Uri("https://example.com/made-up"), "someone",
                "CC BY-NC-SA", "The boathouse")],
        },
    };

    // AR-3 AP rounds for sale at Vera from loyalty 3 after Night Shift; AR-3 HP rounds bartered at Bosun after Cold Storage.
    private static ItemSources Sources() => new()
    {
        Items = new Dictionary<string, ApiItem>
        {
            ["i-ammo"] = new("i-ammo", [], 1, 100, [new(Vera, 90, "RUB", 90, 3, "q6")], Categories: ["c-ammo"]),
            ["i-ammo2"] = new("i-ammo2", [], 1, 100, [], Categories: ["c-ammo"]),
            ["i-pump"] = new("i-pump", [], 1, 100, [], Categories: ["c-tool"]),
        },
        Barters = new List<ApiBarter> { new(Bosun, 2, "q1", [new("i-pump", 1)], new("i-ammo2", 60)) }.ToLookup(b => b.OfferedItem!.Item),
        Crafts = Array.Empty<ApiCraft>().ToLookup(c => ""),
        Stations = new Dictionary<string, string>(),
    };

    private static Dictionary<string, QuestStatus> States() => new()
    {
        ["q6"] = new("q6", QuestState.Active, ObservationSource.Log, Day),
    };

    private static IReadOnlyList<QuestSuggestion> Suggest(string text) => QuestSearchSuggestions.For(Data(), Sources(), States(), text);

    private static IEnumerable<string> Names(IReadOnlyList<QuestSuggestion> list, QuestSuggestionKind kind) =>
        list.Where(s => s.Kind == kind).Select(s => s.Name);

    [Fact]
    public void Groups_stand_in_their_order_and_search_all_text_comes_last()
    {
        var list = Suggest("ar");
        Assert.Equal(list.Select(s => s.Kind).Order(), list.Select(s => s.Kind));
        Assert.Equal(QuestSuggestionKind.Text, list[^1].Kind);
        Assert.Equal("Search all text for \"ar\"", list[^1].Name);
        Assert.Equal(["AR-3 AP rounds", "AR-3 HP rounds", "Cellar key", "Grey Harbour"], list.Where(s => s.Kind is QuestSuggestionKind.Item or QuestSuggestionKind.Map).Select(s => s.Name));
        // Nothing typed: only the text's row; spaces are nothing.
        Assert.Equal([QuestSuggestionKind.Text], Suggest("  ").Select(s => s.Kind));
    }

    [Fact]
    public void A_name_starting_with_the_text_comes_first_then_one_whose_words_start_with_it_then_the_catalogue_s_order()
    {
        Assert.Equal(["Archives at Dawn", "Dry Archive", "Glass Archive", "Rearchived"], Names(Suggest("archive"), QuestSuggestionKind.Quest));
        Assert.Equal(0, QuestSearchSuggestions.Rank("Shore Fields", "Shor"));
        Assert.Equal(1, QuestSearchSuggestions.Rank("Grey Harbour", "harb"));
        Assert.Equal(2, QuestSearchSuggestions.Rank("Rearchived", "archive"));
        Assert.Null(QuestSearchSuggestions.Rank("Rearchived", "archive dawn"));
    }

    [Fact]
    public void Every_word_of_the_text_must_be_in_the_name_in_any_order()
    {
        Assert.Equal(["AR-3 AP rounds"], Names(Suggest("rounds AP"), QuestSuggestionKind.Item));
        Assert.Equal(1, QuestSearchSuggestions.Rank("AR-3 AP rounds", "rounds AP"));
        Assert.Equal(["Shore Fields"], Names(Suggest("Shor"), QuestSuggestionKind.Map));
        Assert.Equal(["Shore Leave"], Names(Suggest("Shor"), QuestSuggestionKind.Quest));
    }

    [Fact]
    public void Each_kind_keeps_to_its_limit()
    {
        // Eight quests have an "e" in their names; only five show.
        var list = Suggest("e");
        Assert.Equal(QuestSearchSuggestions.MaxQuests, list.Count(s => s.Kind == QuestSuggestionKind.Quest));
        Assert.True(list.Count(s => s.Kind == QuestSuggestionKind.Item) <= QuestSearchSuggestions.MaxItems);
        Assert.True(list.Count(s => s.Kind == QuestSuggestionKind.Map) <= QuestSearchSuggestions.MaxMaps);
    }

    [Fact]
    public void Each_suggestion_carries_its_info()
    {
        var item = Assert.Single(Suggest("pump"), s => s.Kind == QuestSuggestionKind.Item);
        Assert.Equal(("i-pump", "Tools", "i-pump"), (item.Key, item.Info, item.PictureId));
        var map = Assert.Single(Suggest("harbour"), s => s.Kind == QuestSuggestionKind.Map);
        Assert.Equal("2 quests", map.Info);
        var night = Assert.Single(Suggest("night"), s => s.Kind == QuestSuggestionKind.Quest);
        Assert.Equal(("Vera · Active", Vera), (night.Info, night.TraderId));
        // A story quest: the book in the portrait's place, and the honest words.
        var road = Assert.Single(Suggest("long road"), s => s.Kind == QuestSuggestionKind.Quest);
        Assert.Equal((SessionTexts.QuestViewStoryHonest, (string?)null), (road.Info, road.TraderId));
        var trader = Assert.Single(Suggest("bos"), s => s.Kind == QuestSuggestionKind.Trader);
        Assert.Equal(("t-bosun", "3 quests"), (trader.Key, trader.Info));
    }

    [Fact]
    public void The_items_are_those_the_quests_name_bring_or_unlock()
    {
        // The cellar key only through Bring (the quest's key list), the HP rounds only as an unlock.
        Assert.Equal(["Cellar key"], Names(Suggest("cellar"), QuestSuggestionKind.Item));
        Assert.Equal(["AR-3 HP rounds"], Names(Suggest("HP"), QuestSuggestionKind.Item));
        // A category's name is no item, and neither is what a sale objective lists.
        Assert.Empty(Names(Suggest("tools"), QuestSuggestionKind.Item));
        Assert.Empty(Names(Suggest("radio"), QuestSuggestionKind.Item));
        Assert.Empty(QuestSearchSuggestions.Needing(Data(), "i-radio"));
    }

    [Fact]
    public void An_item_chosen_lists_the_quests_that_need_it_and_the_quests_that_unlock_it()
    {
        var pump = QuestList.Build(Data(), Sources(), States(), QuestFilter.None with { Item = "i-pump" });
        var need = Assert.Single(pump.Groups);
        Assert.Equal((QuestList.NeedGroup, "Need Water pump"), (need.Id, need.Head));
        Assert.Equal(["q1", "q4"], need.Rows.Select(r => r.QuestId));
        Assert.Empty(pump.Unlocks);

        // Ammunition: Paper Ground plants it, Night Shift unlocks its sale.
        var ammo = QuestList.Build(Data(), Sources(), States(), QuestFilter.None with { Item = "i-ammo" });
        Assert.Equal(["q7"], Assert.Single(ammo.Groups).Rows.Select(r => r.QuestId));
        var unlock = Assert.Single(ammo.Unlocks);
        Assert.Equal(("q6", "Unlock AR-3 AP rounds"), (unlock.QuestId, ammo.UnlockHead));

        // The key: the quest that brings it; the trader filter still applies.
        Assert.Equal(["q2"], Assert.Single(QuestList.Build(Data(), Sources(), States(), QuestFilter.None with { Item = "i-key" }).Groups).Rows.Select(r => r.QuestId));
        Assert.True(QuestList.Build(Data(), Sources(), States(), QuestFilter.None with { Item = "i-key", Trader = Vera }).Empty);
    }

    [Fact]
    public void A_link_to_a_quest_that_doesn_t_need_the_item_lifts_the_item()
    {
        var filter = QuestFilter.None with { Item = "i-pump" };
        Assert.Equal("i-pump", QuestList.Reveal(filter, "q4", Data(), Sources(), States()).Item);
        Assert.Null(QuestList.Reveal(filter, "q6", Data(), Sources(), States()).Item);
    }

    [Fact]
    public void Free_text_searches_briefs_bring_and_places_and_says_what_matched()
    {
        static IEnumerable<(string, string)> Matched(string text) =>
            QuestList.Build(Data(), Sources(), States(), QuestFilter.None with { Search = text }).Groups.SelectMany(g => g.Rows)
                .Select(r => (r.QuestId, r.Notes.LastOrDefault() ?? "")).Distinct();

        Assert.Equal([("q6", "Raid brief · Climb the lighthouse at dusk.")], Matched("lighthouse"));
        Assert.Equal([("q2", "Item · Cellar key")], Matched("key"));
        // The first field that holds a word the name doesn't: the objective before the item.
        Assert.Equal([("q2", "Objective · Visit the cellar")], Matched("cellar key"));
        Assert.Equal([("q3", "Objective · The boathouse")], Matched("boathouse"));
        Assert.Equal([("q6", "Map · Grey Harbour"), ("q2", "Map · Grey Harbour")], Matched("harbour"));
        Assert.Equal([("q6", "Unlock · AR-3 AP rounds")], Matched("AP rounds").Where(m => m.Item1 == "q6"));
        // A long field shows the matched word with its context, cut at words.
        Assert.Equal("…long and winding note about the lighthouse…",
            QuestList.Context("This is a very long and winding note about the lighthouse keeper and his boat.", "winding"));
        // A match in the name needs no line: the row's notes as without a search.
        var unsearched = QuestList.Build(Data(), Sources(), States(), QuestFilter.None).Groups.SelectMany(g => g.Rows).First(r => r.QuestId == "q3");
        var glass = Assert.Single(QuestList.Build(Data(), Sources(), States(), QuestFilter.None with { Search = "glass" }).Groups.SelectMany(g => g.Rows));
        Assert.Equal(unsearched.Notes, glass.Notes);
    }
}
