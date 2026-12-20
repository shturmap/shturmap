using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>A quest in the web around the chosen one (docs/QUESTVIEW.md §5).</summary>
/// <param name="Depth">Its column: −3 … −1 what the chosen quest needs, 0 the chosen quest, 1 and 2 what it leads to.</param>
/// <param name="Needs">Every requirement it names, with the states it accepts and a reference the data lacks named by its
/// id; the accessible relationship text says them all, also those whose tiles aren't shown.</param>
/// <param name="LeadsTo">Every quest that needs it, in level order.</param>
public sealed record QuestWebTile(QuestRow Row, int Depth, IReadOnlyList<QuestLink> Needs, IReadOnlyList<QuestLink> LeadsTo)
{
    public string QuestId => Row.QuestId;
}

/// <summary>The web around one quest before it is laid out: each nonempty depth, left to right, its quests in level
/// order; nothing dropped or capped yet.</summary>
public sealed record QuestWebGraph(string Chosen, IReadOnlyList<QuestWebColumnTiles> Columns);

/// <summary>A depth's quests.</summary>
public sealed record QuestWebColumnTiles(int Depth, IReadOnlyList<QuestWebTile> Tiles);

/// <summary>A tile placed in the web's content, its top left corner in DIP.</summary>
public sealed record QuestWebPlaced(QuestWebTile Tile, double X, double Y)
{
    public string QuestId => Tile.QuestId;
}

/// <summary>A column as laid out: its left edge (where its head stands), its tiles, and the "+ n more" summary in its last
/// slot where the column held more than its capacity.</summary>
/// <param name="More">How many quests the summary stands for; 0 with no summary.</param>
/// <param name="MoreY">The summary's top.</param>
public sealed record QuestWebColumn(int Depth, double X, IReadOnlyList<QuestWebPlaced> Tiles, int More, double MoreY);

/// <summary>A line from a quest needed (the tile's right middle) to the quest that needs it (the left middle).</summary>
/// <param name="Chosen">It runs to or from the chosen quest: Amber, 2.5 DIP; else LineStrong, 1.5 DIP.</param>
public sealed record QuestWebLine(string From, string To, double X1, double Y1, double X2, double Y2, bool Chosen);

/// <summary>The web laid out in its viewport (docs/QUESTVIEW.md §5).</summary>
/// <param name="Width">The content's width: the viewport's; the columns that fit, never wider (owner, 2026-12-18).</param>
/// <param name="Height">The content's height: at least the viewport's.</param>
public sealed record QuestWebLayout(double Width, double Height, double ColumnWidth, double TileWidth, double TileHeight,
    IReadOnlyList<QuestWebColumn> Columns, IReadOnlyList<QuestWebLine> Lines)
{
    /// <summary>Every tile shown, column by column, top to bottom: the Tab order.</summary>
    public IEnumerable<QuestWebPlaced> Tiles => Columns.SelectMany(c => c.Tiles);
}

/// <summary>
/// The web around one quest (docs/QUESTVIEW.md §5): what it needs up to three steps back, what it leads to up to two
/// steps on, each quest once at its shortest distance, and how it lays out in a viewport. It reads the data and the states
/// the logs gave; it never writes a quest's state.
/// </summary>
public static class QuestWeb
{
    /// <summary>The columns' heads stand this far down (§5).</summary>
    public const double HeadTop = 8;

    /// <summary>The narrowest column, and the widest; columns are counted at <see cref="BudgetColumn"/> each.</summary>
    public const double MinColumn = 150, MaxColumn = 240, BudgetColumn = 200;

    /// <summary>A tile is this much narrower than its column.</summary>
    public const double TileInset = 30;

    /// <summary>A tile's least height at 100 % text; a web measures its tallest tile and uses that.</summary>
    public const double TileHeight = 56;

    /// <summary>Between tiles in a column.</summary>
    public const double Gap = 8;

    /// <summary>A column's top stands at least this far down, under its head.</summary>
    public const double ColumnTop = 32;

    /// <summary>The "+ n more" summary's height.</summary>
    public const double MoreHeight = 28;

    /// <summary>Below the lowest column, where the content is taller than its viewport (build ruling, §5).</summary>
    public const double Foot = 16;

    /// <summary>A line's bends stand halfway, at least this far out from its ends.</summary>
    public const double Bend = 12;

    private const int Back = 3, On = 2;

