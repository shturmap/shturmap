namespace Shturmap.App.Rules;

/// <summary>
/// When the website demo begins (`--demo`, MainWindow.Demo; docs/DESIGN.md §8, the website's hero clip): once the
/// extract list's roll call that its first screenshot brought is over, the cue gone and the floor picker back, with room
/// to spare before the clip's first frame. The re-recording of 2026-11-01 (app 0.7.4) opened on the end of the roll call,
/// "YOUR EXTRACTS THIS RAID · 6 OF 12" across the map in the first frame and the poster, icons still landing and the
/// floor picker away: the demo began a fixed 6 s after its first fix, and the roll call has run longer since 0.6.1 (each
/// icon flies 1.5 s, 0.4 s after the one before). Counted from the roll call's start, not from the fix: the list is read
/// a moment after the fix that arms the demo, and how long text recognition takes is the PC's.
/// </summary>
public static class DemoLead
{
    /// <summary>
    /// The roll call's times (MapScene and MainWindow.RollCall hold them; the window hands them in). From the list's
    /// reading the cue springs open and its rows rise in, and the first icon lifts off at <paramref name="FirstLiftOff"/>;
    /// each next one <paramref name="Turn"/> after it; each flies <paramref name="Flight"/>, and rings for
    /// <paramref name="Ring"/> from its landing (a lit extract's three echoes, the longest); the title stays
    /// <paramref name="TitleStays"/> after the last landing and fades over <paramref name="FadeOut"/>, and as the cue goes
    /// the floor picker is back at once (MainWindow.ShowFloors).
    /// </summary>
    public readonly record struct RollCallTimes(TimeSpan FirstLiftOff, TimeSpan Turn, TimeSpan Flight, TimeSpan TitleStays, TimeSpan FadeOut, TimeSpan Ring);

    /// <summary>The room between the roll call's end and the clip's first frame.</summary>
    public static readonly TimeSpan Margin = TimeSpan.FromSeconds(1);

    /// <summary>The clip's in point lies this long before the demo's "Demo: key" mark, its first step (tools\fake-raid.ps1
    /// -Demo, cut.txt).</summary>
    public static readonly TimeSpan ClipLeadIn = TimeSpan.FromSeconds(0.6);

    /// <summary>How long the demo waits after its first fix for the list to be called out; past it, it begins without, as
    /// it began after 6 s until 2026-11-01 (a PC with no text recognition for the game's language reads no list).</summary>
    public static readonly TimeSpan ListWait = TimeSpan.FromSeconds(6);

    /// <summary>
    /// From the roll call's start to its end: the last of <paramref name="rows"/> icons landed, its ring over and the cue
    /// gone. None without rows.
    /// </summary>
    public static TimeSpan RollCallRun(int rows, RollCallTimes t)
    {
        if (rows <= 0)
            return TimeSpan.Zero;
        var lastLanding = t.FirstLiftOff + t.Turn * (rows - 1) + t.Flight;
        var after = t.TitleStays + t.FadeOut > t.Ring ? t.TitleStays + t.FadeOut : t.Ring;
        return lastLanding + after;
    }

    /// <summary>
    /// How long after the roll call's start the demo begins: the roll call's run, then <see cref="Margin"/> before the
    /// clip's first frame, which lies <see cref="ClipLeadIn"/> before the demo's first step.
    /// </summary>
    public static TimeSpan Lead(int rows, RollCallTimes t) => RollCallRun(rows, t) + Margin + ClipLeadIn;
}
