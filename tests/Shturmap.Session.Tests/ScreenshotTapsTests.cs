using Shturmap.Core.Desk;
using Shturmap.Core.Logs;
using Shturmap.Core.Raid;
using Shturmap.Core.Screenshots;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// Screenshot taps (owner, 2026-11-04, decision page: D2 A, "Screenshot taps"; docs/DESIGN.md Â§4, *Screenshot taps*): the
// screenshot key pressed again within 0.7 s of the press before, by the files' times, is a tap of the same run. The first is
// an ordinary screenshot; the later ones are placed silently and their pictures aren't read; the second and third are a code.
public class ScreenshotTapsTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0);

    [Fact]
    public void Quick_presses_are_one_run_and_the_second_and_third_are_codes()
    {
        var taps = new ScreenshotTaps();
        // The owner's check in the game: a quick triple's files 0.175 s and 0.180 s apart.
        var first = taps.Tap(T0);
        var second = taps.Tap(T0.AddSeconds(0.175));
        var third = taps.Tap(T0.AddSeconds(0.355));
        var fourth = taps.Tap(T0.AddSeconds(0.6));
        Assert.Equal([1, 2, 3, 4], new[] { first, second, third, fourth }.Select(t => t.Taps));
        Assert.Equal([false, true, true, false], new[] { first, second, third, fourth }.Select(t => t.IsCode));
        Assert.All([second, third, fourth], t => Assert.Equal((first.Run, T0), (t.Run, t.RunStarted)));
    }

    [Fact]
    public void A_tap_counts_within_the_window_of_the_one_before_and_not_after_it()
    {
        Assert.Equal(TimeSpan.FromSeconds(0.7), ScreenshotTaps.Window);
        var taps = new ScreenshotTaps();
        taps.Tap(T0);
        Assert.Equal(2, taps.Tap(T0 + ScreenshotTaps.Window).Taps);
        // Measured from the tap before, not from the run's first: a relaxed triple 0.7 s apart is three taps.
        Assert.Equal(3, taps.Tap(T0 + 2 * ScreenshotTaps.Window).Taps);
        var late = taps.Tap(T0 + 3 * ScreenshotTaps.Window + TimeSpan.FromMilliseconds(10));
        Assert.Equal(1, late.Taps);
    }

    [Fact]
    public void A_slow_double_is_two_ordinary_screenshots()
    {
        // The owner's slower single presses: 1.5 s and 2.0 s apart.
        var taps = new ScreenshotTaps();
        var a = taps.Tap(T0);
        var b = taps.Tap(T0.AddSeconds(1.5));
        var c = taps.Tap(T0.AddSeconds(3.5));
        Assert.Equal([1, 1, 1], new[] { a, b, c }.Select(t => t.Taps));
        Assert.Equal(3, new[] { a, b, c }.Select(t => t.Run).Distinct().Count());
    }

    [Fact]
    public void Two_files_seen_out_of_order_are_still_one_run()
    {
        var taps = new ScreenshotTaps();
        taps.Tap(T0.AddSeconds(0.2));
        Assert.Equal(2, taps.Tap(T0).Taps);
        Assert.Equal(3, taps.Tap(T0.AddSeconds(0.6)).Taps);
    }

    private static ItemSources Sources(GameMode _) => new()
    {
        Items = new Dictionary<string, ApiItem>(),
        Barters = Array.Empty<ApiBarter>().ToLookup(b => ""),
        Crafts = Array.Empty<ApiCraft>().ToLookup(c => ""),
        Stations = new Dictionary<string, string>(),
        FleaMarket = new ApiFleaMarket(15, true, 0.05, 0.05, false),
        PricesAt = DateTimeOffset.Now,
    };

    // A raid on Customs whose screenshots' pictures are "read" by the test's own readers, which count what they are asked.
    private static async Task<SessionRig> RaidOnCustoms(List<string> exits, List<string> glances)
    {
        var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = SessionRig.Data,
            GivenSources = Sources,
            ExitReader = (path, _) =>
            {
                lock (exits)
                    exits.Add(path);
                return Task.FromResult<ExitListReading?>(null);
            },
            RaidInventoryReader = (path, _, _, _, _) =>
            {
                lock (glances)
                    glances.Add(path);
                return Task.FromResult<DeskReading?>(null);
            },
        });
        rig.RaidUpToItsStart("maps/customs_preset.bundle", "bigmap", DateTime.Now.AddMinutes(-5));
        await rig.StartAsync();
        await rig.Until(s => s.Raid.Phase == RaidPhase.InRaid && s.RaidMap?.NormalizedName == "customs" && s.Sources is not null, "the raid on Customs");
        return rig;
    }

    private static int Count(List<string> list)
    {
        lock (list)
            return list.Count;
    }

    [Fact]
    public async Task Taps_after_the_first_move_the_position_silently_and_their_pictures_are_not_read()
    {
        var exits = new List<string>();
        var glances = new List<string>();
        await using var rig = await RaidOnCustoms(exits, glances);
        var start = DateTime.Now.AddSeconds(-20);
        // An ordinary screenshot a while before.
        rig.Screenshot(0, 0, 0, start);
        await rig.Until(s => s.RaidFix?.Position.X == 0, "the first position");
        // A run of three, its files 0.2 s apart by their times, each seen well after the one before: the files' times
        // count, not when the app saw them.
        var run = start.AddSeconds(10);
        rig.Screenshot(10, 0, 0, run);
        var one = await rig.Until(s => s.RaidFix?.Position.X == 10, "the run's first, an ordinary screenshot");
        Assert.False(one.RaidFix!.Quiet);
        Assert.Null(one.TapCode);
        await rig.Until(() => Count(glances) == 2, "the first two screenshots read for the glance");
        await Task.Delay(800);
        rig.Screenshot(11, 0, 0, run.AddSeconds(0.2));
        var two = await rig.Until(s => s.RaidFix?.Position.X == 11, "the second tap");
        Assert.True(two.RaidFix!.Quiet);
        Assert.Equal(2, two.TapCode?.Taps);
        await Task.Delay(800);
        rig.Screenshot(12, 0, 0, run.AddSeconds(0.4));
        var three = await rig.Until(s => s.RaidFix?.Position.X == 12, "the third tap");
        Assert.True(three.RaidFix!.Quiet);
        // The third overrides the second: the same run.
        Assert.Equal((3, two.TapCode!.Run), (three.TapCode!.Taps, three.TapCode.Run));
        // One trail point for the run: the position before it; the taps add none.
        Assert.Equal([0.0], three.Trail.Select(p => p.X));
        // Their pictures aren't read: the extract list and the glance were asked for the first two screenshots only.
        await Task.Delay(500);
        Assert.Equal(2, Count(exits));
        Assert.Equal(2, Count(glances));
        // A slow one after the run is an ordinary screenshot again: it pings, the run's position joins the trail, and it is read.
        rig.Screenshot(20, 0, 0, run.AddSeconds(2.0));
        var after = await rig.Until(s => s.RaidFix?.Position.X == 20, "an ordinary screenshot after the run");
        Assert.False(after.RaidFix!.Quiet);
        Assert.Equal([0.0, 12.0], after.Trail.Select(p => p.X));
        Assert.Equal((3, two.TapCode.Run), (after.TapCode!.Taps, after.TapCode.Run));
        await rig.Until(() => Count(glances) == 3, "the slow one read for the glance");
        Assert.Equal(3, Count(exits));
    }

    [Fact]
    public async Task Out_of_a_raid_quick_screenshots_are_menu_screenshots_as_before()
    {
        var exits = new List<string>();
        var glances = new List<string>();
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations) { GivenData = SessionRig.Data });
        await rig.StartAsync();
        await rig.Until(s => s.Raid.Phase == RaidPhase.Menu && s.Data is not null, "the menus");
        var at = DateTime.Now.AddSeconds(-5);
        rig.Screenshot(1, 0, 0, at);
        rig.Screenshot(2, 0, 0, at.AddSeconds(0.2));
        await Task.Delay(1500);
        Assert.Null(rig.Snapshot.TapCode);
        Assert.Null(rig.Snapshot.RaidFix);
    }
}
