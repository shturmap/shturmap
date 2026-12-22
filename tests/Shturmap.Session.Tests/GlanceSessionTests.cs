using Shturmap.Core.Desk;
using Shturmap.Core.Logs;
using Shturmap.Core.Raid;
using Shturmap.Core.Screenshots;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// The in-raid glance's reading in the session (owner, 2026-10-19; docs/DESIGN.md §2, "In a raid", and §4, *The in-raid
// glance*): a screenshot taken in a raid is read for an inventory screen after its extract list, its page published with
// its totals (SessionSnapshot.Glance) and kept nowhere: no desk.json, never the desk's page in hand; it goes with the raid.
// The menu screenshots' tick says yes or no. The reader is the test's own: it says what a picture "shows".
public class GlanceSessionTests
{
    private const string Water = "000000000000000000000401", Rig = "000000000000000000000402";

    private static ItemSources Sources(GameMode _) => new()
    {
        Items = new Dictionary<string, ApiItem>
        {
            [Water] = new(Water, ["provisions"], 1, 20_000, [], BasePrice: 10_000, Width: 1, Height: 2, LastOfferCount: 80,
                SellToTrader: [new ApiTraderPrice("trader-a", 5_000, "RUB", 5_000)]),
            [Rig] = new(Rig, ["rig"], 1, null, [], BasePrice: 1_000, HasGrid: true, SellToTrader: [new ApiTraderPrice("trader-a", 900, "RUB", 900)]),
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
            ItemNames = new Dictionary<string, string> { [Water] = "Bottle of water", [Rig] = "Rig" },
            ItemShortNames = new Dictionary<string, string> { [Water] = "Water", [Rig] = "Rig" },
            MapDefinitions = data.MapDefinitions,
            CheckedAt = data.CheckedAt,
        };
    }

    // A body looted: a bottle in the player's pockets, the body's rig not searched yet and a bottle in its pockets.
    private static DeskReading Body() => new(DeskScreen.Raid, new DeskPage(DateTimeOffset.Now,
    [
        new DeskRegion("pockets", DeskRegionKind.Pockets, 4, 2, [new DeskCell(0, 0, 1, 2, [Water])]),
        new DeskRegion("loot:rig", DeskRegionKind.LootRig, 0, 0, [new DeskCell(0, 0, 1, 1, [Rig]) { Slot = "rig", Holds = DeskHolds.Contents }])
        {
            Search = DeskSearch.Unsearched,
            Title = "LOOT · BODY",
        },
        new DeskRegion("loot:pockets", DeskRegionKind.LootPockets, 4, 2, [new DeskCell(0, 0, 1, 2, [Water]) { Count = 2 }]) { Title = "LOOT · BODY" },
    ]), 5);

