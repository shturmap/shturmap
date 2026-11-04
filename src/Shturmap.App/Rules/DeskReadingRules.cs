using Shturmap.Core.Desk;

namespace Shturmap.App.Rules;

/// <summary>
/// The stash desk while a screenshot is read (owner, 2026-11-04, decision page: D1 C + D, with the owner's note "Also maybe
/// the sweep animation in the outlines?"; docs/DESIGN.md §4, *The stash desk*, *While a screenshot is read*): which regions'
/// cells come in as the regions are read and at the reading's end, where READING stands, and the sweep over the outlines of
/// a region still being read.
/// </summary>
public static class DeskReadingRules
{
    /// <summary>
    /// The regions whose cells come in, 50 ms apart, as a reading's do (<see cref="DeskPageRules.Entering"/>): while a
    /// screenshot is read, each region as it is read, where it changed (every one over no page; none of an unchanged one, so
    /// nothing moves and only its "· READING" goes); at the reading's end (<paramref name="endsReading"/>: the page in hand
    /// after views under way), what the reading changed less the regions that came in while it was read; otherwise as ever.
    /// </summary>
    /// <param name="cameIn">The regions that came in while this reading was under way.</param>
    public static IReadOnlySet<string> Entering(IReadOnlyList<string> keys, DeskView view, bool newReading, bool endsReading, IReadOnlySet<string> cameIn)
    {
        if (view.Underway is { } underway)
            return keys.Where(k => view.Changed.Contains(k) && !underway.Reading.Contains(k) && !cameIn.Contains(k)).ToHashSet(StringComparer.Ordinal);
        if (endsReading)
            return DeskPageRules.Entering(keys, view.Changed, view.First, true).Where(k => !cameIn.Contains(k)).ToHashSet(StringComparer.Ordinal);
        return DeskPageRules.Entering(keys, view.Changed, view.First, newReading);
    }

    /// <summary>
    /// Whether the head line's right end says READING, in amber, in the prices' age's place: while a screenshot is read over
    /// a page that stood (D), from the moment the file is seen (<paramref name="reading"/>: the window's word, before the
    /// layout pass knows what the picture shows) until the desk's reading of it is in. Over no page the head line itself says
    /// "READING YOUR SCREENSHOT" (C), and the right end stays empty.
    /// </summary>
    public static bool ReadingAtRight(DeskView view, bool reading) => view.Underway is { } underway ? underway.HadPage : reading;

    /// <summary>
    /// How long a menu screenshot's reading goes on with no desk on screen for it before the one-line notice "Reading your
    /// screenshot…" says it is being read (UI QA pass of the reading feedback, 2026-11-04). The status bar's READING says
    /// so from the moment the file is seen; the notice is for a reading that shows nothing else for a while (a Tasks screen,
    /// a picture of nothing the app reads, a slow first reading). At the panel's 0.5 s it flashed: the desk's outline came
    /// 798 ms into the session's first real GEAR reading (the app, Debug) and took the notice about 0.3 s after it came, and
    /// at 291 to 550 ms (the CLI, Release, medians of three of the five GEAR pictures of 2026-11-03) it would have stood
    /// 50 ms or come not at all. 1.5 s is about twice the slowest outline measured, so a desk's reading shows its outline
    /// first and the notice is left to the readings that show none.
    /// </summary>
    public static readonly TimeSpan NoticeAfter = TimeSpan.FromSeconds(1.5);

    /// <summary>How long the notice stands at the least once it is up, so it can be read: the desk coming up or the reading
    /// done before then take it at this time, not at once.</summary>
    public static readonly TimeSpan NoticeStands = TimeSpan.FromSeconds(2);

    /// <summary>How much longer the notice stands, once the reading no longer needs it, after it stood <paramref name="stood"/>:
    /// nothing where it has stood <see cref="NoticeStands"/>.</summary>
    public static TimeSpan NoticeLeft(TimeSpan stood) => stood >= NoticeStands ? TimeSpan.Zero : NoticeStands - stood;

    /// <summary>
    /// An item's outline (a frame of the screenshot's with no item read in it yet: a cell of no item in a region being read)
    /// stands on <c>Raised</c>, the design system's one step lighter, in a 1 DIP frame of <c>Muted</c>, a step brighter than
    /// the <c>LineStrong</c> frame of an item read or an empty slot and the <c>Line</c> hairlines of a grid's empty cells
    /// (UI QA pass of the reading feedback, 2026-11-04: an outlined slot was pixel for pixel an empty one, <c>Cell</c> in
    /// <c>LineStrong</c>, and an outlined grid frame a grid's empty cell but for a few levels, so only the sweep told them
    /// apart, and with the effects off nothing did). Still, so it reads as "an item is coming here" with the effects off too;
    /// not dashed (a region never read), not amber (on), not the ink's tint (a cell's value).
    /// </summary>
    public const string OutlineFill = "RaisedBrush";

    /// <summary>The outline's frame (<see cref="OutlineFill"/>).</summary>
    public const string OutlineFrame = "MutedBrush";

    /// <summary>Whether a cell stands as an item's outline: a cell of no item in a region still being read.</summary>
    public static bool IsOutline(DeskView? view, DeskRegion region, DeskCellSheet cell) =>
        view?.Underway?.Reading.Contains(region.Key) == true && cell.Cell.Ids.Count == 0;

    /// <summary>
    /// The sweep over the outlines of a region still being read (owner, 2026-11-04: "Also maybe the sweep animation in the
    /// outlines?"), the desk's fourth motion. One switch: false takes it out, and the outlines stand still as they do with
    /// the effects off.
    /// </summary>
    public static readonly bool Sweep = true;

    /// <summary>How fast the band crosses the page, in DIP a second: a 1600-DIP page in about 2.6 s.</summary>
    public const double SweepSpeed = 700;

    /// <summary>How long the band rests past the page's right edge before it crosses again.</summary>
    public static readonly TimeSpan SweepRest = TimeSpan.FromSeconds(0.8);

    /// <summary>The band's light at its middle: the ink's colour at 18 of 255 (7 %), fading to nothing at its edges.</summary>
    public const byte SweepAlpha = 18;

    // How far before the page's left edge the band starts and past its right edge it ends.
    private const double SweepMargin = 160;

    /// <summary>The band's width: two and a half cells, 100 DIP at the least.</summary>
    public static double SweepBand(double cell) => Math.Max(100, 2.5 * cell);

    /// <summary>Where the band's middle stands on the page, in DIP from its left edge, <paramref name="seconds"/> after the
    /// sweep began over a page <paramref name="width"/> wide: from before its left edge to past its right at
    /// <see cref="SweepSpeed"/>, then resting there <see cref="SweepRest"/>, and again.</summary>
    public static double SweepAt(double seconds, double width)
    {
        var run = (width + 2 * SweepMargin) / SweepSpeed;
        var period = run + SweepRest.TotalSeconds;
        var t = seconds % period;
        return t >= run ? width + SweepMargin : -SweepMargin + t * SweepSpeed;
    }
}
