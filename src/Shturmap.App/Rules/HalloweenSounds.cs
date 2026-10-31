using Shturmap.Core.Raid;

namespace Shturmap.App.Rules;

/// <summary>One of Halloween's sounds: a WAV in Assets\Sounds\, named with its source and licence in
/// THIRD-PARTY-NOTICES.md. HalloweenSoundsTests hold each file to the promise that nothing jumps.</summary>
/// <param name="File">Its file name in that folder.</param>
/// <param name="InRaid">False for those that sound like the game's own events: they never play in a raid.</param>
/// <param name="ShortCall">A short call, whose attack may be as quick as 80 ms; every other takes 300 ms at least.</param>
public sealed record HalloweenSound(string File, bool InRaid, bool ShortCall = false);

/// <summary>What the sounds remember between two looks. Only for as long as the app runs: nothing is saved.</summary>
/// <param name="NextAt">When the next one is due: the last one's time and the gap drawn then.</param>
/// <param name="LookedAt">The last look, by which a PC that slept is told (<see cref="HalloweenSounds.SleptAfter"/>).</param>
/// <param name="PlayedThisRaid">The raid under way has had its one.</param>
/// <param name="Last">The file played last, which doesn't come twice in a row.</param>
public sealed record HalloweenSoundState(DateTime NextAt, DateTime LookedAt, bool PlayedThisRaid = false, string? Last = null);

/// <summary>
/// When Halloween plays a sound, and which (owner, 2026-10-31: "some creepy sounds it plays from time to time … not be
/// jump-scary, but halloween-like to throw them off a little"; from a panel, the same day): in the menus, while a raid
/// loads, and in a raid at most once, a random 20 to 45 minutes apart. No clock of its own. docs/DESIGN.md, "Halloween".
/// </summary>
public static class HalloweenSounds
{
    /// <summary>The list: a file in Assets\Sounds\ for each entry and an entry for each file (HalloweenSoundsTests). Empty,
    /// nothing is ever due.</summary>
    public static IReadOnlyList<HalloweenSound> All { get; } = [];

    /// <summary>How often the window looks whether one is due.</summary>
    public static readonly TimeSpan LookEvery = TimeSpan.FromSeconds(30);

    public static readonly TimeSpan ShortestGap = TimeSpan.FromMinutes(20);
    public static readonly TimeSpan LongestGap = TimeSpan.FromMinutes(45);

    /// <summary>The first of a run comes this long after the start at the least, and at a random time up to
    /// <see cref="LongestGap"/>: at a fixed delay it would be tied to opening the app.</summary>
    public static readonly TimeSpan FirstAtLeast = TimeSpan.FromMinutes(10);

    /// <summary>Looks this far apart mean the PC slept: the timer's next tick is the wake-up, and a sound owed by then would
    /// be tied to it (a PC woken at night for an update, its speakers on), so a new gap is drawn from there.</summary>
    public static readonly TimeSpan SleptAfter = TimeSpan.FromMinutes(2);

    /// <summary>A run that may play by itself: not one that takes pictures, and not a fake game, whose runs are the
    /// developer's and QA's checks on a PC where someone may be playing. The rest of the year <c>MainWindow.HalloweenNow</c>
    /// says no as well; here "--halloween" doesn't change the answer.</summary>
    public static bool RunPlays(IReadOnlyCollection<string> commandLine) =>
        !commandLine.Contains("--snapshot") && !commandLine.Contains("--demo") && !commandLine.Contains("--fake-game");

    /// <summary>A run starts, or the season does while it runs.</summary>
    public static HalloweenSoundState Start(DateTime now, Random random) => new(now + Between(FirstAtLeast, LongestGap, random), now);

    /// <summary>
    /// A look: what is remembered now, and the sound to play, if one is due. One falling due in a raid that has had its
    /// one waits until the raid ends, a transit's loading being still the same raid; one played while a raid loads isn't
    /// the raid's. A sound that isn't for a raid waits for its end as well, and with no other left to play (the one
    /// just played doesn't come again, so a list of one plays it once a run) nothing is due.
    /// </summary>
    public static (HalloweenSoundState State, HalloweenSound? Sound) Look(HalloweenSoundState state, IReadOnlyList<HalloweenSound> sounds, DateTime now,
        RaidPhase phase, Random random)
    {
        var played = state.PlayedThisRaid && phase != RaidPhase.Menu;
        var next = now - state.LookedAt > SleptAfter ? now + Between(ShortestGap, LongestGap, random) : state.NextAt;
        var kept = state with { NextAt = next, LookedAt = now, PlayedThisRaid = played };
        if (now < next || played)
            return (kept, null);
        var free = sounds.Where(s => s.File != state.Last && (s.InRaid || phase != RaidPhase.InRaid)).ToList();
        if (free.Count == 0)
            return (kept, null);
        var sound = free[random.Next(free.Count)];
        return (kept with { NextAt = now + Between(ShortestGap, LongestGap, random), PlayedThisRaid = phase == RaidPhase.InRaid, Last = sound.File }, sound);
    }

    private static TimeSpan Between(TimeSpan from, TimeSpan to, Random random) => from + (to - from) * random.NextDouble();
}
