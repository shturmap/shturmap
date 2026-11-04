using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The developer build's check of tarkov.dev's data against the snapshot it kept last (owner, 2026-11-04, decision page:
// D5; docs/DESIGN.md §8, "Developer aids"). Made-up maps, quests and items only: no tarkov.dev payload in the repository.
public class DataDriftTests
{
    private static readonly DateTimeOffset At = new(2026, 1, 1, 12, 0, 0, TimeSpan.Zero);

    private const string Quest = "aaaaaaaaaaaaaaaaaaaa0001";
    private const string Objective = "aaaaaaaaaaaaaaaaaaaa0002";
    private const string Keycard = "bbbbbbbbbbbbbbbbbbbb0001";
    private const string Flash = "bbbbbbbbbbbbbbbbbbbb0002";

    // A made-up Customs with one extract, one transit, one lock, two bosses, two spawn points and a minefield; a quest
    // that hands in a flash drive; two items; a hideout level that takes two of them.
    private sealed record World(
        double ExtractX = 100, string ExtractFaction = "pmc", double BossChance = 0.71, string BossZone = "ZoneDorms",
        double SpawnX = 10, int RaidMinutes = 40, string ObjectiveType = "giveItem", string Hands = Flash, int Level = 10,
        string Wording = "Hand over the flash drive", bool SecondQuest = false, bool ThirdItem = false, double Price = 1000)
    {
        public GameData Data(string language = "en") => new()
        {
            Mode = GameMode.Pve,
            Language = language,
            Maps = new Dictionary<string, ApiMap>
            {
                ["map-customs"] = new("map-customs", "Customs", "customs", "bigmap", null, null, RaidMinutes,
                    [new ApiExtract("ex-1", "Crossroads", ExtractFaction, new ApiPosition(ExtractX, 1, 50), null, null, null)],
                    [new ApiTransit("tr-1", "Transit to Woods", "map-woods", new ApiPosition(-50, 1, 20), null)],
                    [new ApiLock("lock-1", "door", Keycard, false, new ApiPosition(5, 1, 5))],
                    [new ApiHazard("minefield", "Mines", new ApiPosition(200, 0, 200), null, null, null)],
                    [new ApiBoss("bossBully", BossChance, [new ApiBossLocation(BossZone, 1, null)]), new ApiBoss("pmcUSEC", 1)],
                    Spawns: [new ApiSpawn(new ApiPosition(SpawnX, 1, 10), ["pmc"], ["player"], "z"), new ApiSpawn(new ApiPosition(300, 1, 10), ["scav"], ["bot"], "z")]),
            },
            Tasks = new[]
            {
                new ApiTask(Quest, "Delivery", null, "trader-1", "map-customs", Level, false, false, null, null, null, false, null,
                    [new ApiObjective(Objective, ObjectiveType, Wording, false, ["map-customs"], null, null, 1, null, [Hands], null, null, null, true)], null),
            }.Concat(SecondQuest ? [new ApiTask("aaaaaaaaaaaaaaaaaaaa0003", "Second", null, "trader-1", null, 5, false, false, null, null, null, false, null, [], null)] : [])
                .ToDictionary(t => t.Id),
            Traders = new Dictionary<string, ApiTrader> { ["trader-1"] = new("trader-1", "Prapor", "prapor", null) },
            Mobs = new Dictionary<string, ApiMob> { ["bossBully"] = new("bossBully", "Reshala") },
            ItemNames = new Dictionary<string, string> { [Keycard] = "Keycard", [Flash] = "Flash drive" }
                .Concat(ThirdItem ? [new KeyValuePair<string, string>("bbbbbbbbbbbbbbbbbbbb0003", "New item")] : []).ToDictionary(),
            MapDefinitions = [],
            CheckedAt = At,
        };

        public ItemSources Sources(int count = 2) => new()
        {
            Items = new Dictionary<string, ApiItem> { [Flash] = new(Flash, null, null, Price, null) },
            Barters = Array.Empty<ApiBarter>().ToLookup(b => b.Trader),
            Crafts = Array.Empty<ApiCraft>().ToLookup(c => c.Station),
            Stations = new Dictionary<string, string> { ["st-1"] = "Lavatory" },
            HideoutNeeds = [new HideoutNeed("st-1", "Lavatory", 2, Flash, count, false)],
        };
    }

    private static DriftReport Drift(World was, World now, string wasLanguage = "en", string nowLanguage = "en") =>
        DataDrift.Compare(DriftSnapshot.Of(was.Data(wasLanguage), At), DriftSnapshot.Of(now.Data(nowLanguage), At.AddHours(1)));

    [Fact]
    public void The_same_data_has_no_drift()
    {
        Assert.Empty(Drift(new World(), new World()).Changes);
    }

    [Fact]
    public void An_extract_moved_5_m_or_more_has_moved_and_less_is_none()
    {
        Assert.Empty(Drift(new World(), new World(ExtractX: 104)).Changes);
        var moved = Assert.Single(Drift(new World(), new World(ExtractX: 112)).Changes);
        Assert.Equal(("Customs", "extracts", "Crossroads"), (moved.Group, moved.Kind, moved.Subject));
        Assert.StartsWith("moved 12 m", moved.What, StringComparison.Ordinal);
    }

    [Fact]
    public void A_fact_the_rules_read_changes_and_says_its_old_and_new_value()
    {
        var faction = Assert.Single(Drift(new World(), new World(ExtractFaction: "scav")).Changes);
        Assert.Equal("faction pmc → scav", faction.What);
        var raid = Assert.Single(Drift(new World(), new World(RaidMinutes: 35)).Changes);
        Assert.Equal(("map facts", "raidDuration 40 → 35"), (raid.Kind, raid.What));
    }

    [Fact]
    public void A_boss_chance_counts_from_10_points_and_its_likeliest_zone_always()
    {
        Assert.Empty(Drift(new World(), new World(BossChance: 0.65)).Changes);
        var chance = Assert.Single(Drift(new World(), new World(BossChance: 0.61)).Changes);
        Assert.Equal(("bosses' chances", "Reshala"), (chance.Kind, chance.Subject));
        Assert.Equal("bosses", Assert.Single(Drift(new World(), new World(BossZone: "ZoneGas")).Changes).Kind);
    }

    [Fact]
    public void A_spawn_point_moved_far_is_one_gone_and_one_new_and_a_near_one_is_the_same()
    {
        Assert.Empty(Drift(new World(), new World(SpawnX: 13)).Changes);
        var spawns = Drift(new World(), new World(SpawnX: 30)).Changes;
        Assert.Equal(2, spawns.Count);
        Assert.All(spawns, c => Assert.Equal("spawns", c.Kind));
    }

    [Fact]
    public void Quests_are_told_apart_by_what_changed()
    {
        Assert.Equal("quests added", Assert.Single(Drift(new World(), new World(SecondQuest: true)).Changes).Kind);
        Assert.Equal("quests removed", Assert.Single(Drift(new World(SecondQuest: true), new World()).Changes).Kind);
        Assert.Equal("quests' objectives", Assert.Single(Drift(new World(), new World(ObjectiveType: "findItem")).Changes).Kind);
        Assert.Equal("quests' needed items", Assert.Single(Drift(new World(), new World(Hands: Keycard)).Changes).Kind);
        Assert.Equal("quests' requirements", Assert.Single(Drift(new World(), new World(Level: 12)).Changes).Kind);
    }

    [Fact]
    public void Wording_is_compared_only_within_one_language()
    {
        Assert.Equal("objectives' wording", Assert.Single(Drift(new World(), new World(Wording: "Hand over the drive")).Changes).Kind);
        Assert.Empty(Drift(new World(), new World(Wording: "Übergib den Stick"), nowLanguage: "de").Changes);
    }

    [Fact]
    public void Items_count_when_they_come_or_go_and_prices_never()
    {
        Assert.Equal("items added", Assert.Single(Drift(new World(), new World(ThirdItem: true)).Changes).Kind);
        var was = DriftSnapshot.Of(GameMode.Pve, "en", new World().Sources(), At);
        Assert.Empty(DataDrift.Compare(was, DriftSnapshot.Of(GameMode.Pve, "en", new World(Price: 99_000).Sources(), At)).Changes);
        var needs = Assert.Single(DataDrift.Compare(was, DriftSnapshot.Of(GameMode.Pve, "en", new World().Sources(count: 3), At)).Changes);
        Assert.Equal(("hideout levels' needs", "Lavatory 2"), (needs.Kind, needs.Subject));
    }

    [Fact]
    public void The_line_counts_by_map_then_by_quests_and_the_report_points_at_tarkov_changes()
    {
        var report = Drift(new World(), new World(ExtractX: 120, BossChance: 0.3, ObjectiveType: "findItem", SecondQuest: true));
        Assert.Equal("tarkov.dev's PvE data changed: Customs 1 extract, 1 boss's chance; 1 quest added, 1 quest's objectives "
                     + "(data-drift report, docs/UPDATES.md)", report.Line());
        var text = report.Text();
        Assert.Contains("https://pve.tarkov-changes.com/latest", text, StringComparison.Ordinal);
        Assert.Contains("Reshala: 71 % → 30 %", text, StringComparison.Ordinal);
        Assert.Contains("Prices are never compared.", text, StringComparison.Ordinal);
    }

    [Fact]
    public void A_needed_item_is_named_in_the_report()
    {
        var text = Drift(new World(), new World(Hands: Keycard)).Text();
        Assert.Contains("items Flash drive → Keycard", text, StringComparison.Ordinal);
    }

    [Fact]
    public void The_first_load_is_only_kept_then_a_change_is_reported_once_and_the_hideout_stays_kept()
    {
        var folder = Directory.CreateTempSubdirectory("shturmap-drift-").FullName;
        try
        {
            var first = DataDrift.See(folder, DriftSnapshot.Of(new World().Data(), At));
            Assert.True(first.First);
            Assert.False(DataDrift.See(folder, DriftSnapshot.Of(GameMode.Pve, "en", new World().Sources(), At)).First);

            var changed = DataDrift.See(folder, DriftSnapshot.Of(new World(ExtractX: 140).Data(), At.AddDays(1)));
            Assert.NotNull(changed.ReportPath);
            Assert.Contains("Crossroads: moved 40 m", File.ReadAllText(changed.ReportPath), StringComparison.Ordinal);
            // The data's load kept the hideout's section of the item sources' load.
            Assert.NotNull(DataDrift.Read(DataDrift.KeptPath(folder, "pve"))!.Hideout);

            var again = DataDrift.See(folder, DriftSnapshot.Of(new World(ExtractX: 140).Data(), At.AddDays(2)));
            Assert.Null(again.ReportPath);
            Assert.Empty(again.Report!.Changes);
            var needs = DataDrift.See(folder, DriftSnapshot.Of(GameMode.Pve, "en", new World().Sources(count: 5), At.AddDays(3)));
            Assert.Equal("hideout levels' needs", Assert.Single(needs.Report!.Changes).Kind);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void A_kept_file_of_another_shape_or_unreadable_is_taken_as_none()
    {
        var file = Path.GetTempFileName();
        try
        {
            File.WriteAllText(file, "{ not json");
            Assert.Null(DataDrift.Read(file));
            File.WriteAllText(file, """{"version":0,"mode":"pve","language":"en"}""");
            Assert.Null(DataDrift.Read(file));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
