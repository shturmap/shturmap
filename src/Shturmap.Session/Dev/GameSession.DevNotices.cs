#if DEVTOOLS
namespace Shturmap.Session;

/// <summary>A notice for the developer and when it came: a newer game build, tarkov.dev's data changed.</summary>
public sealed record DevNotice(DateTime At, string Text);

// The developer's notices (owner, 2026-11-05; docs/DESIGN.md §8, "Developer aids"): the checks after a game patch and
// after a change of tarkov.dev's data are the developer's business, so their notices show in the developer view only,
// never in the main window's notice line, which is the player's (a developer build's main window is a player's too:
// the owner's own raids run on one). They come seconds after the start, before anyone opens the view: the session keeps
// them, and the view shows the kept ones when it opens and each new one while it is open.
public sealed partial class GameSession
{
    /// <summary>How many developer notices a session keeps, the oldest going first.</summary>
    public const int DevNoticesKept = 20;

    private readonly List<DevNotice> _devNotices = [];

    /// <summary>This session's developer notices, oldest first.</summary>
    public IReadOnlyList<DevNotice> DevNotices
    {
        get
        {
            lock (_devNotices)
                return [.. _devNotices];
        }
    }

    /// <summary>A developer notice came (on any thread).</summary>
    public event Action<DevNotice>? DevNoticed;

    // Kept for the developer view and raised to it; never through Notice. The check that tells has written its own line
    // to the app log and the study log.
    private void DevNotify(string text)
    {
        var notice = new DevNotice(DateTime.Now, text);
        lock (_devNotices)
        {
            _devNotices.Add(notice);
            if (_devNotices.Count > DevNoticesKept)
                _devNotices.RemoveAt(0);
        }
        DevNoticed?.Invoke(notice);
    }

    /// <summary>Developer view: an example developer notice, as a newer game build's reads, for a check of where it
    /// shows without a patch (a script's "trigger notice").</summary>
    public void DevNoticeExample() => DevNotify("Example: " + GameBuildNotice("1.1.6.0.48001"));
}
#endif
