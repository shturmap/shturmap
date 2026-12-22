using Shturmap.Core.Desk;
using Shturmap.Core.Logs;
using Shturmap.Core.Raid;
using Shturmap.Core.Screenshots;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Install;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// Menu screenshots from the hideout (a player's report of 2026-11-01: "the desk doesn't update on screenshots"; docs/
// DESIGN.md §2, "Which pictures"): the game writes a position into a screenshot's name wherever the player stands in a
// scene, the hideout too, so a stash or GEAR screenshot taken there went the raid's way, the in-raid glance declined it
// ("no raid running") and the desk never saw it. Now the game's state decides: while the logs are followed and show the
// menus, one named with a position is read as a menu screenshot; in a raid, while one loads, just before a raid's end line
// and with no logs, it goes the raid's way as before. The readers are the test's own: they say what a picture "shows".
public class HideoutScreenshotTests
{
    private const string Water = "000000000000000000000401";

    private static ItemSources Sources(GameMode _) => new()
    {
        Items = new Dictionary<string, ApiItem>
        {
            [Water] = new(Water, ["provisions"], 1, 20_000, [], BasePrice: 10_000, Width: 1, Height: 2, LastOfferCount: 80,
                SellToTrader: [new ApiTraderPrice("trader-a", 5_000, "RUB", 5_000)]),
        },
        Barters = Array.Empty<ApiBarter>().ToLookup(b => ""),
        Crafts = Array.Empty<ApiCraft>().ToLookup(c => ""),
        Stations = new Dictionary<string, string>(),
        FleaMarket = new ApiFleaMarket(15, true, 0.05, 0.05, false),
        PricesAt = DateTimeOffset.Now,
    };

    private static GameData Data(GameMode mode)
    {
        var data = SessionRig.Data(mode);
        return new GameData
        {
            Mode = data.Mode,
            Language = data.Language,
            Maps = data.Maps,
            Tasks = data.Tasks,
            Traders = data.Traders,
            ItemNames = new Dictionary<string, string> { [Water] = "Bottle of water" },
            ItemShortNames = new Dictionary<string, string> { [Water] = "Water" },
            MapDefinitions = data.MapDefinitions,
            CheckedAt = data.CheckedAt,
        };
    }

    private static DeskReading Stash() =>
        new(DeskScreen.Stash, new DeskPage(DateTimeOffset.Now, [new DeskRegion("stash", DeskRegionKind.Stash, 10, 12, [new DeskCell(0, 0, 1, 2, [Water])])]), 5);

    // How many pictures the desk's reader, the glance's and the readings log were handed.
    private sealed class Asked
    {
        private readonly Lock _gate = new();
        private int _menus, _glance, _logs;

        public void Menus()
        {
            lock (_gate)
                _menus++;
        }

        public void Glance()
        {
            lock (_gate)
                _glance++;
        }

        public void Log()
        {
            lock (_gate)
                _logs++;
        }

        public (int Menus, int Glance, int Logs) Counts
        {
            get
            {
                lock (_gate)
                    return (_menus, _glance, _logs);
            }
        }
    }

    private static SessionRig Rig(Func<DeskReading?> desk, Asked asked, bool logs = true) =>
        new(configure: (paths, locations) => new GameSession(paths, logs ? locations : NoLogs(locations))
        {
            GivenData = Data,
            GivenSources = Sources,
            DeskReader = (_, _, _, _) =>
            {
                asked.Menus();
                return Task.FromResult(desk());
            },
            RaidInventoryReader = (_, _, _, _, _) =>
            {
                asked.Glance();
                return Task.FromResult<DeskReading?>(new DeskReading(DeskScreen.None, null, 5));
            },
            ReadingLogWriter = (_, _) => asked.Log(),
        });

    // The game found, but no log session in it: nothing says where the game is.
    private static GameLocations NoLogs(GameLocations found) =>
        found with { Install = found.Install! with { LogsFolder = null }, Candidates = [found.Install! with { LogsFolder = null }] };

    private static bool SaidNoRaid(SessionRig rig) => rig.Notices.Any(n => n.Contains("the game's log shows no raid", StringComparison.Ordinal));

    private static async Task Settle() => await Task.Delay(600, TestContext.Current.CancellationToken);

    [Fact]
    public async Task A_screenshot_named_with_a_position_while_the_logs_show_the_menus_is_read_for_the_desk()
    {
        var asked = new Asked();
        await using var rig = Rig(Stash, asked);
        rig.Log("Session mode: Pve");
        rig.Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null && s.Raid.Mode == GameMode.Pve, "the data, the item file and the replay");

