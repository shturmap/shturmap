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

    /// <summary>The spider's next trip down: once every few minutes.</summary>
    /// <param name="dice">A random number from 0 up to 1.</param>
    public static TimeSpan SpiderAfter(double dice) => TimeSpan.FromMinutes(3 + 3 * dice);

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

    /// <summary>The tape's centre from the panel's top and right edges, closer to the corner where the map's buttons and
    /// floor list come up the right edge; null where there isn't room for it to be read.</summary>
    /// <param name="controlsTop">How far below the panel's top the buttons and the floor list begin.</param>
    public static double? TapeInset(double controlsTop)
    {
        var inset = Math.Min(TapeInsetMost, (controlsTop - TapeGap - TapeReach) / 2);
        return inset >= TapeInsetLeast ? inset : null;
    }

    /// <summary>How much of the graveyard stands in the room between the map's credit and its buttons.</summary>
    /// <param name="room">The width of that room.</param>
    public static GraveyardFit Graveyard(double room) =>
        room >= GraveyardWhole ? GraveyardFit.Whole : room >= GraveyardPart ? GraveyardFit.Part : GraveyardFit.None;
}
