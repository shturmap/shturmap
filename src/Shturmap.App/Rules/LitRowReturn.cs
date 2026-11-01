namespace Shturmap.App.Rules;

/// <summary>
/// Where the rail goes when the light from the map goes out, the pointer off the map's places and nothing lit from the
/// map any more (docs/DESIGN.md §4, "Quest cards", *The lit row comes into view*; a UI check of 2026-11-01): in a raid,
/// back to where it stood before the light first moved it (<see cref="LitRowScroll"/>), so the raid card's glance, NEXT
/// and EXIT, stands in view again (UX principle 2); out of a raid it stays where the light took it, as every list does.
/// </summary>
public static class LitRowReturn
{
    /// <param name="inRaid">The raid's card is in the rail.</param>
    /// <param name="home">Where the rail stood when the light from the map came on; null with no such light.</param>
    /// <param name="now">Where it stands now.</param>
    /// <returns>Where to scroll the rail to, or null when it stays.</returns>
    public static double? Back(bool inRaid, double? home, double now) =>
        inRaid && home is { } at && Math.Abs(now - at) >= 0.5 ? at : null;
}
