using Shturmap.Core.Logs;
using Shturmap.Core.Maps;
using Shturmap.Core.Planning;
using Shturmap.Core.Raid;
using Shturmap.Core.Screenshots;
using Shturmap.Data.TarkovDev;
using Shturmap.Map;

namespace Shturmap.Session.Tests;

// Battlestate's Halloween maps as variants of the map they dress (owner, 2026-10-31: "Add the infected maps as well"): a
// raid there has its own name, length and exits on its base's artwork, and counts under its base in Plan, as Night Factory
// does. Made-up maps, log lines and quests; the rows' ids are the app's own table's.
public class EventMapTests
{
    private const string Kill = "aaaaaaaaaaaaaaaaaaaaaa51", FactoryOnly = "o-factory", InfectedOnly = "o-infected", NightOnly = "o-night";

    private static ApiExtract Exit(string id, string name, string faction, double x, List<string>? switches = null) =>
        new(id, name, faction, new ApiPosition(x, 0, 0), null, null, null, switches);

    private static ApiObjective Shoot(string id, params string[] maps) =>
        new(id, "shoot", "Eliminate 5 Scavs", false, [.. maps], null, null, 5, null, null, null, null, null, false);

    private static GameData Data(GameMode mode)
    {
        string Id(string map, string key) => ExitFacts.EventExits.Single(r => r.Map == map && r.Key == key).ExtractId;
        string gate0 = Id("infected-factory", "Gate 0"), gate3 = Id("infected-factory", "Gate 3");
        string parking = Id("infected-lab", "lab_Parking_Gate"), conduit = Id("infected-lab", "lab_Under_Storage_Collector");
        var keys = new Dictionary<string, string>
        {
            [gate0] = "Gate 0", [gate3] = "Gate 3", ["med"] = "Gate m", [parking] = "lab_Parking_Gate", [conduit] = "lab_Under_Storage_Collector", ["vent"] = "lab_Vent",
        };
        // Every extract of The Lab lists the same three buttons in the data, which tell none of them apart.
        List<string> buttons = ["button-1", "button-2", "button-3"];
        var maps = new[]
        {
            new ApiMap("m-factory", "Factory", "factory", "factory4_day", "maps/factory_day_preset.bundle", null, 25,
                [Exit(gate0, "Gate 0", "pmc", 10), Exit(gate3, "Gate 3", "scav", 20), Exit(gate3, "Gate 3", "pmc", 21), Exit("med", "Med Tent Gate", "pmc", 30)], [], [], [], []),
            new ApiMap("m-night", "Night Factory", "night-factory", "factory4_night", "maps/factory_night_preset.bundle", null, 25, [], [], [], [], []),
            new ApiMap("m-infected-factory", "Infected Factory", "infected-factory", "factory_event", "maps/factory_event_preset.bundle", null, 20, [], [], [], [],
                [new ApiBoss("infectedAssault", 1), new ApiBoss("infectedPmc", 1), new ApiBoss("infectedTagilla", 0.75)]),
            new ApiMap("m-lab", "The Lab", "the-lab", "laboratory", "maps/laboratory_preset.bundle", null, 35,
                [Exit(parking, "Parking Gate", "pmc", 10, buttons), Exit(conduit, "Sewage Conduit", "pmc", 20, buttons), Exit("vent", "Ventilation Shaft", "pmc", 30, buttons)], [], [], [], [],
                Switches: [new ApiSwitch("button-1", "Button", new ApiPosition(1, 0, 1))]),
            new ApiMap("m-infected-lab", "Infected Lab", "infected-lab", "laboratory_event", "maps/laboratory_event_preset.bundle", null, 30, [], [], [], [], []),
        }.ToDictionary(m => m.Id);
        MapDefinition Art(string key, params string[] alt) => new() { Key = key, AltKeys = alt, Transform = [1, 0, 1, 0], Bounds = new WorldBox(-500, -500, 500, 500) };
        var definitions = EventMaps.Supplement([Art("factory", "night-factory"), Art("the-lab")]);
        var (repaired, done) = ExtractRepairs.Apply(maps, keys, definitions);
        var quest = new ApiTask(Kill, "Kills", null, null, null, null, false, false, null, null, null, false, null,
            [Shoot(FactoryOnly, "m-factory"), Shoot(InfectedOnly, "m-infected-factory"), Shoot(NightOnly, "m-night")], null);
        return new GameData
        {
            Mode = mode,
            Language = "en",
            Maps = repaired,
            Tasks = new Dictionary<string, ApiTask> { [quest.Id] = quest },
            Traders = new Dictionary<string, ApiTrader>(),
            Mobs = new Dictionary<string, ApiMob> { ["infectedAssault"] = new("infectedAssault", "Infected"), ["infectedPmc"] = new("infectedPmc", "Infected"), ["infectedTagilla"] = new("infectedTagilla", "Infected Tagilla") },
            ExtractKeys = keys,
            ExtractRepairs = done,
            MapDefinitions = definitions,
            CheckedAt = DateTimeOffset.Now,
        };
    }

