using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The details' Sources differ marks and lines (docs/QUESTVIEW.md §7.4; DESIGN.md, "Quest cards", *Sources differ*), from
// a corrections file the app applied or only marked. Every name is made up.
public class QuestSourcesTests
{
    private static ApiTask Quest(string id, string name, List<ApiTaskRequirement>? needs = null, List<string>? maps = null, int count = 6) =>
        new(id, name, null, "t-bosun", null, 5, false, false, null, null, null, false, needs,
            [new ApiObjective("o-" + id, "findItem", "Find the ledger", false, maps, null, null, count, null, ["i-ledger"], null, null, null, false)], null);

    // tarkov.dev names the quay's key for its objective.
    private static ApiTask Mill(string id)
    {
        var quest = Quest(id, "Mill Race");
        return quest with { Objectives = [.. quest.Objectives!.Select(o => o with { RequiredKeys = [["k-quay"]] })] };
    }

    private static GameData Data(string facts, string objectiveKeys = "")
    {
        var tasks = new[]
        {
            Quest("q1", "Cold Storage", maps: ["m-grey"], count: 6),
            Quest("q2", "Eight Quiet Signals"),
            Quest("q3", "Night Ferry"),
            Quest("q4", "Open Tide", needs: [new("q2", ["complete"])], maps: ["m-grey", "m-north"]),
            Mill("q5"),
        }.ToDictionary(t => t.Id);
        var file = "{\"format\":1,\"run\":1,\"facts\":[" + facts + "],\"objectiveKeys\":[" + objectiveKeys + "],\"quests\":[],\"retired\":[]}";
        var corrections = QuestCorrections.Apply(tasks, file, GameMode.Pve);
        return new GameData
        {
            Mode = GameMode.Pve,
            Language = "en",
            Maps = new Dictionary<string, ApiMap>
            {
                ["m-grey"] = new("m-grey", "Greyhaven", "greyhaven", "grey", null, null, 40, null, null, null, null, null),
                ["m-north"] = new("m-north", "Northpoint", "northpoint", "north", null, null, 40, null, null, null, null, null),
            },
            Tasks = corrections.Tasks,
            Traders = new Dictionary<string, ApiTrader> { ["t-bosun"] = new("t-bosun", "Bosun", null, null) },
            ItemNames = new Dictionary<string, string> { ["i-ledger"] = "Cold-store ledger", ["k-mill"] = "Mill key", ["k-spare"] = "Spare mill key", ["k-quay"] = "Quay key" },
            MapDefinitions = [],
            CheckedAt = DateTimeOffset.Now,
            QuestCorrections = corrections,
        };
    }

    [Fact]
    public void A_count_the_file_applied_shows_the_wikis_and_names_both()
    {
        var d = Assert.Single(QuestSources.Of(Data("""{"quest":"q1","objective":"o-q1","kind":"count","value":8,"by":"wiki"}"""), "q1"));
        Assert.Equal("o-q1", d.Objective);
        Assert.Equal("Sources differ · The wiki says 8", d.Mark);
        Assert.Equal("Wiki 8 · tarkov.dev 6 · showing the wiki's", d.Line);
    }

    [Fact]
    public void An_or_between_prerequisites_only_marked_shows_tarkov_devs()
    {
        var d = Assert.Single(QuestSources.Of(Data(
            """{"quest":"q4","kind":"unlockedBy","mark":true,"other":[["q2","completed"],["q3","completed"]],"by":"wiki"}"""), "q4"));
        Assert.Null(d.Objective);
        Assert.Equal("Sources differ · The wiki says Eight Quiet Signals or Night Ferry", d.Mark);
        Assert.Equal("Wiki: Eight Quiet Signals or Night Ferry · tarkov.dev: Eight Quiet Signals · showing tarkov.dev's", d.Line);
    }

    [Fact]
    public void Maps_name_what_the_source_not_shown_adds()
    {
        var d = Assert.Single(QuestSources.Of(Data("""{"quest":"q4","objective":"o-q4","kind":"maps","value":["m-grey"],"by":"wiki"}"""), "q4"));
        Assert.Equal("Sources differ · The wiki says Greyhaven", d.Mark);
        Assert.Equal("Wiki: Greyhaven · tarkov.dev: also Northpoint · showing the wiki's", d.Line);
    }

    [Fact]
    public void A_hand_over_only_the_wiki_has_gives_its_count_and_found_in_raid()
    {
        var d = Assert.Single(QuestSources.Of(Data(
            """{"quest":"q1","objective":"o-q1","kind":"handOverItem","mark":true,"other":{"items":["i-ledger"],"count":3,"foundInRaid":true},"by":"wiki"}"""), "q1"));
        Assert.Equal("Sources differ · The wiki says hand over ×3, found in raid", d.Mark);
        Assert.Equal("Wiki: hand over ×3, found in raid · tarkov.dev: no hand-over · showing tarkov.dev's", d.Line);
    }

    // One lock that either of two keys opens, and a second lock.
    [Fact]
    public void An_objectives_keys_are_named_lock_by_lock()
    {
        var d = Assert.Single(QuestSources.Of(Data("", """{"quest":"q5","objective":"o-q5","kind":"keys","value":[["k-mill","k-spare"],["k-quay"]],"was":[["k-quay"]],"by":"wiki"}"""), "q5"));
        Assert.Equal("o-q5", d.Objective);
        Assert.Equal("Sources differ · The wiki says Mill key or Spare mill key, Quay key", d.Mark);
        Assert.Equal("Wiki: Mill key or Spare mill key, Quay key · tarkov.dev: Quay key · showing the wiki's", d.Line);
    }

    [Fact]
    public void A_quest_without_a_difference_has_none()
    {
        var data = Data("""{"quest":"q1","objective":"o-q1","kind":"count","value":6,"by":"wiki"}""");
        Assert.Empty(QuestSources.Of(data, "q1"));
        Assert.Empty(QuestSources.Of(data, "q2"));
    }
}