    private static SessionRig Rigged(Func<DeskReading?> shows, List<string> asked) =>
        new(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = Data,
            GivenSources = Sources,
            RaidInventoryReader = (path, _, _, _, _) =>
            {
                lock (asked)
                    asked.Add(path);
                return Task.FromResult(shows());
            },
        });

    [Fact]
    public async Task A_raid_screenshot_of_an_inventory_is_published_for_the_glance_and_kept_nowhere()
    {
        var asked = new List<string>();
        await using var rig = Rigged(Body, asked);
        rig.RaidUpToItsStart("maps/customs_preset.bundle", "bigmap", DateTime.Now.AddMinutes(-5));
        await rig.StartAsync();
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.Sources is not null, "the raid running");
        rig.Screenshot(12, 1, 34);
        var snapshot = await rig.Until(s => s.Glance is not null, "the glance's reading");
        var glance = snapshot.Glance!;
        Assert.Equal(("LOOT · BODY", 1), (glance.Loot, glance.Reading));
        var totals = glance.Sheet.Totals;
        // ON YOU: the bottle in the player's pockets; LOOT: the body's two bottles and its rig, whose contents are unseen
        // until searched: "+".
        Assert.True(totals.OnYou > 0);
        Assert.True(totals.Loot > totals.OnYou);
        Assert.True(totals.LootPlus);
        Assert.Contains(glance.Sheet.Regions, r => r.Part == DeskPart.Loot && r.Region.Key == "loot:rig" && r.Plus);
        // Kept nowhere: not the desk's page, no desk file.
        Assert.Null(snapshot.Desk);
        Assert.False(File.Exists(Path.Combine(rig.AppFolder, "desk.json")));

        // The raid ends: the glance goes with it.
        rig.Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0");
        var over = await rig.Until(s => s.Raid.Phase == RaidPhase.Menu, "the raid's end");
        Assert.Null(over.Glance);
    }

    // The owner's weapon box of 2026-10-26: two raid screenshots told as the menus' GEAR tab left no line in the app log. A
    // screenshot the glance doesn't take is a line, with why; named by its date and number, never its position (the app
    // log records none).
    [Fact]
    public void A_raid_screenshot_the_glance_doesnt_take_is_named_without_its_position()
    {
        Assert.True(ScreenshotName.TryParse("2026-01-01[13-35]_40.00, 2.50, 120.00_0.01000, 0.99900, -0.04000, 0.02000_14.13 (2).png", out var shot));
        var line = GameSession.GlanceNotTaken(shot, GlanceSkip.MenusGear, 812.4);
        Assert.Equal("Raid screenshot 2026-01-01[13-35] (2) not taken for the in-raid glance: told as the menus' GEAR tab (812 ms)", line);
        Assert.Equal("Raid screenshot 2026-01-01[13-35] (2) not taken for the in-raid glance: not an inventory screen",
            GameSession.GlanceNotTaken(shot, GlanceSkip.NotInventory));
        // Every reason says itself, and none carries the position, the rotation or the raid's clock.
        foreach (var why in Enum.GetValues<GlanceSkip>())
        {
            var text = GameSession.GlanceNotTaken(shot, why, 5);
            Assert.DoesNotContain(why.ToString(), text, StringComparison.Ordinal);
            Assert.DoesNotContain("40.00", text, StringComparison.Ordinal);
            Assert.DoesNotContain("120.00", text, StringComparison.Ordinal);
            Assert.DoesNotContain("0.99900", text, StringComparison.Ordinal);
            Assert.DoesNotContain("14.13", text, StringComparison.Ordinal);
        }
    }

    // A raid screenshot told as the menus' GEAR tab is no glance (the app log says so).
    [Fact]
    public async Task A_raid_screenshot_told_as_the_menus_gear_tab_is_no_glance()
    {
        var asked = new List<string>();
        await using var rig = Rigged(() => new DeskReading(DeskScreen.Gear, null, 5), asked);
        rig.RaidUpToItsStart("maps/customs_preset.bundle", "bigmap", DateTime.Now.AddMinutes(-5));
        await rig.StartAsync();
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.Sources is not null, "the raid running");
        rig.Screenshot(12, 1, 34);
        var until = DateTime.UtcNow.AddSeconds(10);
        while (DateTime.UtcNow < until)
        {
            lock (asked)
            {
                if (asked.Count > 0)
                    break;
            }
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }
        lock (asked)
            Assert.Single(asked);
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Null(rig.Snapshot.Glance);
    }

    [Fact]
    public async Task With_the_tick_off_or_out_of_a_raid_no_screenshot_is_read_for_the_glance()
    {
        var asked = new List<string>();
        await using var rig = Rigged(Body, asked);
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Sources is not null, "the item file");
        // Out of a raid: a position screenshot is placed, never read for the glance.
        rig.Screenshot(12, 1, 34);
        await Task.Delay(600, TestContext.Current.CancellationToken);
        lock (asked)
            Assert.Empty(asked);

        await rig.Session.SetReadStashAsync(false);
        rig.RaidUpToItsStart("maps/customs_preset.bundle", "bigmap", DateTime.Now.AddMinutes(-1));
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid, "the raid running");
        rig.Screenshot(12, 1, 34);
        await Task.Delay(600, TestContext.Current.CancellationToken);
        lock (asked)
            Assert.Empty(asked);
        Assert.Null(rig.Snapshot.Glance);
    }

    // ---- while it is read (owner, 2026-12-22): told as an inventory screen, the reading is published at once ----

    // One screenshot's reading, as the test steers it: whether and when the picture is told as an inventory screen, and
    // what the reading comes to.
    private sealed class Read
    {
        public TaskCompletionSource Asked { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public required Func<Task> Told { get; init; }
        public TaskCompletionSource<DeskReading?> Ends { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }

    private sealed class Steered : IAsyncDisposable
    {
        private readonly System.Threading.Channels.Channel<Read> _reads = System.Threading.Channels.Channel.CreateUnbounded<Read>();
        private readonly List<(int? Underway, int? Glance)> _states = [];

        public Steered()
        {
            Rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
            {
                GivenData = Data,
                GivenSources = Sources,
                RaidInventoryReader = async (_, _, _, told, _) =>
                {
                    var read = new Read { Told = told };
                    _reads.Writer.TryWrite(read);
                    return await read.Ends.Task;
                },
            });
            Rig.Session.Changed += s =>
            {
                lock (_states)
                {
                    var state = (s.GlanceUnderway?.Run, s.Glance?.Reading);
                    if (_states.Count == 0 || _states[^1] != state)
                        _states.Add(state);
                }
            };
        }

        public SessionRig Rig { get; }

        // What was published of the glance, each state once: the screenshot being read, the reading that is there.
        public List<(int? Underway, int? Glance)> States
        {
            get
            {
                lock (_states)
                    return _states.ToList();
            }
        }

        public async Task InRaidAsync()
        {
            Rig.RaidUpToItsStart("maps/customs_preset.bundle", "bigmap", DateTime.Now.AddMinutes(-5));
            await Rig.StartAsync();
            await Rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.Sources is not null, "the raid running");
        }

        public async Task<Read> ShotAsync(double x)
        {
            Rig.Screenshot(x, 1, 34);
            return await _reads.Reader.ReadAsync(TestContext.Current.CancellationToken).AsTask().WaitAsync(TimeSpan.FromSeconds(20), TestContext.Current.CancellationToken);
        }

        public ValueTask DisposeAsync() => Rig.DisposeAsync();
    }

    [Fact]
    public async Task An_inventory_screenshot_is_said_to_be_read_and_then_its_glance_is_there()
    {
        await using var steered = new Steered();
        await steered.InRaidAsync();
        var read = await steered.ShotAsync(12);
        Assert.Null(steered.Rig.Snapshot.GlanceUnderway);
        await read.Told();
        Assert.Equal(1, steered.Rig.Snapshot.GlanceUnderway?.Run);
        Assert.True(steered.Rig.Snapshot.GlanceUnderway!.Seen > 0);
        read.Ends.SetResult(Body());
        await steered.Rig.Until(s => s.Glance is not null, "the glance");
        // The glance and the end of its reading come in one: no moment with neither.
        Assert.Equal([(null, null), (1, null), (null, 1)], steered.States);
    }

    [Fact]
    public async Task A_position_screenshot_is_never_said_to_be_read()
    {
        await using var steered = new Steered();
        await steered.InRaidAsync();
        var read = await steered.ShotAsync(12);
        read.Ends.SetResult(new DeskReading(DeskScreen.None, null, 0));
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Equal([(null, null)], steered.States);
    }

    [Fact]
    public async Task A_reading_that_comes_to_nothing_or_fails_ends_without_a_glance_or_a_word()
    {
        await using var steered = new Steered();
        await steered.InRaidAsync();
        var nothing = await steered.ShotAsync(12);
        await nothing.Told();
        nothing.Ends.SetResult(new DeskReading(DeskScreen.None, null, 0));
        await steered.Rig.Until(s => s.GlanceUnderway is null, "the reading's end");
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        var notices = steered.Rig.Notices.Count;
        var fails = await steered.ShotAsync(30);
        await fails.Told();
        Assert.Equal(2, steered.Rig.Snapshot.GlanceUnderway?.Run);
        fails.Ends.SetException(new InvalidOperationException("made up"));
        await steered.Rig.Until(s => s.GlanceUnderway is null, "the failed reading's end");
        Assert.Equal([(null, null), (1, null), (null, null), (2, null), (null, null)], steered.States);
        Assert.True(steered.Rig.Notices.Count <= notices + 1); // a failure says what it said before, nothing of its own
    }

    [Fact]
    public async Task A_second_screenshot_meanwhile_takes_the_word_over_and_an_older_reading_never_replaces_a_newer()
    {
        await using var steered = new Steered();
        await steered.InRaidAsync();
        var first = await steered.ShotAsync(12);
        await first.Told();
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        var second = await steered.ShotAsync(30);
        await second.Told();
        Assert.Equal(2, steered.Rig.Snapshot.GlanceUnderway?.Run);
        second.Ends.SetResult(Body());
        await steered.Rig.Until(s => s.Glance is not null, "the second's glance");
        Assert.Null(steered.Rig.Snapshot.GlanceUnderway);
        var glance = steered.Rig.Snapshot.Glance;
        first.Ends.SetResult(Body());
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Same(glance, steered.Rig.Snapshot.Glance);
        Assert.Equal([(null, null), (1, null), (2, null), (null, 1)], steered.States);
    }

    [Fact]
    public async Task The_raids_end_and_the_tick_taken_off_end_the_word_at_once()
    {
        await using var steered = new Steered();
        await steered.InRaidAsync();
        var read = await steered.ShotAsync(12);
        await read.Told();
        await steered.Rig.Session.SetReadStashAsync(false);
        Assert.Null(steered.Rig.Snapshot.GlanceUnderway);
        // The tick off, a picture told late says nothing either.
        await read.Told();
        Assert.Null(steered.Rig.Snapshot.GlanceUnderway);
        await steered.Rig.Session.SetReadStashAsync(true);
        await read.Told();
        Assert.NotNull(steered.Rig.Snapshot.GlanceUnderway);
        steered.Rig.Log("PrepareSelectedProfileLocally ProfileId:000000000000000000000003 AccountId:0");
        var over = await steered.Rig.Until(s => s.Raid.Phase == RaidPhase.Menu, "the raid's end");
        Assert.Null(over.GlanceUnderway);
        read.Ends.SetResult(Body());
        await Task.Delay(300, TestContext.Current.CancellationToken);
        Assert.Null(steered.Rig.Snapshot.GlanceUnderway);
        Assert.Null(steered.Rig.Snapshot.Glance);
    }
}
