namespace Shturmap.App.Rules;

/// <summary>
/// How far a list scrolls when the pointer on the map lights a row in it that is out of view (docs/DESIGN.md §4, "Quest
/// cards"; owner, 2026-11-01: "Sometimes when there are too many tasks to fit on the screen (like the 'is this a
/// reference') it should scroll to the corresponding entry that corresponds to position that is currently a
/// mouse-over"): the rail, and a long card that scrolls inside. Just as far as needed: a lit row already in view moves
/// nothing, one above the view comes to its top and one below to its foot, each with <see cref="Margin"/> to spare, and a
/// row taller than the view shows its top. A line inside a lit block (an objective's line in its quest's block in the raid
/// card) brings the block's head along where the two fit in the view together. Of several lit rows in one list, the one
/// the least scrolling shows. Everything is in the list's DIPs, down its content from its top.
/// </summary>
public static class LitRowScroll
{
    /// <summary>DIPs a row brought into view keeps from the view's edge, so a little of what lies beyond it shows.</summary>
    public const double Margin = 12;

    /// <summary>A stretch of the list's content, from its top.</summary>
    public readonly record struct Span(double Top, double Bottom)
    {
        public double Height => Bottom - Top;
    }

    /// <summary>A lit row, and the lit block it stands in, if any.</summary>
    public readonly record struct Row(Span Line, Span? Block = null);

    /// <param name="offset">How far the list is scrolled now.</param>
    /// <param name="viewport">How tall its view is.</param>
    /// <param name="scrollable">How far it can scroll at most (its content's height less the view's).</param>
    /// <param name="rows">The lit rows in it.</param>
    /// <returns>Where to scroll it to, or null when nothing moves.</returns>
    public static double? Offset(double offset, double viewport, double scrollable, IEnumerable<Row> rows)
    {
        if (viewport <= 0 || scrollable <= 0)
            return null;
        double? best = null;
        foreach (var row in rows)
        {
            var to = For(offset, viewport, scrollable, row);
            if (best is not { } b || Math.Abs(to - offset) < Math.Abs(b - offset))
                best = to;
        }
        return best is { } at && Math.Abs(at - offset) >= 0.5 ? at : null;
    }

    private static double For(double offset, double viewport, double scrollable, Row row)
    {
        var line = row.Line;
        // In view, or as tall as the view and filling it: nothing moves.
        if ((line.Top >= offset && line.Bottom <= offset + viewport) || (line.Top <= offset && line.Bottom >= offset + viewport))
            return offset;
        var room = viewport - 2 * Margin;
        var span = row.Block is { } block && block.Top <= line.Top && line.Bottom - block.Top <= room ? new Span(block.Top, line.Bottom) : line;
        var to = span.Top < offset || span.Height > room
            ? span.Top - Margin
            : span.Bottom + Margin - viewport;
        return Math.Clamp(to, 0, scrollable);
    }
}
