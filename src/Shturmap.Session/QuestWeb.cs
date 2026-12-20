using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>A quest in the web around the chosen one (docs/QUESTVIEW.md §5).</summary>
/// <param name="Depth">Its dependency step, ordered from needs above to what they open below.</param>
/// <param name="Needs">Every requirement it names, with the states it accepts and a reference the data lacks named by its
/// id; the accessible relationship text says them all, also those whose tiles aren't shown.</param>
/// <param name="LeadsTo">Every quest that needs it, in level order.</param>
public sealed record QuestWebTile(QuestRow Row, int Depth, IReadOnlyList<QuestLink> Needs, IReadOnlyList<QuestLink> LeadsTo)
{
    public string QuestId => Row.QuestId;
}

/// <summary>The web around one quest before it is laid out: each nonempty dependency step, top to bottom, its quests in level
/// order; nothing dropped or capped.</summary>
public sealed record QuestWebGraph(string Chosen, IReadOnlyList<QuestWebColumnTiles> Columns);

/// <summary>A depth's quests.</summary>
public sealed record QuestWebColumnTiles(int Depth, IReadOnlyList<QuestWebTile> Tiles);

/// <summary>A tile placed in the web's content, its top left corner in DIP.</summary>
public sealed record QuestWebPlaced(QuestWebTile Tile, double X, double Y)
{
    public string QuestId => Tile.QuestId;
}

/// <summary>A dependency step, its wrapped tiles and heading. More and MoreY stay zero: no tiles are hidden.</summary>
public sealed record QuestWebColumn(int Depth, double X, IReadOnlyList<QuestWebPlaced> Tiles, int More, double MoreY)
{
    public double HeadY { get; init; }
}

/// <summary>A line from a needed tile's foot centre to its needer's top centre.</summary>
/// <param name="Chosen">On the chosen quest's needs or opens paths.</param>
public sealed record QuestWebLine(string From, string To, double X1, double Y1, double X2, double Y2, bool Chosen)
{
    public double? Via { get; init; }
}

/// <summary>The web laid out in its viewport (docs/QUESTVIEW.md §5).</summary>
/// <param name="Width">The content's width: the viewport's; the columns that fit, never wider (owner, 2026-12-18).</param>
/// <param name="Height">The content's height: at least the viewport's.</param>
public sealed record QuestWebLayout(double Width, double Height, double ColumnWidth, double TileWidth, double TileHeight,
    IReadOnlyList<QuestWebColumn> Columns, IReadOnlyList<QuestWebLine> Lines)
{
    /// <summary>Every tile shown, step by step, in row order: the Tab order.</summary>
    public IEnumerable<QuestWebPlaced> Tiles => Columns.SelectMany(c => c.Tiles);
}

/// <summary>
/// A stable chapter graph, or a trader web gathered three needs back and two opens on (docs/QUESTVIEW.md §5).
/// Every gathered quest appears once, after its dependencies, with rows wrapping to the viewport. It reads the data and the states
/// the logs gave; it never writes a quest's state.
/// </summary>
public static class QuestWeb
{
    /// <summary>A tile's least height; the view measures every tile and uses the tallest.</summary>
    public const double TileHeight = 56;

    private const int Back = 3, On = 2;