    /// <summary>The web around <paramref name="chosen"/>, or null where the data has no such quest.</summary>
    /// <param name="story">The story chapters' progress from the player's screenshots: a story tile's state (§19).</param>
    public static QuestWebGraph? Build(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, string chosen, StoryView? story = null)
    {
        if (!data.Tasks.ContainsKey(chosen))
            return null;
        quests = StoryProgress.WithActive(data, quests, story ?? StoryView.None);
        var depth = new Dictionary<string, int>(StringComparer.Ordinal) { [chosen] = 0 };

        // What it needs: breadth first, so each quest stands at its shortest distance back; the visited ids end cycles and
        // repeated references. A reference the data lacks gets no tile: it stays a named need (§5).
        var queue = new Queue<string>([chosen]);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            if (depth[at] <= -Back)
                continue;
            foreach (var need in data.Tasks[at].TaskRequirements ?? [])
            {
                if (data.Tasks.ContainsKey(need.Task) && depth.TryAdd(need.Task, depth[at] - 1))
                    queue.Enqueue(need.Task);
            }
        }

        // What it leads to: the quests that need it, at their shortest distance on; one already placed stays where it is.
        var leads = LeadsTo(data);
        var on = new Dictionary<string, int>(StringComparer.Ordinal) { [chosen] = 0 };
        queue.Enqueue(chosen);
        while (queue.Count > 0)
        {
            var at = queue.Dequeue();
            if (on[at] >= On)
                continue;
            foreach (var next in leads[at])
            {
                if (on.TryAdd(next, on[at] + 1))
                {
                    depth.TryAdd(next, on[at] + 1);
                    queue.Enqueue(next);
                }
            }
        }

        QuestWebTile Tile(QuestRow row) => new(row, depth[row.QuestId],
            (data.Tasks[row.QuestId].TaskRequirements ?? []).Select(r => QuestList.Need(data, quests, r, data.Tasks[row.QuestId], story)).ToList(),
            QuestList.ByLevel(data, leads[row.QuestId].Select(id => QuestList.Row(data, quests, data.Tasks[id], story)))
                .Select(r => new QuestLink(r.QuestId, r.Name, r.Kind, r.Mark)).ToList());

