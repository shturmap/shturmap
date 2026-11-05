#if DEVTOOLS
namespace Shturmap.Session.Tests;

// The developer's notices (a newer game build, tarkov.dev's data changed) are kept by the session for the developer view,
// which opens later, and never go through Notice to the main window (owner, 2026-11-05; docs/DESIGN.md §8, "Developer
// aids"). The checks' own notices: GameBuildNoticeTests, DataDriftNoticeTests.
public class DevNoticesTests
{
    [Fact]
    public async Task The_session_keeps_its_newest_developer_notices_oldest_first_and_says_none_in_the_main_window()
    {
        await using var rig = new SessionRig();
        rig.Log("Session mode: Pve");
        await rig.StartAsync();
        await rig.Until(s => s.Data is not null, "the data loaded");
        var raised = 0;
        rig.Session.DevNoticed += _ => Interlocked.Increment(ref raised);

        for (var i = 0; i < GameSession.DevNoticesKept + 3; i++)
            rig.Session.DevNoticeExample();

        var kept = rig.Session.DevNotices;
        Assert.Equal(GameSession.DevNoticesKept, kept.Count);
        Assert.Equal(GameSession.DevNoticesKept + 3, Volatile.Read(ref raised));
        Assert.All(kept, n => Assert.Equal("Example: Game build 1.1.6.0.48001 is new: time for the checks after a patch (docs/UPDATES.md)", n.Text));
        Assert.Equal(kept.OrderBy(n => n.At).ToList(), kept);
        Assert.DoesNotContain(rig.Notices, n => n.Contains("Game build", StringComparison.Ordinal));
    }
}
#endif