    /// <summary>The web around <paramref name="chosen"/>, or null where the data has no such quest.</summary>
    /// <param name="story">The story chapters' progress from the player's screenshots: a story tile's state (§19).</param>
    public static QuestWebGraph? Build(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, string chosen, StoryView? story = null, QuestWebGraph? drawn = null)
    {
        if (!data.Tasks.ContainsKey(chosen))
            return null;
        quests = StoryProgress.WithActive(data, quests, story ?? StoryView.None);
        var retained = drawn is not null && drawn.Columns.SelectMany(c => c.Tiles).Any(t => t.QuestId == chosen)
            && drawn.Columns.SelectMany(c => c.Tiles).All(t => data.Tasks.ContainsKey(t.QuestId));
        var depth = retained ? drawn!.Columns.SelectMany(c => c.Tiles).ToDictionary(t => t.QuestId, t => t.Depth, StringComparer.Ordinal)
            : new Dictionary<string, int>(StringComparer.Ordinal) { [chosen] = 0 };
        var facts = QuestFacts.Of(data);
        var chapter = facts.Chapters.ContainsKey(chosen) ? chosen : facts.ChapterOf.GetValueOrDefault(chosen);
        if (!retained && chapter is not null)
        {
            // The chapter itself stays selectable, without inventing requirements between it and its parts.
            foreach (var id in facts.Chapters[chapter].Append(chapter))
                depth[id] = 0;
        }

        // What it needs: breadth first, so each quest stands at its shortest distance back; the visited ids end cycles and
        // repeated references. A reference the data lacks gets no tile: it stays a named need (§5).
        var queue = new Queue<string>(!retained && chapter is null ? [chosen] : []);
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
        if (!retained && chapter is null)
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

        if (!retained)
        {
            // Gathering uses distance limits; placement follows every dependency among the gathered quests.
            var steps = new Dictionary<string, int>(StringComparer.Ordinal);
            var visiting = new HashSet<string>(StringComparer.Ordinal);
            int Step(string id)
            {
                if (steps.TryGetValue(id, out var known))
                    return known;
                if (!visiting.Add(id))
                    return 0;
                var step = (data.Tasks[id].TaskRequirements ?? []).Where(r => depth.ContainsKey(r.Task))
                    .Select(r => Step(r.Task) + 1).DefaultIfEmpty(0).Max();
                visiting.Remove(id);
                return steps[id] = step;
            }
            foreach (var id in depth.Keys)
                Step(id);
            var origin = steps[chosen];
            foreach (var id in depth.Keys.ToList())
                depth[id] = steps[id] - origin;
        }

        QuestWebTile Tile(QuestRow row) => new(row, depth[row.QuestId],
            (data.Tasks[row.QuestId].TaskRequirements ?? []).Select(r => QuestList.Need(data, quests, r, data.Tasks[row.QuestId], story)).ToList(),
            QuestList.ByLevel(data, leads[row.QuestId].Select(id => QuestList.Row(data, quests, data.Tasks[id], story)))
                .Select(r => new QuestLink(r.QuestId, r.Name, r.Kind, r.Mark)).ToList());

        if (retained)
            return new QuestWebGraph(chosen, drawn!.Columns.Select(c => c with
            {
                Tiles = c.Tiles.Select(t => Tile(QuestList.Row(data, quests, data.Tasks[t.QuestId], story))).ToList(),
            }).ToList());

        // Within a depth, level order then the catalogue's (the list's order, §3).
        var columns = depth.GroupBy(d => d.Value).OrderBy(g => g.Key)
            .Select(g => new QuestWebColumnTiles(g.Key,
                QuestList.ByLevel(data, data.Tasks.Values.Where(t => depth.GetValueOrDefault(t.Id, int.MinValue) == g.Key).Select(t => QuestList.Row(data, quests, t, story)))
                    .Select(Tile).ToList()))
            .ToList();
        return new QuestWebGraph(chosen, columns);
    }

    /// <summary>Retain the drawn graph when the next choice is already in it; refresh available tile facts.</summary>
    public static QuestWebGraph Select(QuestWebGraph? drawn, QuestWebGraph next)
    {
        if (drawn is null || !drawn.Columns.SelectMany(c => c.Tiles).Any(t => t.QuestId == next.Chosen))
            return next;
        var fresh = next.Columns.SelectMany(c => c.Tiles).ToDictionary(t => t.QuestId, StringComparer.Ordinal);
        return drawn with
        {
            Chosen = next.Chosen,
            Columns = drawn.Columns.Select(c => c with
            {
                Tiles = c.Tiles.Select(t => fresh.TryGetValue(t.QuestId, out var updated) ? updated with { Depth = t.Depth } : t).ToList(),
            }).ToList(),
        };
    }

    /// <summary>All drawn ancestors and descendants of the chosen quest, without lighting sibling branches.</summary>
    public static IReadOnlySet<string> Paths(QuestWebGraph graph)
    {
        var (needs, opens) = PathsOf(graph);
        needs.UnionWith(opens);
        return needs;
    }

