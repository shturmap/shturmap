using Shturmap.Core.Raid;

namespace Shturmap.App.Rules;

/// <summary>A figure of Halloween's decoration that answers the pointer between raids (owner, 2026-11-01). The bare tree, the
/// web, the thread, the mound, the glow, the fog, the tape and the ghost answer nothing.</summary>
public enum DecoFigure
{
    Spider,
    Stone,
    Cross,
    Pumpkin,
}

/// <summary>How the pointer touches a figure: it comes over it, or clicks it.</summary>
public enum DecoTouch
{
    Hover,
    Click,
}

/// <summary>What a figure does when it answers (owner, 2026-11-01, from a panel: the spider A, "Startled"; the graveyard A,
/// "Candle and hand").</summary>
public enum DecoReaction
{
    /// <summary>The spider flinches up its thread, legs splayed, settles, and sways wider a while.</summary>
    Startle,

    /// <summary>The spider drops fast to the end of its thread, bounces twice and climbs back.</summary>
    Drop,

    /// <summary>A tombstone or a cross wobbles on its foot.</summary>
    Wobble,

    /// <summary>A bony hand rises out of the mound in front of the tombstone or cross, waves twice and sinks back.</summary>
    Hand,

    /// <summary>The pumpkin's candle flares and its face brightens.</summary>
    Flare,

    /// <summary>The pumpkin flares and a puff of fog rolls out from it, left and right along the mound's foot.</summary>
    Puff,
}

/// <summary>A rectangle of a figure's outline (DIP).</summary>
public readonly record struct DecoBox(double Left, double Top, double Right, double Bottom)
{
    public bool Holds(double x, double y, double margin) =>
        x >= Left - margin && x <= Right + margin && y >= Top - margin && y <= Bottom + margin;
}

/// <summary>A round part of a figure's outline: a circle (DIP).</summary>
public readonly record struct DecoRound(double X, double Y, double Radius)
{
    public bool Holds(double x, double y, double margin) =>
        (x - X) * (x - X) + (y - Y) * (y - Y) <= (Radius + margin) * (Radius + margin);
}

/// <summary>
/// A figure of the graveyard that answers, in the graveyard's own place (690 by 110 DIP, from its left edge and its top):
/// what it is, whether it stands on the whole graveyard's left part (gone with it when only the right part stands), its
/// outline, the margin around it the pointer still finds it in, and its foot (where it wobbles, and where the hand comes out
/// of the mound). Each tombstone and cross is drawn with its edge in LineStrong (design review of 0.7.5, 2026-11-01: until
/// then only two tombstones had one, and the rest, in Raised at the graveyard's 60 %, hardly showed on the dark ground, nor
/// did their wobble).
/// </summary>
public sealed record GraveFigure(
    DecoFigure Figure, bool LeftPart, IReadOnlyList<DecoBox> Boxes, IReadOnlyList<DecoRound> Rounds, double Margin,
    double FootX, double FootY)
{
    /// <summary>Whether the pointer at this place in the graveyard is on the figure.</summary>
    public bool Holds(double x, double y) => Boxes.Any(b => b.Holds(x, y, Margin)) || Rounds.Any(r => r.Holds(x, y, Margin));

    /// <summary>A rounded tombstone: straight sides from its foot up to its shoulder, a half circle over them.</summary>
    public static GraveFigure Stone(bool leftPart, double left, double right, double shoulder, double foot)
    {
        var r = (right - left) / 2;
        return new(DecoFigure.Stone, leftPart, [new(left, shoulder, right, foot)], [new(left + r, shoulder, r)], DecoReactions.Margin,
            left + r, foot);
    }

    /// <summary>A cross: its upright, and its arm across it.</summary>
    public static GraveFigure Cross(bool leftPart, DecoBox upright, DecoBox arm) =>
        new(DecoFigure.Cross, leftPart, [upright, arm], [], DecoReactions.Margin, (upright.Left + upright.Right) / 2, upright.Bottom);
}

