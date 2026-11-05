#if DEVTOOLS
namespace Shturmap.Session.Tests;

// Developer builds tell once when the game's logs come from a newer build than any seen: the game was patched, and the
// checks after a patch are due (docs/UPDATES.md; owner, 2026-10-05). The first build ever seen is only kept. The notice
// is the developer's: kept for the developer view, never said in the main window (owner, 2026-11-05).
public class GameBuildNoticeTests
{
    [Fact]
    public async Task A_newer_game_build_tells_the_developer_view_once_that_the_checks_after_a_patch_are_due()
    {
        await using var rig = new SessionRig();
        var raised = new List<DevNotice>();
        rig.Session.DevNoticed += n =>
        {
            lock (raised)
                raised.Add(n);
        };
        rig.Session.NoticeGameBuilds = true;
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(() => rig.Session.GetSetting(GameSession.GameBuildSetting) == "1.1.5.1.47510", "the first build kept");
        Assert.Empty(rig.Session.DevNotices);

        var before = DateTime.Now;
        rig.NewLogSession(DateTime.Now.AddMinutes(-1), "1.1.6.0.48001");
        rig.Log("Session mode: Pve");
        rig.Log("Session mode: Pve");
        await rig.Until(() => rig.Session.DevNotices.Count > 0, "the developer notice");
        Assert.Equal("1.1.6.0.48001", rig.Session.GetSetting(GameSession.GameBuildSetting));
        var notice = Assert.Single(rig.Session.DevNotices);
        Assert.Equal("Game build 1.1.6.0.48001 is new: time for the checks after a patch (docs/UPDATES.md)", notice.Text);
        Assert.InRange(notice.At, before, DateTime.Now);
        lock (raised)
            Assert.Same(notice, Assert.Single(raised));
        Assert.DoesNotContain(rig.Notices, n => n.Contains("Game build", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Snapshot_and_fake_game_runs_leave_the_build_alone()
    {
        await using var rig = new SessionRig();
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.ModeReading.LoggedAt is not null, "the log's mode line read");
        Assert.Null(rig.Session.GetSetting(GameSession.GameBuildSetting));
    }
}
#endif