    private static (HashSet<string> Needs, HashSet<string> Opens) PathsOf(QuestWebGraph graph)
    {
        var tiles = graph.Columns.SelectMany(c => c.Tiles).ToDictionary(t => t.QuestId, StringComparer.Ordinal);
        HashSet<string> Walk(bool back)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var pending = new Stack<string>([graph.Chosen]);
            while (pending.TryPop(out var id))
            {
                if (!tiles.TryGetValue(id, out var tile) || !seen.Add(id))
                    continue;
                foreach (var link in back ? tile.Needs : tile.LeadsTo)
                    pending.Push(link.QuestId);
            }
            return seen;
        }
        return (Walk(true), Walk(false));
    }

    /// <summary>The web in downward steps with rows wrapping to the viewport, using the goal graph's layout.</summary>
    public static QuestWebLayout Lay(QuestWebGraph graph, double width, double height, double tileHeight = TileHeight)
    {
        var tiles = graph.Columns.SelectMany(c => c.Tiles).ToList();
        var edges = tiles.SelectMany(t => t.Needs.Select(n => new QuestGraphEdge(n.QuestId, t.QuestId, false, false)))
            .DistinctBy(e => (e.From, e.To)).ToList();
        var goal = new QuestGoalGraph("", false, tiles.Count, 0, false, 0, 0, graph.Chosen, false,
            tiles.Select(t => new QuestGraphTile(t.Row, t.Depth, "", false, t.Needs, t.LeadsTo)).ToList(), edges);
        var placed = QuestAnswers.Lay(goal, width, tileHeight);
        var byId = tiles.ToDictionary(t => t.QuestId, StringComparer.Ordinal);
        var columns = graph.Columns.Select((c, i) => new QuestWebColumn(c.Depth, Math.Min(QuestAnswers.InsetLeft, Math.Max(0, width - 1)),
            placed.Tiles.Where(t => t.Tile.Step == c.Depth).Select(t => new QuestWebPlaced(byId[t.QuestId], t.X, t.Y)).ToList(), 0, 0)
        {
            HeadY = placed.Heads[i].Y,
        }).ToList();
        var layout = new QuestWebLayout(width, Math.Max(height, placed.Height), placed.TileWidth + QuestAnswers.Across,
            placed.TileWidth, placed.TileHeight, columns,
            placed.Lines.Select(l => new QuestWebLine(l.From, l.To, l.X1, l.Y1, l.X2, l.Y2, false) { Via = l.Via }).ToList());
        return Highlight(layout, graph);
    }

    /// <summary>Move only path highlights, keeping every coordinate from the drawn layout.</summary>
    public static QuestWebLayout Highlight(QuestWebLayout layout, QuestWebGraph graph)
    {
        var (needs, opens) = PathsOf(graph);
        return layout with
        {
            Lines = layout.Lines.Select(l => l with
            {
                Chosen = needs.Contains(l.From) && needs.Contains(l.To) || opens.Contains(l.From) && opens.Contains(l.To),
            }).ToList(),
        };
    }

    /// <summary>The first drawing may bring its choice into view; selection within it preserves the scroll.</summary>
    public static (double X, double Y) Centre(QuestWebLayout layout, string chosen, double width, double height)
    {
        if (layout.Tiles.FirstOrDefault(p => p.QuestId == chosen) is not { } tile)
            return (0, 0);
        var y = tile.Y + layout.TileHeight > height ? Math.Clamp(tile.Y + layout.TileHeight / 2 - height / 2, 0, Math.Max(0, layout.Height - height)) : 0;
        return (0, y);
    }

    // For each quest, the quests that need it, in the catalogue's order.
    private static ILookup<string, string> LeadsTo(GameData data) =>
        data.Tasks.Values
            .SelectMany(t => (t.TaskRequirements ?? []).Select(r => r.Task).Distinct(StringComparer.Ordinal).Select(need => (need, t.Id)))
            .ToLookup(x => x.need, x => x.Id, StringComparer.Ordinal);
}