/// <summary>
/// How the figures of Halloween's decoration answer the pointer (owner, 2026-11-01: "Make some cute animations or things that
/// happen in a playful way when you click the spider or mouse-over the spider and the same with the graveyard"; from a panel
/// the same night: the spider A, "Startled", the graveyard A, "Candle and hand", the hand cursor, held still with the tour
/// open, and a mouse-over answered every time; docs/DESIGN.md §4, "Halloween", *The reactions*).
/// </summary>
public static class DecoReactions
{
    /// <summary>The margin around a tombstone's or a cross's outline in which the pointer still finds it (DIP).</summary>
    public const double Margin = 3;

    /// <summary>The spider's hit circle, 26 DIP across, centred on its body (2.2 DIP below the middle of its drawing, between
    /// head and body): its body, its head and most of its legs.</summary>
    public static DecoRound SpiderHit { get; } = new(0, 2.2, 13);

    /// <summary>The pumpkin's hit circle, 22 DIP across, on the lit pumpkin in the graveyard's place.</summary>
    public static DecoRound PumpkinHit { get; } = new(360, 94.5, 11);

    /// <summary>
    /// The graveyard's figures that answer, from left to right, in the panel's drawing moved to the graveyard's own place
    /// (the drawing's 800, 751 at its top left): on the left part two crosses and two tombstones, on the right part a
    /// tombstone, a cross and the lit pumpkin. The bare tree answers nothing.
    /// </summary>
    public static IReadOnlyList<GraveFigure> Graves { get; } =
    [
        GraveFigure.Cross(leftPart: true, upright: new(68, 63, 73, 96), arm: new(61, 70, 80, 75)),
        GraveFigure.Stone(leftPart: true, 125, 143, 77, 98),
        GraveFigure.Stone(leftPart: true, 200, 214, 82, 97),
        GraveFigure.Cross(leftPart: true, upright: new(262, 68, 266, 96), arm: new(256, 74, 272, 78)),
        new(DecoFigure.Pumpkin, false, [], [PumpkinHit], 0, PumpkinHit.X, PumpkinHit.Y),
        GraveFigure.Stone(leftPart: false, 455, 471, 80, 100),
        GraveFigure.Cross(leftPart: false, upright: new(530, 61, 535, 98), arm: new(523, 68, 542, 73)),
    ];

    /// <summary>Whether the figure stands in what of the graveyard stands.</summary>
    public static bool Stands(GraveFigure figure, GraveyardFit fit) =>
        fit == GraveyardFit.Whole || fit == GraveyardFit.Part && !figure.LeftPart;

    /// <summary>The figure of the graveyard the pointer at this place is on, of those standing; null on anything else (the
    /// mound, the tree, the glow, the fog, or the map beside them).</summary>
    public static GraveFigure? At(double x, double y, GraveyardFit fit) =>
        Graves.FirstOrDefault(f => Stands(f, fit) && f.Holds(x, y));

    /// <summary>
    /// The figures answer between raids only, with Windows' animation effects on, in a run that doesn't only take pictures,
    /// with the tour closed (the owner's Q2: it holds still) and the desk down (the decoration is hidden under it). Otherwise
    /// they take no pointer at all: the map under them keeps its hovers and clicks, and no hand shows.
    /// </summary>
    public static bool MayAnswer(RaidPhase phase, bool effects, bool stills, bool tour, bool desk) =>
        HalloweenDeco.MayMove(phase, effects, stills) && !tour && !desk;

    /// <summary>
    /// One at a time: a reaction runs to its end before another starts, whichever figure, with one exception: a click starts
    /// while a mouse-over's reaction still runs (you come over everything you click), and takes over. No rest after one (the
    /// owner's Q3: a pointer passing over the spider startles it each time).
    /// </summary>
    /// <param name="touch">The touch now.</param>
    /// <param name="running">The touch whose reaction still runs, null when none does.</param>
    public static bool Starts(DecoTouch touch, DecoTouch? running) =>
        running is null || touch == DecoTouch.Click && running == DecoTouch.Hover;

