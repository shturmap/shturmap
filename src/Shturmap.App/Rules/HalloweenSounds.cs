using Shturmap.Core.Raid;

namespace Shturmap.App.Rules;

/// <summary>One of Halloween's sounds: a WAV in Assets\Sounds\, named with its source and licence in
/// THIRD-PARTY-NOTICES.md. HalloweenSoundsTests hold each file to the promise that nothing jumps.</summary>
/// <param name="File">Its file name in that folder.</param>
/// <param name="ShortCall">A short call, whose attack may be as quick as 80 ms; every other takes 300 ms at least.</param>
public sealed record HalloweenSound(string File, bool ShortCall = false);

/// <summary>What the sounds remember between two looks. Only for as long as the app runs: nothing is saved.</summary>
/// <param name="NextAt">When the next one may come: the last one's time and the gap drawn then.</param>
/// <param name="LookedAt">The last look, by which a PC that slept is told (<see cref="HalloweenSounds.SleptAfter"/>).</param>
/// <param name="PlayedThisRaid">The raid under way has had its one; a transit doesn't end it.</param>
/// <param name="Last">The file played last, which doesn't come twice in a row.</param>
/// <param name="ArrivalOf">The start the raid's moment was drawn for: <see cref="RaidState.RaidStartedAt"/>, new with each
/// arrival, a transit's too, though a look may miss the short loading between.</param>
/// <param name="EarliestHere">No sooner than this since that arrival; null outside a raid.</param>
public sealed record HalloweenSoundState(DateTime NextAt, DateTime LookedAt, bool PlayedThisRaid = false, string? Last = null,
    DateTime? ArrivalOf = null, DateTime? EarliestHere = null);

/// <summary>
/// When Halloween plays a sound, and which (owner, 2026-10-31: "Only play the sounds in raid, never outside. Also do not
/// make them too loud, they should be spooky but not a jump scare"; from a panel, the same day: "Quiet once the game has
/// gone quiet"): in a raid only, one per raid at most, a random 20 to 45 minutes apart, at a random moment of the raid. No
/// clock of its own. docs/DESIGN.md, "Halloween".
/// </summary>
public static class HalloweenSounds
{
    /// <summary>The list: a file in Assets\Sounds\ for each entry and an entry for each file (HalloweenSoundsTests).</summary>
    public static IReadOnlyList<HalloweenSound> All { get; } =
    [
        new("wolf-howl.wav"),
        new("spotted-owl.wav", ShortCall: true),
        new("raven-caws.wav", ShortCall: true),
        new("loon-wail.wav", ShortCall: true),
        new("elk-night.wav"),
        new("wind-moan.wav"),
        new("midnight-bell.wav"),
        new("omsk-bells.wav"),
    ];

    /// <summary>How often the window looks whether one is due.</summary>
    public static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan ShortestGap = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan LongestGap = TimeSpan.FromMinutes(45);

    /// <summary>The first of a run comes this long after the start at the least, and at a random time up to
    /// <see cref="LongestGap"/>: at a fixed delay it would be tied to opening the app.</summary>
    public static readonly TimeSpan FirstAtLeast = TimeSpan.FromMinutes(10);

    /// <summary>Each arrival in a raid draws a moment this far off, however long a sound has been owed: one owed since the
    /// menus would otherwise come as the raid starts, every raid, and players would learn that.</summary>
    public static readonly TimeSpan SoonestInRaid = TimeSpan.FromMinutes(2);

    public static readonly TimeSpan LatestInRaid = TimeSpan.FromMinutes(12);

    /// <summary>Looks this far apart mean the PC slept: the timer's next tick is the wake-up, and a sound owed by then would
    /// be tied to it (a PC woken at night for an update, its speakers on), so a new gap is drawn from there.</summary>
    public static readonly TimeSpan SleptAfter = TimeSpan.FromMinutes(2);

    /// <summary>
    /// The logs silent this long, the game has gone quiet (a panel's "Quiet once the game has gone quiet"; it said 30
    /// minutes): a game that crashed in a raid leaves the phase at InRaid. Measured on 2026-10-31: the logs Shturmap reads
    /// hardly write in a raid, so the longest silence (39.3 minutes) was as long as the raid it was in. So this has to clear
    /// a raid's length, and the data's longest is 50 minutes; 30 would cut the end off the longer raids. It can't tell a
    /// crash from a raid any sooner: a crashed raid may still get its one sound.
    /// </summary>
    public static readonly TimeSpan QuietAfter = TimeSpan.FromMinutes(55);

    /// <summary>A run that may play by itself: not one that takes pictures, and not a fake game, whose runs are the
    /// developer's and QA's checks on a PC where someone may be playing. The rest of the year <c>MainWindow.HalloweenNow</c>
    /// says no as well; here "--halloween" doesn't change the answer.</summary>
    public static bool RunPlays(IReadOnlyCollection<string> commandLine) =>
        !commandLine.Contains("--snapshot") && !commandLine.Contains("--demo") && !commandLine.Contains("--fake-game");

    /// <summary>A run starts, or the season does while it runs.</summary>
    public static HalloweenSoundState Start(DateTime now, Random random) => new(now + Between(FirstAtLeast, LongestGap, random), now);

    /// <summary>Whether the game has gone quiet: no line since Shturmap began following counts too, so a raid only read back
    /// from the logs, which may have ended long ago, is quiet until the game writes.</summary>
    public static bool GameWentQuiet(DateTime? logsWrittenAt, DateTime now) => logsWrittenAt is not { } at || now - at >= QuietAfter;

    /// <summary>
    /// A look: what is remembered now, and the sound to play, if one is due. Only in a raid, and one per raid at most: a
    /// transit is the same raid, so the raid's one stays its one, but its arrival draws a new moment, for nothing is to
    /// come on arrival there either. A raid over before its moment simply has none. With no other left to play (the one
    /// just played doesn't come again, so a list of one plays it once a run) nothing is due.
    /// </summary>
    /// <param name="logsWrittenAt">When the game last wrote to its logs while they were followed, by the same clock as
    /// <paramref name="now"/>.</param>
    public static (HalloweenSoundState State, HalloweenSound? Sound) Look(HalloweenSoundState state, IReadOnlyList<HalloweenSound> sounds, DateTime now,
        RaidState raid, DateTime? logsWrittenAt, Random random)
    {
        var inRaid = raid.Phase == RaidPhase.InRaid;
        var played = state.PlayedThisRaid && raid.Phase != RaidPhase.Menu;
        var next = now - state.LookedAt > SleptAfter ? now + Between(ShortestGap, LongestGap, random) : state.NextAt;
        var arrived = inRaid && (state.EarliestHere is null || raid.RaidStartedAt != state.ArrivalOf);
        var earliest = !inRaid ? null : arrived ? now + Between(SoonestInRaid, LatestInRaid, random) : state.EarliestHere;
        var kept = state with { NextAt = next, LookedAt = now, PlayedThisRaid = played, ArrivalOf = inRaid ? raid.RaidStartedAt : null, EarliestHere = earliest };
        if (!inRaid || played || now < next || now < earliest || GameWentQuiet(logsWrittenAt, now))
            return (kept, null);
        var free = sounds.Where(s => s.File != state.Last).ToList();
        if (free.Count == 0)
            return (kept, null);
        var sound = free[random.Next(free.Count)];
        return (kept with { NextAt = now + Between(ShortestGap, LongestGap, random), PlayedThisRaid = true, Last = sound.File }, sound);
    }

    private static TimeSpan Between(TimeSpan from, TimeSpan to, Random random) => from + (to - from) * random.NextDouble();
}
