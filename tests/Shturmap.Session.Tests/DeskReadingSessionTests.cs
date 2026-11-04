using Shturmap.Core.Desk;
using Shturmap.Core.Logs;
using Shturmap.Game.Screenshots;
using static Shturmap.Session.Tests.DeskSessionTests;

namespace Shturmap.Session.Tests;

// Feedback while a menu screenshot is read (owner, 2026-11-04, decision page: D1 C + D): the status bar's READING from the
// moment the file is seen; the desk's outline published once the layout pass hands it over, each region as it is read; the
// desk's whole reading taken before the stash marks are read; a Tasks screen opens no desk.
public class DeskReadingSessionTests
{
    private static DeskRegion Stash(params DeskCell[] cells) => new("stash", DeskRegionKind.Stash, 10, 12, cells);

    [Fact]
    public async Task The_outline_then_each_region_are_published_while_the_screenshot_is_read_and_the_page_is_taken_at_its_end()
    {
        var outlineSeen = new TaskCompletionSource();
        var regionSeen = new TaskCompletionSource();
        var steps = new List<string>();
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = DeskSessionTests.Data,
            GivenSources = DeskSessionTests.Sources,
            DeskStepReader = async (_, _, at, step, _) =>
            {
                steps.Add("outline");
                await step(new DeskOutlined(DeskScreen.Stash, new DeskPage(at, [Stash(new DeskCell(0, 0, 1, 2, []), new DeskCell(3, 0, 1, 1, []))])));
                await outlineSeen.Task;
                var read = Stash(new DeskCell(0, 0, 1, 2, [Water]), new DeskCell(3, 0, 1, 1, [Wallet]) { Holds = DeskHolds.Contents });
                steps.Add("region");
                await step(new DeskRegionRead(read));
                await regionSeen.Task;
                steps.Add("done");
                return new DeskReading(DeskScreen.Stash, new DeskPage(at, [read]), 5);
            },
        });
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null, "the data and the item file");
        MenuScreenshot(rig);

        // About 0.3 s in: the desk's page is the screenshot's frames, each a cell of no item, the stash reading.
        var outline = await rig.Until(s => s.Desk?.Underway is not null, "the outline");
        Assert.True(outline.ScreenshotReading);
        Assert.Equal(["stash"], outline.Desk!.Underway!.Reading);
        Assert.False(outline.Desk.Underway.HadPage);
        Assert.Equal([(0, 0, 1, 2), (3, 0, 1, 1)], outline.Desk.Sheet.Regions.Single().Cells.Select(c => (c.Cell.I, c.Cell.J, c.Cell.W, c.Cell.H)));
        Assert.All(outline.Desk.Sheet.Regions.Single().Cells, c => Assert.Empty(c.Cell.Ids));
        Assert.Equal(1, outline.Desk.Reading);
        outlineSeen.SetResult();

        // The stash read: its cells with their values, no longer reading, changed (its cells come in); the page not yet taken.
        var region = await rig.Until(s => s.Desk?.Underway is { Reading.Count: 0 }, "the stash read");
        Assert.Equal(["stash"], region.Desk!.Changed);
        Assert.Contains(region.Desk.Sheet.Regions.Single().Cells, c => c.Cell.ItemId == Water && c.Figure is not null);
        Assert.False(File.Exists(Path.Combine(rig.AppFolder, "desk.json")));
        regionSeen.SetResult();

        // The end: the page in hand, the reading's own counter, the status bar's word gone.
        var done = await rig.Until(s => s.Desk is { Underway: null } && !s.ScreenshotReading, "the page taken");
        Assert.Equal(1, done.Desk!.Reading);
        Assert.True(done.Desk.First);
        Assert.Equal(["outline", "region", "done"], steps);
        Assert.True(File.Exists(Path.Combine(rig.AppFolder, "desk.json")));
    }

    // Release UI QA pass of 0.8.0, 2026-11-04 (the developer script's staging ended a re-reading with every region changed,
    // the mode's first): the same screenshot read again over the page (D) changes nothing from its outline to its end, and
    // its end is no mode's first, so nothing on the page comes in anew (Rules.DeskReadingRules.Entering).
    [Fact]
    public async Task The_same_screenshot_read_again_over_the_page_changes_nothing_under_way_or_at_its_end()
    {
        var outlined = new DeskPage(DateTimeOffset.Now, [Stash(new DeskCell(0, 0, 1, 2, []), new DeskCell(3, 0, 1, 1, []))]);
        var views = new List<DeskView>();
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = DeskSessionTests.Data,
            GivenSources = DeskSessionTests.Sources,
            DeskStepReader = async (_, _, at, step, _) =>
            {
                await step(new DeskOutlined(DeskScreen.Stash, outlined with { ReadAt = at }));
                var read = Stash(new DeskCell(0, 0, 1, 2, [Water]), new DeskCell(3, 0, 1, 1, [Wallet]) { Holds = DeskHolds.Contents });
                await step(new DeskRegionRead(read));
                return new DeskReading(DeskScreen.Stash, new DeskPage(at, [read]), 5);
            },
        });
        rig.Session.Changed += s =>
        {
            if (s.Desk is { } desk)
            {
                lock (views)
                    views.Add(desk);
            }
        };
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null, "the data and the item file");
        MenuScreenshot(rig);
        var first = await rig.Until(s => s.Desk is { Underway: null, Reading: 1 } && !s.ScreenshotReading, "the first page taken");
        Assert.True(first.Desk!.First);
        lock (views)
            views.Clear();

        MenuScreenshot(rig);
        var again = await rig.Until(s => s.Desk is { Underway: null, Reading: 2 } && !s.ScreenshotReading, "the same screenshot taken again");
        List<DeskView> seen;
        lock (views)
            seen = [.. views.Where(v => v.Reading == 2)];
        // Under way: the page stood (D), nothing changed at any step.
        Assert.Contains(seen, v => v.Underway is not null);
        Assert.All(seen.Where(v => v.Underway is not null), v =>
        {
            Assert.True(v.Underway!.HadPage);
            Assert.Empty(v.Changed);
        });
        // The end: nothing changed, not the mode's first, the page's items where they stood.
        Assert.Empty(again.Desk!.Changed);
        Assert.False(again.Desk.First);
        Assert.Equal(first.Desk.Sheet.Regions.Single().Cells.Select(c => (c.Cell.I, c.Cell.J, c.Cell.ItemId)),
            again.Desk.Sheet.Regions.Single().Cells.Select(c => (c.Cell.I, c.Cell.J, c.Cell.ItemId)));
    }

    [Fact]
    public async Task The_desk_is_taken_before_the_stash_marks_are_read()
    {
        // The first snapshot with the page in hand comes while the screenshot is still being read: the desk's whole reading
        // was taken before the stash marks (whose reader runs after it) and the reading's end.
        var deskTakenWhileReading = new List<bool>();
        var marksAsked = 0;
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = DeskSessionTests.Data,
            GivenSources = DeskSessionTests.Sources,
            DeskReader = (_, _, _, _) => Task.FromResult<DeskReading?>(Shows(new DeskCell(0, 0, 1, 2, [Water]))),
            StashReader = (_, _, _) =>
            {
                marksAsked++;
                return Task.FromResult<StashReading?>(new StashReading(false, []));
            },
        });
        rig.Session.Changed += s =>
        {
            if (s.Desk is { Underway: null, Reading: 1 })
                deskTakenWhileReading.Add(s.ScreenshotReading);
        };
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null, "the data and the item file");
        MenuScreenshot(rig);
        await rig.Until(() => deskTakenWhileReading.Count > 0 && !rig.Snapshot.ScreenshotReading, "the readings taken");
        Assert.True(deskTakenWhileReading[0]);
        Assert.Equal(1, rig.Snapshot.Desk!.Reading);
        // Taken once: the reading's end doesn't take it again.
        Assert.Single(Directory.GetFiles(rig.AppFolder, "desk.json"));
        Assert.Equal(1, rig.Snapshot.Desk.Reading);
    }

    [Fact]
    public async Task A_tasks_screen_opens_no_desk_and_hands_over_no_outline()
    {
        var deskAsked = 0;
        var sawUnderway = false;
        var sawReading = false;
        await using var rig = new SessionRig(configure: (paths, locations) => new GameSession(paths, locations)
        {
            GivenData = DeskSessionTests.Data,
            GivenSources = DeskSessionTests.Sources,
            TasksReader = (_, _) => Task.FromResult<TaskPage?>(new TaskPage(TaskScreen.Table, [], 17.5)),
            DeskStepReader = (_, _, _, _, _) =>
            {
                deskAsked++;
                return Task.FromResult<DeskReading?>(null);
            },
        });
        rig.Session.Changed += s =>
        {
            sawUnderway |= s.Desk?.Underway is not null;
            sawReading |= s.ScreenshotReading;
        };
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null && s.Sources is not null, "the data and the item file");
        MenuScreenshot(rig);
        await rig.Until(() => sawReading && !rig.Snapshot.ScreenshotReading, "the reading under way, then done");
        Assert.Equal(0, deskAsked);
        Assert.False(sawUnderway);
        Assert.Null(rig.Snapshot.Desk);
    }
}
