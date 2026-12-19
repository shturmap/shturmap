using Shturmap.Core;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The search's suggestions over the real catalogue (docs/QUESTVIEW.md §18): typical searches put the sensible
// suggestion first, and choosing an ammunition item lists the quests that need it or unlock it. Skipped without the
// cache; nothing of the data is printed but the app's own words and the names searched for.
public partial class QuestDetailsRealDataTests
{
    private static async Task<ItemSources> CachedSources(GameMode mode)
    {
        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shturmap", "cache", "tarkov-dev");
        try
        {
            return await new GameDataLoader(new CachedHttp(new HttpClient(new Offline()), cache))
                .LoadSourcesAsync(mode, "en", TimeSpan.MaxValue, TestContext.Current.CancellationToken);
        }
        catch (HttpRequestException e)
        {
            Assert.Skip("The tarkov.dev item cache is incomplete: " + e.Message);
            throw;
        }
    }

    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public async Task On_the_real_data_typical_searches_suggest_the_sensible_first(GameMode mode)
    {
        var data = await CachedData(mode);
        var sources = await CachedSources(mode);
        var none = new Dictionary<string, QuestStatus>();
        QuestSuggestion First(string text, QuestSuggestionKind kind) =>
            QuestSearchSuggestions.For(data, sources, none, text).FirstOrDefault(s => s.Kind == kind)
            ?? throw new Xunit.Sdk.XunitException($"\"{text}\" suggests no {kind}");

        // An ammunition name: the round first (before its ammo packs), with its category; chosen, the quest that unlocks
        // it at a trader, and only its offers.
        var ammo = First("M80", QuestSuggestionKind.Item);
        Assert.Equal("7.62x51mm M80", ammo.Name);
        Assert.NotEqual("", ammo.Info);
        var chosen = QuestList.Build(data, sources, none, QuestFilter.None with { Item = ammo.Key });
        Assert.NotEmpty(chosen.Unlocks);
        Assert.All(chosen.Unlocks, u => Assert.Equal(ammo.Key, u.ItemId));
        // A sale objective's list (every item a trader takes) names no item: a round only sold stays out.
        Assert.DoesNotContain(QuestSearchSuggestions.For(data, sources, none, "M855A1"), s => s.Name == "5.56x45mm M855A1");

        // The start of a map's name: that map.
        Assert.Equal("Shoreline", First("Shor", QuestSuggestionKind.Map).Name);
        // A key by its words, in any order.
        Assert.Equal("Dorm room 314 marked key", First("314 marked", QuestSuggestionKind.Item).Name);
        // A trader by the start of the name, a quest by its name's start.
        Assert.Equal("Prapor", First("prap", QuestSuggestionKind.Trader).Name);
        Assert.StartsWith("Gunsmith - ", First("gunsm", QuestSuggestionKind.Quest).Name, StringComparison.Ordinal);
    }
}
