using Shturmap.Core.Raid;

namespace Shturmap.App.Rules;

/// <summary>What of Halloween's graveyard fits along the map's foot.</summary>
public enum GraveyardFit
{
    /// <summary>No room: it hides.</summary>
    None,

    /// <summary>Its right part: the tree, the lit pumpkin, a tombstone and a cross.</summary>
    Part,

    /// <summary>All of it.</summary>
    Whole,
}

/// <summary>
/// When the Halloween decoration moves and what steps back in a small window (owner, 2026-10-31: "cute little deco that
/// is not too annoying"; docs/DESIGN.md §4, "Halloween").
/// </summary>
public static class HalloweenDeco
{
    /// <summary>The room the whole graveyard takes along the map's foot, and the room of its right part (DIP).</summary>
    public const double GraveyardWhole = 690, GraveyardPart = 360;

    /// <summary>The tape's centre from the map panel's top and right edges, at most (DIP).</summary>
    public const double TapeInsetMost = 94;

    /// <summary>The tape's centre this close to the corner still leaves its words readable (DIP).</summary>
    public const double TapeInsetLeast = 50;

    /// <summary>A panel narrower than this has no tape (DIP): the smallest window's is 500, a window 1040 wide's about 640.</summary>
    public const double TapeFromWidth = 640;

    // How far down the right edge the tape's lower side reaches past twice its inset (half its 28 DIP width at 45°), and
    // what it keeps clear of the map's buttons and floor list.
    private const double TapeReach = 20, TapeGap = 8;

    /// <summary>The ghost's middle below the map panel's top (DIP), at most.</summary>
    public const double GhostAtMost = 480;

    // What it keeps clear at the map's foot: the scale bar, the wiki link and the credit.
    private const double GhostFoot = 140;

    /// <summary>The ghost waits this long after a raid: the raid's end has a cue of its own.</summary>
    public static readonly TimeSpan GhostAfterRaid = TimeSpan.FromSeconds(30);

    /// <summary>Nothing moves in a raid or while one loads (§4, principle 2), with Windows' animation effects off, or in
    /// a run that only takes pictures.</summary>
    public static bool MayMove(RaidPhase phase, bool effects, bool stills) => phase == RaidPhase.Menu && effects && !stills;

    /// <summary>The spider's next trip down: once every 45 to 120 seconds (owner, 2026-11-01: "The spider and the halloween
    /// graveyard should be animated"; every 3 to 6 minutes until then, and nobody saw it move).</summary>
    /// <param name="dice">A random number from 0 up to 1.</param>
    public static TimeSpan SpiderAfter(double dice) => TimeSpan.FromSeconds(45 + 75 * dice);

    /// <summary>The spider's sway on its thread, either side of hanging straight down (degrees), and its period.</summary>
    public const double SwayAngle = 5;

    /// <inheritdoc cref="SwayAngle"/>
    public static readonly TimeSpan SwayPeriod = TimeSpan.FromSeconds(5);

    /// <summary>The fog wisp's pass along the graveyard's mound, from one end to the other.</summary>
    public static readonly TimeSpan FogPass = TimeSpan.FromSeconds(25);

    /// <summary>The fog wisp's half-width (DIP): it fades in and out over this much of its pass at each end of its lane, so
    /// that it is wholly in its lane before it shows fully, and what the lane's ends cut off of it is faint.</summary>
    public const double FogHalfWidth = 100;

    /// <summary>Where the fog wisp's middle drifts along the graveyard's foot (DIP from the graveyard's left edge, 690 wide):
    /// where the mound stands at least about 8 DIP high, so that the fog lies on it and not over the map's names beside it;
    /// along the right part alone when only that stands; nowhere when the graveyard is gone.</summary>
    /// <param name="fit">What of the graveyard stands (<see cref="Graveyard"/>).</param>
    public static (double From, double To)? FogLane(GraveyardFit fit) => fit switch
    {
        GraveyardFit.Whole => (40, 650),
        GraveyardFit.Part => (GraveyardWhole - GraveyardPart + 40, 650),
        _ => null,
    };

    /// <summary>The share of the fog's pass it takes to fade in at the lane's start, and again to fade out at its end: the
    /// time its middle takes to cross a half-width, at most 45 % each.</summary>
    /// <param name="lane">The lane's length (DIP).</param>
    public static double FogFade(double lane) => lane <= 0 ? 0.45 : Math.Min(0.45, FogHalfWidth / lane);

    /// <summary>The ghost's next visit: once every 20 to 40 minutes, at random.</summary>
    /// <param name="dice">A random number from 0 up to 1.</param>
    public static TimeSpan GhostAfter(double dice) => TimeSpan.FromMinutes(20 + 20 * dice);

    /// <summary>Whether a ghost that is due comes now. One due during a raid waits for the raid's end and its cue, so a
    /// player who raids for an hour still meets it.</summary>
    /// <param name="mayMove"><see cref="MayMove"/>.</param>
    /// <param name="sinceRaid">How long ago the last raid ended.</param>
    public static bool GhostComes(bool mayMove, TimeSpan sinceRaid) => mayMove && sinceRaid >= GhostAfterRaid;

    /// <summary>Where the ghost looks out: about 480 DIP down, higher where the map's foot would be under it.</summary>
    /// <param name="height">The map panel's height.</param>
    public static double GhostAt(double height) => Math.Min(GhostAtMost, height - GhostFoot);

    /// <summary>The tape and the graveyard stand between raids only (QA pass of 2026-10-31: in a raid a zoomed or followed map
    /// passes any symbol under them, and its map is what the player reads). From the moment a raid loads, when the raid's map
    /// is up and being read, until it is over, they are gone, without motion. The web, the spider and the lantern stay.</summary>
    public static bool StandOnTheMap(RaidPhase phase) => phase == RaidPhase.Menu;

    /// <summary>The tape's centre from the panel's top and right edges, closer to the corner where the map's buttons and
    /// floor list come up the right edge; null where there isn't room for it to be read, and in a panel too narrow for it,
    /// where the map fills the corner and the tape would lie over its names (QA pass of 2026-10-31: on Lighthouse at
    /// 900×560, "Transit to Re…" and "Passage by the…").</summary>
    /// <param name="controlsTop">How far below the panel's top the buttons and the floor list begin.</param>
    /// <param name="width">The panel's width.</param>
    public static double? TapeInset(double controlsTop, double width)
    {
        if (width < TapeFromWidth)
            return null;
        var inset = Math.Min(TapeInsetMost, (controlsTop - TapeGap - TapeReach) / 2);
        return inset >= TapeInsetLeast ? inset : null;
    }

    /// <summary>How much of the graveyard stands in the room between the map's credit and its buttons.</summary>
    /// <param name="room">The width of that room.</param>
    public static GraveyardFit Graveyard(double room) =>
        room >= GraveyardWhole ? GraveyardFit.Whole : room >= GraveyardPart ? GraveyardFit.Part : GraveyardFit.None;
}