    private static ApiExtract On(GameData data, string map, string name) => data.Maps[map].Extracts!.First(e => e.Name == name);

    // ---- Plan ----

    [Fact]
    public void Plan_has_one_entry_for_a_map_and_its_event_map_under_the_bases_name_and_length()
    {
        var maps = Planning.Maps(Data(GameMode.Pve));
        Assert.Equal(["Factory", "The Lab"], maps.Select(m => m.Name));
        Assert.Equal(new HashSet<string> { "m-factory", "m-night", "m-infected-factory" }, maps[0].MapIds);
        Assert.Equal(new HashSet<string> { "m-lab", "m-infected-lab" }, maps[1].MapIds);
        Assert.Equal([25, 35], maps.Select(m => m.RaidMinutes));
    }

    // Night Factory's way: a variant counts under its base, both ways. So an objective that lists Factory alone is on
    // the event map's rail, as it is on Night Factory's, and one that lists the event map alone is in Factory's row.
    [Fact]
    public void An_objective_of_one_map_counts_on_all_drawn_with_its_artwork_on_the_event_map_as_on_night_factory()
    {
        var data = Data(GameMode.Pve);
        var factory = Planning.Maps(data)[0];
        var plan = Planning.ToPlan(data.Tasks[Kill], data);
        Assert.All(plan.Objectives, o => Assert.True(RaidPlanner.IsDoable(o, factory), o.Id));
        IReadOnlyList<string> Rail(string map) => MapContentBuilder.Build(data, map, [Kill], new HashSet<string>()).Objectives.Select(o => o.Objective.Id).ToList();
        Assert.Equal([FactoryOnly, InfectedOnly, NightOnly], Rail("m-night"));
        Assert.Equal(Rail("m-night"), Rail("m-infected-factory"));
        Assert.Equal(Rail("m-night"), Rail("m-factory"));
        // Not on another map.
        Assert.Empty(Rail("m-infected-lab"));
    }

    // ---- what an exit says ----

    [Fact]
    public void An_exit_of_the_event_lab_says_it_may_need_an_item_and_nothing_of_the_regular_labs()
    {
        var data = Data(GameMode.Pve);
        var map = data.Maps["m-infected-lab"];
        Assert.Equal(["Parking Gate", "Sewage Conduit"], map.Extracts!.Select(e => e.Name));
        Assert.Empty(map.Switches ?? []);
        foreach (var exit in map.Extracts!)
        {
            // A maybe that names no item: nothing for BRING to take and nothing to picture.
            Assert.Equal(("May need an item", null), ExtractRules.Needs(data, map, exit));
            Assert.Empty(ExtractRules.Items(data, exit));
            // The Lab's switch chains and its "may be closed" and pump notes aren't said: nothing says they hold here.
            Assert.Empty(SwitchExits.Of(data, map, exit));
            Assert.Null(MapContentBuilder.SwitchSteps(data, map, exit));
            Assert.Empty(ExtractRules.Notes(data, map, exit));
        }
        // On The Lab itself, as before: no maybe.
        Assert.DoesNotContain("May need", ExtractRules.Needs(data, data.Maps["m-lab"], On(data, "m-lab", "Parking Gate")).Text, StringComparison.Ordinal);
    }