        rig.Screenshot(12, 1, 34);
        var snapshot = await rig.Until(s => s.Desk is not null, "the desk's page");
        Assert.Equal(Water, snapshot.Desk!.Sheet.Regions.Single().Cells.Single().Cell.ItemId);
        await rig.Until(() => asked.Counts.Logs == 1, "the readings log");
        await Settle();
        // The menus' reading alone: no glance, no position on the map, and nothing said of the position.
        Assert.Equal((1, 0, 1), asked.Counts);
        Assert.Null(rig.Snapshot.Fix);
        Assert.Null(rig.Snapshot.RaidFix);
        Assert.False(SaidNoRaid(rig));
    }

    [Fact]
    public async Task One_the_menus_reading_finds_no_menu_screen_in_says_the_log_shows_no_raid_as_does_one_not_read()
    {
        var asked = new Asked();
        await using var rig = Rig(() => new DeskReading(DeskScreen.None, null, 5), asked);
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null && s.Raid.Mode == GameMode.Pve, "the data and the item file");

        // The hideout's world, no inventory open: read, nothing found, so the notice as before.
        rig.Screenshot(12, 1, 34);
        await rig.Until(() => SaidNoRaid(rig), "the notice");
        Assert.Equal((1, 0), (asked.Counts.Menus, asked.Counts.Glance));
        Assert.Null(rig.Snapshot.Desk);
        Assert.Null(rig.Snapshot.Fix);

        // With the tick off nothing is read: the notice too.
        await rig.Session.SetReadStashAsync(false);
        var before = rig.Notices.Count;
        rig.Screenshot(12, 1, 35);
        await rig.Until(() => rig.Notices.Skip(before).Any(n => n.Contains("the game's log shows no raid", StringComparison.Ordinal)), "the notice again");
        Assert.Equal((1, 0), (asked.Counts.Menus, asked.Counts.Glance));
    }

    [Fact]
    public async Task In_a_raid_or_while_one_loads_the_same_name_goes_the_raids_way()
    {
        var asked = new Asked();
        await using var rig = Rig(Stash, asked);
        rig.Log("Session mode: Pve");
        rig.Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null && s.Raid.Mode == GameMode.Pve, "the data and the item file");

        // Loading: the raid's way as before, its position on the raid's map; neither the menus' reading nor the glance (no
        // raid running yet).
        rig.Log("scene preset path:maps/customs_preset.bundle rcid:x.scenespreset.asset");
        await rig.Until(s => s.Raid.Phase == RaidPhase.Loading && s.RaidMap is not null, "the raid loading");
        rig.Screenshot(12, 1, 34);
        await rig.Until(s => s.RaidFix is not null, "the position on the raid's map");
        await Settle();
        Assert.Equal((0, 0, 0), asked.Counts);

        // Running: read for the glance; never for the desk.
        rig.Log("GameStarting:80.26(1.7) real:95.46(2.73) diff:15.19");
        rig.Log("GameStarted:90.6(10.33) real:107.49(12.02) diff:16.89");
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid, "the raid running");
        // Past the screenshot taps' window: a screenshot within it of the one before is a tap, its picture not read.
        await Task.Delay(ScreenshotTaps.Window + TimeSpan.FromMilliseconds(100), TestContext.Current.CancellationToken);
        rig.Screenshot(12, 1, 36);
        await rig.Until(() => asked.Counts.Glance == 1, "the glance's reading");
        await Settle();
        Assert.Equal((0, 1, 0), asked.Counts);
        Assert.Null(rig.Snapshot.Desk);
        Assert.False(SaidNoRaid(rig));
    }

    [Fact]
    public async Task One_taken_just_before_the_raids_end_line_reached_the_log_is_not_read_for_the_menus()
    {
        var asked = new Asked();
        await using var rig = Rig(Stash, asked);
        rig.RaidUpToItsStart("maps/customs_preset.bundle", "bigmap", DateTime.Now.AddMinutes(-5));
        await rig.StartAsync();
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.Sources is not null, "the raid running");
        // The end line written as of half a minute ago, so that a screenshot now lies well past its 10 s.
        var end = DateTime.Now.AddSeconds(-30);
        rig.Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0", end);
        await rig.Until(s => s.Raid.Phase == RaidPhase.Menu, "the raid's end");

        // Taken 5 s before the end line: the raid's, which is over; nothing read, nothing said.
        rig.Screenshot(12, 1, 34, end.AddSeconds(-5));
        await Settle();
        Assert.Equal((0, 0, 0), asked.Counts);
        Assert.Null(rig.Snapshot.Desk);
        Assert.Null(rig.Snapshot.Fix);
        Assert.False(SaidNoRaid(rig));

        // Half a minute after the end line, in the hideout: the menus'.
        rig.Screenshot(12, 1, 35);
        await rig.Until(s => s.Desk is not null, "the desk's page");
        Assert.Equal(1, asked.Counts.Menus);
    }

    [Fact]
    public async Task With_no_game_logs_the_same_name_takes_the_shown_map_as_before()
    {
        var asked = new Asked();
        await using var rig = Rig(Stash, asked, logs: false);
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Map is not null && s.Sources is not null, "the data and the shown map");

        rig.Screenshot(12, 1, 34); // within the shown map's bounds
        await rig.Until(s => s.Fix is not null, "the position on the shown map");
        await Settle();
        Assert.Equal((0, 0, 0), asked.Counts);
        Assert.Null(rig.Snapshot.Desk);
    }

    [Fact]
    public void The_way_a_screenshot_is_read_goes_by_the_game_state_not_the_name_alone()
    {
        // Named without a position: the menus', whatever the state (their reading reads nothing in a raid).
        foreach (var phase in Enum.GetValues<RaidPhase>())
            Assert.True(GameSession.IsMenuScreenshot(hasPosition: false, phase, logsFollowed: true, fromEndedRaid: false));
        // Named with one: the menus' only while the logs show the menus, and not just before a raid's end line.
        Assert.True(GameSession.IsMenuScreenshot(hasPosition: true, RaidPhase.Menu, logsFollowed: true, fromEndedRaid: false));
        Assert.False(GameSession.IsMenuScreenshot(hasPosition: true, RaidPhase.Menu, logsFollowed: true, fromEndedRaid: true));
        Assert.False(GameSession.IsMenuScreenshot(hasPosition: true, RaidPhase.Loading, logsFollowed: true, fromEndedRaid: false));
        Assert.False(GameSession.IsMenuScreenshot(hasPosition: true, RaidPhase.InRaid, logsFollowed: true, fromEndedRaid: false));
        Assert.False(GameSession.IsMenuScreenshot(hasPosition: true, RaidPhase.Menu, logsFollowed: false, fromEndedRaid: false));
    }

    [Fact]
    public void The_notice_comes_only_when_the_reading_found_no_menu_screen()
    {
        Assert.True(GameSession.SaysNoRaid(null));
        Assert.True(GameSession.SaysNoRaid(new MenuReading(null, null)));
        Assert.True(GameSession.SaysNoRaid(new MenuReading(null, new StashReading(false, []), new DeskReading(DeskScreen.None, null, 5))));
        // A Tasks screen, item grids, the trading screen or a screen the desk tells: what the player took it for.
        Assert.False(GameSession.SaysNoRaid(new MenuReading(new TaskPage(TaskScreen.Table, [], 17.5), null)));
        Assert.False(GameSession.SaysNoRaid(new MenuReading(null, new StashReading(false, [new StashGridReading(StashGridKind.Stash, [])]))));
        Assert.False(GameSession.SaysNoRaid(new MenuReading(null, new StashReading(true, []))));
        Assert.False(GameSession.SaysNoRaid(new MenuReading(null, null, new DeskReading(DeskScreen.Gear, null, 5))));
        Assert.False(GameSession.SaysNoRaid(new MenuReading(null, null, Stash())));
    }

    // The app log's line names the screenshot by its date, minute and number, never its position (docs/DESIGN.md §2, "Never
    // share a position").
    [Fact]
    public void The_app_logs_line_names_the_screenshot_without_its_position()
    {
        Assert.True(ScreenshotName.TryParse("2026-01-01[13-35]_40.00, 2.50, 120.00_0.01000, 0.99900, -0.04000, 0.02000_14.13 (2).png", out var shot));
        Assert.Equal("Menu screenshot 2026-01-01[13-35] (2) named with a position while the game's logs show no raid (the hideout): read for the menus",
            GameSession.MenuScreenshotWithPosition(shot, readOn: true));
        var off = GameSession.MenuScreenshotWithPosition(shot, readOn: false);
        Assert.EndsWith("not read, the setting \"Read your stash, gear and tasks from menu screenshots, and loot in a raid\" is off", off);
        foreach (var line in new[] { GameSession.MenuScreenshotWithPosition(shot, readOn: true), off })
        {
            Assert.DoesNotContain("40.00", line, StringComparison.Ordinal);
            Assert.DoesNotContain("120.00", line, StringComparison.Ordinal);
            Assert.DoesNotContain("0.99900", line, StringComparison.Ordinal);
            Assert.DoesNotContain("14.13", line, StringComparison.Ordinal);
        }
    }
}
