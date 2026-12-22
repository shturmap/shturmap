using Shturmap.Core;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// In a raid a quest's keys follow its map (docs/QUESTVIEW.md §8; build ruling, 2026-12-22). Made-up maps, keys and quests.
public class RaidKeysTests
{
    private static ApiMap Map(string id, string name, params string[] keys) =>
        new(id, name, id, id, null, null, 40, [], [], [.. keys.Select(k => new ApiLock("lock-" + id + k, "door", k, false, null))], [], []);

    private static ApiObjective Objective(string id, List<List<string>> keys, params string[] maps) =>
        new(id, "visit", id, false, [.. maps], null, null, 1, null, null, null, null, keys, false);

    private static readonly ApiObjective AnyRoom = Objective("any-room", [["dorm", "works", "bunker", "attic", "cellar"]], "harbour", "quarry", "mill");
    private static readonly ApiObjective FarDoor = Objective("far-door", [["dorm"]], "harbour");
    private static readonly ApiObjective Unknown = Objective("unknown", [["dorm", "odd"]], "harbour", "quarry");

    private static GameData Data(params ApiObjective[] objectives) => new()
    {
        Mode = GameMode.Pve, Language = "en",
        Maps = new[] { Map("harbour", "Harbour", "dorm"), Map("quarry", "Quarry", "bunker", "attic", "cellar"), Map("mill", "Old Mill", "works"), Map("lake", "Lake") }
            .ToDictionary(m => m.Id),
        Tasks = new Dictionary<string, ApiTask> { ["q1"] = new("q1", "q1", null, null, null, null, false, false, null, null, null, false, null, [.. objectives], null) },
        Traders = new Dictionary<string, ApiTrader>(), CheckedAt = DateTimeOffset.Now, MapDefinitions = [],
        ItemNames = new Dictionary<string, string>
        {
            ["dorm"] = "Dorm key", ["works"] = "Works key", ["bunker"] = "Bunker key", ["attic"] = "Attic key", ["cellar"] = "Cellar key", ["odd"] = "Odd key",
        },
    };

    private static string? Line(ApiObjective objective, string map, bool inRaid = true) => Data(objective) is var data
        ? Planning.Needs(data, data.Tasks["q1"], objective, new HashSet<string> { map }, true, inRaid: inRaid) : null;

    private static List<(string, string)> Keep(string map, params ApiObjective[] objectives)
    {
        var data = Data(objectives);
        var details = QuestList.Details(data, null,
            new Dictionary<string, QuestStatus> { ["q1"] = new("q1", QuestState.Active, ObservationSource.Log, new DateTime(2026, 1, 1)) }, "q1")!;
        return RaidDetails.Keep(details, data, new HashSet<string> { map }).Select(n => (n.Text, n.Where)).ToList();
    }

    [Fact]
    public void An_objectives_line_names_this_maps_keys_first_and_the_others_after_them()
    {
        Assert.Equal("Key: Bunker key or Attic key or Cellar key (other maps: Dorm key or Works key)", Line(AnyRoom, "quarry"));
        Assert.Equal("Key: Dorm key (other maps: Works key or Bunker key or Attic key or Cellar key)", Line(AnyRoom, "harbour"));
        // Out of a raid, and in one on a map none of them opens anything on, as the quest lists them.
        const string All = "Key: Dorm key or Works key or Bunker key or Attic key or Cellar key";
        Assert.Equal(All, Line(AnyRoom, "quarry", inRaid: false));
        Assert.Equal(All, Line(AnyRoom, "lake"));
    }

    [Fact]
    public void Keep_leads_with_this_maps_keys()
    {
        Assert.Equal([("Bunker key or 2 others", "key · on Quarry · other maps: Dorm key or Works key")], Keep("quarry", AnyRoom));
        Assert.Equal([("Dorm key or 4 others", "key · on Harbour, Old Mill, Quarry")], Keep("lake", AnyRoom));
        // A door on another map stands last, whole.
        Assert.Equal(["Bunker key or 2 others", "Dorm key"], Keep("quarry", FarDoor, AnyRoom).Select(k => k.Item1));
        Assert.Equal(["Dorm key", "Dorm key"], Keep("harbour", FarDoor, AnyRoom).Select(k => k.Item1));
    }

    // No lock of the data names it: it may be needed here, so it is never put with the other maps'.
    [Fact]
    public void A_key_whose_place_is_not_known_stays_with_this_maps()
    {
        Assert.Equal("Key: Dorm key or Odd key", Line(Unknown, "harbour"));
        Assert.Equal("Key: Odd key (other maps: Dorm key)", Line(Unknown, "quarry"));
        Assert.Equal([("Odd key", "key · on Quarry · other maps: Dorm key")], Keep("quarry", Unknown));
    }
}