    [Fact]
    public void An_exit_of_the_event_factory_says_nothing_and_the_sides_stay_the_bases()
    {
        var data = Data(GameMode.Pve);
        var map = data.Maps["m-infected-factory"];
        Assert.Equal(["Gate 0", "Gate 3", "Gate 3"], map.Extracts!.Select(e => e.Name));
        Assert.All(map.Extracts!, e => Assert.Equal("", ExtractRules.Needs(data, map, e).Text));
        // A PMC has both; a Scav, were one to play it, Gate 3 alone.
        Assert.Equal(2, GameSession.ExitNames(data, map.Id, RaidSide.Pmc).Select(e => e.Id).Distinct().Count());
        Assert.Equal(["Gate 3"], GameSession.ExitNames(data, map.Id, RaidSide.Scav).SelectMany(e => e.Names).Distinct());
    }

    // ---- a raid there, from made-up log lines ----

    private static SessionRig Rig(Func<string, ExitListReading?> shows) => new(configure: (paths, locations) => new GameSession(paths, locations)
    {
        GivenData = Data,
        ExitReader = (path, _) => Task.FromResult(shows(path)),
    });

    // No log of a raid there has been seen yet: the data's scene path, or its location id, whichever the game writes.
    [Theory]
    [InlineData("maps/factory_event_preset.bundle", "NotInTheData")]
    [InlineData("maps/not_in_the_data_preset.bundle", "factory_event")]
    public async Task A_raid_there_has_its_own_name_length_and_exits_and_no_infected_for_bosses(string scene, string location)
    {
        await using var rig = Rig(_ => null);
        rig.RaidUpToItsStart(scene, location, DateTime.Now.AddMinutes(-5));
        await rig.StartAsync();
        var raid = await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.RaidMap is not null && s.Extracts.Count > 0, "the raid");
        Assert.Equal("infected-factory", raid.RaidMap?.NormalizedName);
        Assert.Equal("infected-factory", raid.Map?.NormalizedName);
        Assert.False(raid.RaidMapUnknown);
        Assert.Equal("factory", raid.Data?.DefinitionFor(raid.RaidMap!.NormalizedName)?.Key);
        Assert.Equal(20, raid.RaidInfo?.RaidMinutes);
        Assert.Equal(["Infected Tagilla 75%"], raid.RaidInfo?.Bosses);
        Assert.Equal(["Gate 0", "Gate 3"], raid.Extracts.Select(e => e.Name).Order(StringComparer.Ordinal));
    }

    [Fact]
    public async Task A_players_own_list_is_read_there_and_a_row_it_names_of_the_two_holds()
    {
        await using var rig = Rig(_ => new ExitListReading(ExitList.EnglishHeader, [new ExitListRow("EXFILØ1 Parking Gate", true), new ExitListRow("EXFILØ2 Sewage Conduit", false)]));
        rig.RaidUpToItsStart("maps/laboratory_event_preset.bundle", "laboratory_event", DateTime.Now.AddMinutes(-5));
        await rig.StartAsync();
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.RaidMap?.NormalizedName == "infected-lab" && s.Extracts.Count > 0, "the raid");
        rig.Screenshot(0, 0, 0);
        var s = await rig.Until(s => s.ExitsReadAt is not null, "the list read");
        Assert.Equal(ExitState.Unsure, s.Extracts.Single(e => e.Name == "Parking Gate").State);
        Assert.Equal(ExitState.Listed, s.Extracts.Single(e => e.Name == "Sewage Conduit").State);
        Assert.Equal(30, s.RaidInfo?.RaidMinutes);
        Assert.Equal("May need an item", s.Extracts.Single(e => e.Name == "Sewage Conduit").Needs);
    }
}