    /// <summary>What a figure does for a touch.</summary>
    public static DecoReaction Of(DecoFigure figure, DecoTouch touch) => (figure, touch) switch
    {
        (DecoFigure.Spider, DecoTouch.Hover) => DecoReaction.Startle,
        (DecoFigure.Spider, _) => DecoReaction.Drop,
        (DecoFigure.Pumpkin, DecoTouch.Hover) => DecoReaction.Flare,
        (DecoFigure.Pumpkin, _) => DecoReaction.Puff,
        (_, DecoTouch.Hover) => DecoReaction.Wobble,
        _ => DecoReaction.Hand,
    };

    /// <summary>The spider's flinch up its thread (DIP), how long it stays up, and how far its legs splay (a scale).</summary>
    public const double FlinchUp = 8, LegsSplay = 1.35;

    /// <inheritdoc cref="FlinchUp"/>
    public static readonly TimeSpan FlinchFor = TimeSpan.FromSeconds(0.3);

    /// <summary>The startled spider's wider sway, either side (degrees, the usual being <see cref="HalloweenDeco.SwayAngle"/>),
    /// and how long the startle runs from the flinch: out to one side, across to the other and back to the usual sway's
    /// end, where that goes on.</summary>
    public const double WideSway = 8;

    /// <inheritdoc cref="WideSway"/>
    public static readonly TimeSpan StartleFor = TimeSpan.FromSeconds(3.25);

    /// <summary>The click's drop: as far as the trip down (DIP), how fast, and the climb back.</summary>
    public const double DropBy = 58;

    /// <inheritdoc cref="DropBy"/>
    public static readonly TimeSpan DropIn = TimeSpan.FromSeconds(0.35);

    /// <inheritdoc cref="DropBy"/>
    public static readonly TimeSpan ClimbIn = TimeSpan.FromSeconds(2);

    /// <summary>The bounces at the drop's bottom: how far up each goes (DIP), and when it is back down, from the drop's
    /// start.</summary>
    public static IReadOnlyList<(double Up, double Top, double Down)> Bounces { get; } = [(10, 0.5, 0.65), (4, 0.77, 0.9)];

    /// <summary>The spider hangs at the bottom a moment before it climbs: from the drop's start, its climb starts here.</summary>
    public static readonly TimeSpan ClimbFrom = TimeSpan.FromSeconds(1.05);

    /// <summary>A tombstone's or a cross's wobble on its foot (degrees) and its length.</summary>
    public const double WobbleAngle = 4;

    /// <inheritdoc cref="WobbleAngle"/>
    public static readonly TimeSpan WobbleFor = TimeSpan.FromSeconds(0.6);

    /// <summary>The bony hand's height above the mound when it is all out (DIP), and its whole visit, out, two waves, back.</summary>
    public const double HandHeight = 13;

    /// <inheritdoc cref="HandHeight"/>
    public static readonly TimeSpan HandFor = TimeSpan.FromSeconds(1.6);

    /// <summary>The pumpkin's flare, and the puff of fog's roll and thinning away.</summary>
    public static readonly TimeSpan FlareFor = TimeSpan.FromSeconds(1.4), PuffFor = TimeSpan.FromSeconds(2.6);

    /// <summary>How long a reaction runs, from its start to the figure at rest (the startle to the usual sway).</summary>
    public static TimeSpan Length(DecoReaction reaction) => reaction switch
    {
        DecoReaction.Startle => StartleFor,
        DecoReaction.Drop => ClimbFrom + ClimbIn,
        DecoReaction.Wobble => WobbleFor,
        DecoReaction.Hand => HandFor,
        DecoReaction.Flare => FlareFor,
        _ => PuffFor,
    };

    /// <summary>
    /// A click's drop is the trip down in a quicker key: one under way is taken over from where the spider hangs, and the next
    /// trip is timed anew once the click's climb is over (<see cref="HalloweenDeco.SpiderAfter"/>), so the spider never goes
    /// down again just after it came back up.
    /// </summary>
    public static bool TimesTheNextTrip(DecoReaction reaction) => reaction == DecoReaction.Drop;
}
