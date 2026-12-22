namespace Shturmap.Session;

/// <summary>
/// Which objectives a quest's short card names (docs/QUESTVIEW.md §15, <i>Pointing: the short card</i>; owner, 2026-12-22):
/// up to five open ones; of six or more, four and how many more there are. The one pointed at is always among them. What the card
/// shows stays while it is open, in its place, also once it is ticked: nothing moves under a pointer about to click.
/// </summary>
public static class ShortCards
{
    /// <summary>The most lines the card has, the "and {n} more" line among them.</summary>
    public const int Most = 5;

    /// <param name="open">The open objectives in their order.</param>
    /// <param name="shown">What the open card shows already; empty as it opens.</param>
    /// <param name="pointed">The objective whose place or row the pointer is on, if it is one's.</param>
    /// <param name="most">Fewer lines where the text is larger; never fewer than two.</param>
    /// <returns>The objectives to show, and how many open ones aren't among them.</returns>
    public static (IReadOnlyList<string> Shown, int More) Lines(IReadOnlyList<string> open, IReadOnlyList<string> shown, string? pointed, int most = Most)
    {
        if (shown.Count == 0)
        {
            most = Math.Max(2, most);
            var first = open.Count <= most ? [.. open] : open.Take(most - 1).ToList();
            if (pointed is not null && open.Contains(pointed) && !first.Contains(pointed))
                first[^1] = pointed;
            shown = first;
        }
        return (shown, open.Count(o => !shown.Contains(o)));
    }

    /// <summary>The part of a story chapter the card shows: the one the player is at, else the first not done; null for any other
    /// quest, and for a chapter that is over.</summary>
    public static QuestPart? CurrentPart(QuestDetails details) =>
        details.Parts.FirstOrDefault(p => p.Link.Mark == QuestMark.Active) ?? details.Parts.FirstOrDefault(p => p.Link.Mark is not (QuestMark.Done or QuestMark.Failed));
}
