namespace Shturmap.App.Rules;

/// <summary>
/// The linked highlight's wait for a lost focus (docs/DESIGN.md §4, "Design system", *Motion*, "Visual language", the linked
/// highlight, and "Quest cards"; owner, 2026-11-01: "When you move the mouse between the objectives, since the mouse briefly
/// goes over through this only a few pixels high "border", the highlight gets briefly interrupted, making the view seem so
/// "flicker""). A leave, out of a linked row into the one around it (a card's body, a quest's block) or into nothing, or off
/// a place on the map, keeps what was lit for <see cref="Wait"/>; entering a linked row in that time lights it at once, so
/// moving from row to row across the gap between them never shows an unlit moment, on the rows or on the map; when the wait
/// is over, what the pointer is in then lights (its quest, or nothing). One wait for the rows, the cards' rows, the pens and
/// the map: until 2026-11-01 only the map waited, and every row let go at once.
/// </summary>
public static class LinkGrace
{
    /// <summary>How long a lost focus stays lit before the highlight follows the pointer: long enough for the pointer to
    /// cross the gap between two rows, short enough that a pointer gone for good leaves nothing lit for long.</summary>
    public static readonly TimeSpan Wait = TimeSpan.FromSeconds(0.25);

    /// <summary>A rest on a linked thing this long or longer is "looked at" for the study log's hover line. Longer than
    /// <see cref="Wait"/>: once a rest counts, what is lit is what the pointer rests on, never a focus still waiting.</summary>
    public static readonly TimeSpan Rested = TimeSpan.FromSeconds(0.4);

    /// <summary>
    /// Whether the highlight waits <see cref="Wait"/> before it follows a change of what the pointer is on, or follows at once.
    /// </summary>
    /// <param name="entered">The pointer went into a linked element (or onto a place on the map that lights a focus), rather
    /// than out of one, into the one around it or into nothing.</param>
    /// <param name="lit">Something is lit now.</param>
    public static bool Waits(bool entered, bool lit) => !entered && lit;
}
