using Shturmap.Core.Desk;
using Shturmap.Core.Logs;
using Shturmap.Core.Stash;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// CLEAR THE DESK in settings (owner, 2026-11-01, after a player's report that the desk no longer updated on their
// screenshots: "add a button to reset the desk"; docs/DESIGN.md §4, *The stash desk*, *Clearing the page in settings*):
// the page of the mode in hand is forgotten, as before its first reading, and kept so in desk.json; the other mode's page,
// the stash marks and the settings stay; its notice "Desk cleared." offers UNDO, as a new page after a raid's does, while
// no reading came. The pages and the marks are made-up files written before the start; the reader is the test's own.
public class DeskClearSessionTests
{
    private const string Water = DeskSessionTests.Water, Wallet = DeskSessionTests.Wallet;

    private static readonly DateTimeOffset At = new(2026, 1, 1, 15, 40, 0, TimeSpan.FromHours(1));

    private static DeskRegion Stash(params DeskCell[] cells) => new("stash", DeskRegionKind.Stash, 10, 12, cells);

    private static DeskRegion Backpack(params DeskCell[] cells) => new("backpack", DeskRegionKind.Backpack, 5, 6, cells);

    private static DeskCell WaterAt(int i) => new(i, 0, 1, 2, [Water]);

    private static SessionRig Rig(Func<DeskReading?> shows) =>
        new(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = DeskSessionTests.Data,
            GivenSources = DeskSessionTests.Sources,
            DeskReader = (_, _, _, _) => Task.FromResult(shows()),
        });

    private static string DeskFile(SessionRig rig) => Path.Combine(rig.AppFolder, "desk.json");

    private static string StashFile(SessionRig rig) => Path.Combine(rig.AppFolder, "stash.json");

    // A PvE page of two regions and a PvP page of one, and a mark of the stash, as an earlier run left them.
    private static void EarlierRun(SessionRig rig)
    {
        var desk = new DeskLedger();
        desk.Apply(GameMode.Pve, new DeskPage(At, [Stash(WaterAt(0)), Backpack(new DeskCell(0, 0, 1, 1, [Wallet]))]));
        desk.Apply(GameMode.Pvp, new DeskPage(At, [Stash(WaterAt(6))]));
        desk.Save(DeskFile(rig));
        var stash = new StashLedger();
        stash.ApplyScreenshot(At, stashPage: true, [(Water, 2, null)]);
        stash.Save(StashFile(rig));
    }

    private static async Task<SessionRig> Started(Func<DeskReading?> shows)
    {
        var rig = Rig(shows);
        EarlierRun(rig);
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null && s.Mode == GameMode.Pve && s.Desk is not null && s.Marks.ContainsKey(Water),
            "the PvE page and the mark from the earlier run");
        return rig;
    }

    [Fact]
    public async Task Clearing_forgets_the_modes_page_alone_and_keeps_the_marks()
    {
        await using var rig = await Started(() => null);
        var setting = rig.Session.GetSetting(GameSession.ReadStashSetting);

        Assert.Equal(2, await rig.Session.ClearDeskAsync());
        // The desk has no page: it says "Screenshot your stash…" as before the first reading.
        Assert.Null(rig.Snapshot.Desk);
        var file = DeskLedger.Load(DeskFile(rig));
        Assert.Null(file.Page(GameMode.Pve));
        Assert.Equal(6, Assert.Single(file.Page(GameMode.Pvp)!.Region("stash")!.Cells).I);
        // The stash marks and the settings stay.
        Assert.Equal(2, rig.Snapshot.Marks[Water].Count);
        Assert.Equal(2, StashLedger.Load(StashFile(rig)).MarkOf(Water)!.Count);
        Assert.Equal(setting, rig.Session.GetSetting(GameSession.ReadStashSetting));
        Assert.True(rig.Snapshot.ReadStash);
        var notice = Assert.Single(rig.Said, n => n.Text == SessionTexts.DeskCleared);
        Assert.Equal(TimeSpan.FromSeconds(GameSession.DeskUndoSeconds), notice.Duration);
        Assert.NotNull(notice.Undo);

        // Kept so at the next start.
        await rig.RestartAsync();
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null && s.Marks.ContainsKey(Water), "the session again");
        Assert.Null(rig.Snapshot.Desk);
    }

    [Fact]
    public async Task Undo_puts_the_page_back_while_no_reading_came()
    {
        await using var rig = await Started(() => null);
        var before = rig.Snapshot.Desk!.Sheet.Page;
        await rig.Session.ClearDeskAsync();
        var offer = rig.Said.Single(n => n.Text == SessionTexts.DeskCleared).Undo!;
        // No reading this run: a reading from now on ends the offer.
        Assert.Equal(0, offer.Reading);

        Assert.True(await rig.Session.UndoDeskAsync(offer.Id));
        var back = rig.Snapshot.Desk!.Sheet.Page;
        Assert.Equal(before.Regions.Select(r => r.Key).Order(), back.Regions.Select(r => r.Key).Order());
        Assert.Equal(["backpack", "stash"], DeskLedger.Load(DeskFile(rig)).Page(GameMode.Pve)!.Regions.Select(r => r.Key).Order());
        Assert.False(await rig.Session.UndoDeskAsync(offer.Id));
    }

    [Fact]
    public async Task The_next_screenshot_starts_the_page_anew_and_ends_the_undo()
    {
        var shows = new DeskReading(DeskScreen.Stash, new DeskPage(DateTimeOffset.Now, [Stash(WaterAt(4))]), 5);
        await using var rig = await Started(() => shows);
        await rig.Session.ClearDeskAsync();
        var offer = rig.Said.Single(n => n.Text == SessionTexts.DeskCleared).Undo!;

        DeskSessionTests.MenuScreenshot(rig);
        var fresh = (await rig.Until(s => s.Desk is not null, "the first reading of a new page")).Desk!;
        Assert.True(fresh.First);
        Assert.Equal(["stash"], fresh.Sheet.Page.Regions.Select(r => r.Key));
        Assert.Equal(4, fresh.Sheet.Page.Region("stash")!.Cells.Single().I);
        Assert.False(await rig.Session.UndoDeskAsync(offer.Id));
        Assert.Equal(["stash"], DeskLedger.Load(DeskFile(rig)).Page(GameMode.Pve)!.Regions.Select(r => r.Key));
    }

    // The × at a window's head (owner, 2026-12-22): that window alone off the page and out of desk.json, in this mode; its
    // notice says which and offers the same UNDO, which puts the page back as it was. No reading: nothing comes in.
    [Fact]
    public async Task A_window_taken_off_can_be_put_back()
    {
        await using var rig = Rig(() => null);
        var desk = new DeskLedger();
        var window = new DeskRegion(DeskRegion.WindowKey("Key case"), DeskRegionKind.ContainerWindow, 5, 4, [WaterAt(0)]) { Title = "Key case", TitleIds = [Wallet] };
        desk.Apply(GameMode.Pve, new DeskPage(At, [Stash(new DeskCell(0, 0, 1, 1, [Wallet]) { Holds = DeskHolds.Contents }), window]));
        desk.Apply(GameMode.Pvp, new DeskPage(At, [window]));
        desk.Save(DeskFile(rig));
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        var before = (await rig.Until(s => s.Data is not null && s.Sources is not null && s.Mode == GameMode.Pve && s.Desk is not null, "the PvE page")).Desk!;

        Assert.False(await rig.Session.RemoveDeskWindowAsync("stash"));
        Assert.True(await rig.Session.RemoveDeskWindowAsync(window.Key));
        var after = rig.Snapshot.Desk!;
        Assert.Equal(["stash"], after.Sheet.Page.Regions.Select(r => r.Key));
        Assert.Equal(before.Reading, after.Reading);
        Assert.True(after.Sheet.Totals.Stash < before.Sheet.Totals.Stash);
        var file = DeskLedger.Load(DeskFile(rig));
        Assert.Null(file.Page(GameMode.Pve)!.Region(window.Key));
        Assert.NotNull(file.Page(GameMode.Pvp)!.Region(window.Key));
        var notice = Assert.Single(rig.Said, n => n.Undo is not null);
        Assert.Equal("Key case removed from the desk.", notice.Text);
        Assert.Equal("Container removed from the desk.", GameSession.DeskRemoved(" "));

        Assert.True(await rig.Session.UndoDeskAsync(notice.Undo!.Id));
        Assert.Equal(before.Sheet.Totals.Stash, rig.Snapshot.Desk!.Sheet.Totals.Stash);
        Assert.NotNull(DeskLedger.Load(DeskFile(rig)).Page(GameMode.Pve)!.Region(window.Key));
        Assert.False(await rig.Session.RemoveDeskWindowAsync("window:none"));
    }

    // Nothing to forget: the notice says so all the same, with no UNDO, and the file is left as it was.
    [Fact]
    public async Task Clearing_a_mode_with_no_page_offers_no_undo()
    {
        await using var rig = await Started(() => null);
        await rig.Session.ClearDeskAsync();
        Assert.Equal(0, await rig.Session.ClearDeskAsync());
        Assert.Null(rig.Said.Last(n => n.Text == SessionTexts.DeskCleared).Undo);
        Assert.NotNull(DeskLedger.Load(DeskFile(rig)).Page(GameMode.Pvp));
    }
}
