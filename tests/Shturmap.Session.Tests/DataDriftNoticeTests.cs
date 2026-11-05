#if DEVTOOLS
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// Developer builds compare each load of tarkov.dev's data with the snapshot they kept last and tell the developer view in
// a line when it changed past the thresholds, with the whole list in a report in the data folder (owner, 2026-11-04,
// decision page: D5; docs/DESIGN.md §8, "Developer aids"); never the main window's notice line (owner, 2026-11-05). The
// first load is only kept. Made-up data only.
public class DataDriftNoticeTests
{
    private const string NewQuest = "aaaaaaaaaaaaaaaaaaaa0009";

    private static GameData WithNewQuest(GameMode mode)
    {
        var data = SessionRig.Data(mode);
        return new GameData
        {
            Mode = data.Mode,
            Language = data.Language,
            Maps = data.Maps,
            Tasks = data.Tasks.Append(new(NewQuest, new ApiTask(NewQuest, "A new quest", null, null, null, 3, false, false, null, null,
                null, false, null, [], null))).ToDictionary(),
            Traders = data.Traders,
            MapDefinitions = data.MapDefinitions,
            CheckedAt = data.CheckedAt,
        };
    }

    [Fact]
    public async Task A_change_of_the_data_tells_the_developer_view_once_what_changed_and_writes_the_report()
    {
        var changed = false;
        string? root = null;
        await using var rig = new SessionRig(configure: (paths, locations) =>
        {
            root = paths.Root;
            return new GameSession(paths, locations) { GivenData = mode => changed ? WithNewQuest(mode) : SessionRig.Data(mode) };
        });
        rig.Session.NoticeDataDrift = true;
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        var folder = DataDrift.FolderIn(root!);
        await rig.Until(() => Directory.Exists(folder) && Directory.GetFiles(folder, "*-kept.json").Length > 0, "the first snapshot kept");
        Assert.Empty(rig.Session.DevNotices);

        changed = true;
        await rig.RestartAsync();
        rig.Session.NoticeDataDrift = true;
        await rig.StartAsync();
        await rig.Until(() => rig.Session.DevNotices.Count > 0, "the developer notice");
        var notice = Assert.Single(rig.Session.DevNotices);
        Assert.Equal("tarkov.dev's PvE data changed: 1 quest added (data-drift report, docs/UPDATES.md)", notice.Text);
        var report = Assert.Single(Directory.GetFiles(folder, "*.txt"));
        Assert.Contains("A new quest", File.ReadAllText(report), StringComparison.Ordinal);
        // The data is there and the report written: nothing of it went to the main window.
        await rig.Until(s => s.Data is not null, "the data loaded");
        Assert.DoesNotContain(rig.Notices, n => n.Contains("tarkov.dev's", StringComparison.Ordinal) || n.Contains("data-drift", StringComparison.Ordinal));
    }

    // NoticeDataDrift is off unless the app turns it on, which it doesn't for snapshot, fake-game and demo runs.
    [Fact]
    public async Task A_session_not_asked_to_keeps_no_snapshot()
    {
        string? root = null;
        await using var rig = new SessionRig(configure: (paths, locations) =>
        {
            root = paths.Root;
            return new GameSession(paths, locations) { GivenData = SessionRig.Data };
        });
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null, "the data loaded");
        await Task.Delay(200, TestContext.Current.CancellationToken);
        Assert.False(Directory.Exists(DataDrift.FolderIn(root!)));
    }
}
#endif