        // Within a depth, level order then the catalogue's (the list's order, §3).
        var columns = depth.GroupBy(d => d.Value).OrderBy(g => g.Key)
            .Select(g => new QuestWebColumnTiles(g.Key,
                QuestList.ByLevel(data, data.Tasks.Values.Where(t => depth.GetValueOrDefault(t.Id, int.MinValue) == g.Key).Select(t => QuestList.Row(data, quests, t, story)))
                    .Select(Tile).ToList()))
            .ToList();
        return new QuestWebGraph(chosen, columns);
    }

    /// <summary>
    /// How many columns stand side by side in a viewport <paramref name="width"/> wide, never scrolling sideways (owner,
    /// 2026-12-18): ⌊(width − 20) / 200⌋, at least three where three fit at 150 DIP (width ≥ 470), otherwise as many as
    /// fit at 150 DIP, at least one (§5).
    /// </summary>
    public static int Budget(double width)
    {
        var columns = (int)Math.Floor((width - 20) / BudgetColumn);
        if (columns >= 3)
            return columns;
        return width >= 20 + 3 * MinColumn ? 3 : Math.Max(1, (int)Math.Floor((width - 20) / MinColumn));
    }

    /// <summary>
    /// The columns that stand side by side in a viewport <paramref name="width"/> wide (<see cref="Budget"/>), never more
    /// than there are; the farthest go first, the farther of the two ends, at an equal distance the left one (§5).
    /// </summary>
    public static IReadOnlyList<QuestWebColumnTiles> Kept(QuestWebGraph graph, double width)
    {
        var budget = Budget(width);
        var kept = graph.Columns.ToList();
        while (kept.Count > budget)
        {
            var (left, right) = (kept[0], kept[^1]);
            if (-left.Depth >= right.Depth && left.Depth != 0)
                kept.RemoveAt(0);
            else
                kept.RemoveAt(kept.Count - 1);
        }
        return kept;
    }

    /// <summary>A column's width: clamp(150, (width − 20) / columns, 240), so the columns always fit.</summary>
    public static double ColumnWidth(double width, int columns) =>
        Math.Clamp((width - 20) / Math.Max(1, columns), MinColumn, MaxColumn);

    /// <summary>How many slots a column has: max(3, ⌊(height − 40) / (tile + 8)⌋).</summary>
    public static int Capacity(double height, double tileHeight) =>
        Math.Max(3, (int)Math.Floor((height - 40) / (tileHeight + Gap)));

    /// <summary>
    /// The web laid out in a viewport of <paramref name="width"/> × <paramref name="height"/> DIP with tiles
    /// <paramref name="tileHeight"/> high (the tallest the web's tiles need, at least 56): the columns that fit, centred,
    /// each centred in height with its top at least 32 down; a column over its capacity shows capacity − 1 tiles and a
    /// "+ n more" summary in its last slot; lines only between tiles shown (§5).
    /// </summary>
    public static QuestWebLayout Lay(QuestWebGraph graph, double width, double height, double tileHeight = TileHeight)
    {
        tileHeight = Math.Max(TileHeight, tileHeight);
        var kept = Kept(graph, width);
        var columnWidth = ColumnWidth(width, kept.Count);
        // The columns centred; they fit the width, which the content never exceeds but in a place under 170 DIP.
        var left = Math.Max(10, (width - kept.Count * columnWidth) / 2);
        var contentWidth = Math.Max(width, 2 * left + kept.Count * columnWidth);
        var capacity = Capacity(height, tileHeight);

        var columns = new List<QuestWebColumn>();
        var bottom = 0.0;
        for (var i = 0; i < kept.Count; i++)
        {
            var column = kept[i];
            var shown = column.Tiles.Count > capacity ? capacity - 1 : column.Tiles.Count;
            var more = column.Tiles.Count - shown;
            var columnHeight = shown * tileHeight + Math.Max(0, shown - 1) * Gap + (more > 0 ? Gap + MoreHeight : 0);
            var top = Math.Max(ColumnTop, (height - columnHeight) / 2);
            var x = left + i * columnWidth;
            var placed = column.Tiles.Take(shown).Select((t, k) => new QuestWebPlaced(t, x + TileInset / 2, top + k * (tileHeight + Gap))).ToList();
            columns.Add(new QuestWebColumn(column.Depth, x, placed, more, more > 0 ? top + shown * (tileHeight + Gap) : 0));
            bottom = Math.Max(bottom, top + columnHeight);
        }
        var contentHeight = Math.Max(height, bottom + Foot);

        // Lines between tiles shown, from what is needed to what needs it, where the needed one stands in a column to the
        // left (a need within one column or to the right is said in the tile's relationships, not drawn; build ruling).
        var tileWidth = columnWidth - TileInset;
        var where = columns.SelectMany(c => c.Tiles).ToDictionary(p => p.QuestId, StringComparer.Ordinal);
        var lines = new List<QuestWebLine>();
        foreach (var to in columns.SelectMany(c => c.Tiles))
        {
            foreach (var need in to.Tile.Needs)
            {
                if (!where.TryGetValue(need.QuestId, out var from) || from.Tile.Depth >= to.Tile.Depth)
                    continue;
                lines.Add(new QuestWebLine(from.QuestId, to.QuestId, from.X + tileWidth, from.Y + tileHeight / 2, to.X, to.Y + tileHeight / 2,
                    from.QuestId == graph.Chosen || to.QuestId == graph.Chosen));
            }
        }
        return new QuestWebLayout(contentWidth, contentHeight, columnWidth, tileWidth, tileHeight, columns, lines.DistinctBy(l => (l.From, l.To)).ToList());
    }

    /// <summary>
    /// Where the viewport scrolls to show the chosen quest: in the middle where it would stand below the fold; else at the
    /// start (§5). The web never scrolls sideways but in a place too narrow for one column.
    /// </summary>
    public static (double X, double Y) Centre(QuestWebLayout layout, string chosen, double width, double height)
    {
        if (layout.Tiles.FirstOrDefault(p => p.QuestId == chosen) is not { } tile)
            return (0, 0);
        var x = layout.Width > width ? Math.Clamp(tile.X + layout.TileWidth / 2 - width / 2, 0, layout.Width - width) : 0;
        var y = tile.Y + layout.TileHeight > height ? Math.Clamp(tile.Y + layout.TileHeight / 2 - height / 2, 0, layout.Height - height) : 0;
        return (x, y);
    }

    /// <summary>A line's curve: a cubic whose bends stand halfway between its ends, at least 12 DIP out (§5).</summary>
    public static (double C1X, double C2X) Bends(QuestWebLine line)
    {
        var half = Math.Max(Bend, (line.X2 - line.X1) / 2);
        return (line.X1 + half, line.X2 - half);
    }

    // For each quest, the quests that need it, in the catalogue's order.
    private static ILookup<string, string> LeadsTo(GameData data) =>
        data.Tasks.Values
            .SelectMany(t => (t.TaskRequirements ?? []).Select(r => r.Task).Distinct(StringComparer.Ordinal).Select(need => (need, t.Id)))
            .ToLookup(x => x.need, x => x.Id, StringComparer.Ordinal);
}
