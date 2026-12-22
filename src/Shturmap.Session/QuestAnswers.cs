using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>The quest view's questions (docs/QUESTVIEW.md §6).</summary>
public enum QuestQuestion
{
    /// <summary>What do I still need? for a quest.</summary>
    Needs,

    /// <summary>What does it open? for a quest.</summary>
    Opens,

    /// <summary>What's left? on Kappa's goal row: the quest that gives the container.</summary>
    Kappa,

    /// <summary>What do I still need? on an unlock's row: the quest that unlocks it.</summary>
    Unlock,

    /// <summary>The way to an ending of a story chapter: its card, its row or its box clicked (§21).</summary>
    Ending,
}

/// <summary>A question asked: what it asks and the quest it is about (for Kappa the quest that gives the container, for
/// an unlock the quest that unlocks it, for an ending its story chapter).</summary>
/// <param name="Ending">The ending's id in the chapter's record.</param>
public sealed record QuestAsk(QuestQuestion Question, string QuestId, QuestUnlock? Unlock = null, string? Ending = null)
{
    public static QuestAsk To(string chapter, string ending) => new(QuestQuestion.Ending, chapter, Ending: ending);

    public static QuestAsk Needs(string questId) => new(QuestQuestion.Needs, questId);

    public static QuestAsk Opens(string questId) => new(QuestQuestion.Opens, questId);

    public static QuestAsk Kappa(string goalId) => new(QuestQuestion.Kappa, goalId);

    public static QuestAsk For(QuestUnlock unlock) => new(QuestQuestion.Unlock, unlock.QuestId, unlock);
}

/// <summary>A row of an answer (§6, *Rows*): the list's row with its lines under the name.</summary>
/// <param name="Step">Its step: zero with no need in the answer, else one more than its greatest need's.</param>
/// <param name="Meta">"Prapor · 15 · Not seen yet".</param>
/// <param name="OnChain">On the longest remaining chain: "Longest chain" under the meta, the bar at its left.</param>
/// <param name="Gates">"Needs Debut done, level 15", "Could start · needs level 42", "Already active", … or null.</param>
/// <param name="StateNeeds">The needs the logs can't show, each a line of its own under STATE NEED.</param>
public sealed record QuestAnswerRow(QuestRow Row, int Step, string Meta, bool OnChain, string? Gates, IReadOnlyList<string> StateNeeds)
{
    public string QuestId => Row.QuestId;
}

/// <summary>A group of an answer: its id (stable whatever the language, §12, *Row identity*), its head and its rows. A
/// <paramref name="Sub"/> group is a route under One of these, its head the route's deciding condition.</summary>
public sealed record QuestAnswerGroup(string Id, string Head, IReadOnlyList<QuestAnswerRow> Rows, bool Sub = false);

/// <summary>A tile of the goal graph (§6): §5's tile, its state on a line of its own.</summary>
/// <param name="State">"Not seen yet", "Active · state need", "Not seen yet · If Hot Wheels is done".</param>
public sealed record QuestGraphTile(QuestRow Row, int Step, string State, bool OnChain, IReadOnlyList<QuestLink> Needs, IReadOnlyList<QuestLink> LeadsTo)
{
    public string QuestId => Row.QuestId;
}

/// <summary>A line of the goal graph from a quest needed to the quest that needs it.</summary>
/// <param name="Dashed">A need for an active or failed state, or a route's line into the quest where the routes join.</param>
public sealed record QuestGraphEdge(string From, string To, bool OnChain, bool Dashed);

/// <summary>The goal graph of an answer (§6), before it is laid out: the quests shown (done ones folded unless shown),
/// each at its step, and the lines between them.</summary>
/// <param name="Straight">Every quest needs at most one other and leads to at most one other: no graph, the small web.</param>
/// <param name="Count">How many quests the answer holds, the goal included: "All 13 are in order in the list".</param>
/// <param name="Chain">The longest remaining chain's length in quests not done.</param>
/// <param name="StateNeeds">A quest here needs another active or failed, which the logs don't show.</param>
/// <param name="DoneHidden">The answer's done quests folded out of the graph (0 when shown or none).</param>
/// <param name="DoneCount">The answer's done quests that fold.</param>
/// <param name="Goal">The goal's tile (Go to goal →), or for what a quest opens the chosen quest's.</param>
/// <param name="GoalStep">Whether the last step is the goal's: "Step {n} · The goal".</param>
public sealed record QuestGoalGraph(string Title, bool Straight, int Count, int Chain, bool StateNeeds, int DoneHidden, int DoneCount, string Goal,
    bool GoalStep, IReadOnlyList<QuestGraphTile> Tiles, IReadOnlyList<QuestGraphEdge> Edges);

/// <summary>An answer (§6): its header, its groups and notes, and its goal graph.</summary>
/// <param name="Title">"Before Debut", "What Debut opens", "To Kappa", "To unlock AK-74N".</param>
/// <param name="Count">"12 quests with unmet conditions", "3 quests left", "26 follow-ups · 1 direct, 25 later".</param>
/// <param name="Nothing">Nothing left: "No unmet quest conditions." under the header, and no graph.</param>
/// <param name="Later">What a quest opens: how many later quests fold under Show {n} later quests.</param>
public sealed record QuestAnswer(QuestAsk Ask, string Title, string Count, IReadOnlyList<QuestAnswerGroup> Groups, IReadOnlyList<string> Notes,
    bool Nothing, int Later, bool LaterShown, QuestGoalGraph Graph)
{
    /// <summary>The quests standing as rows: the details then say only that its needs are in the list (§7).</summary>
    public IReadOnlySet<string> Quests { get; init; } = new HashSet<string>();

    /// <summary>The quests on the longest remaining chain.</summary>
    public IReadOnlySet<string> Chain { get; init; } = new HashSet<string>();

    /// <summary>The way to an ending: how many of its rows are done, under "{n} done · Show"; 0 for none.</summary>
    public int Done { get; init; }

    public bool DoneShown { get; init; }
}

/// <summary>
/// The quest view's answers and goal graph (docs/QUESTVIEW.md §6; owner, 2026-12-18): a question turns the list into its
/// complete answer, independent of every filter, and a goal graph explains one that branches or joins. It reads the data
/// and the states the logs gave; it never writes a quest's state, and level and loyalty are facts on rows, never a verdict.
/// </summary>
public static class QuestAnswers
{
    /// <summary>The group ids (§12, *Row identity*).</summary>
    public const string Now = "answer:now", OtherState = "answer:state", After = "answer:after", RoutesGroup = "answer:routes", Goal = "answer:goal",
        Direct = "answer:direct", LaterGroup = "answer:later";

    /// <summary>The answer to a question, or null where the data has no such quest.</summary>
    /// <param name="laterShown">What a quest opens: its later quests unfolded.</param>
    /// <param name="doneShown">The graph draws the answer's done quests in place.</param>
    /// <param name="story">The story chapters' progress from the player's screenshots (§19): a story need's row and tile
    /// carry its line; null as with none read.</param>
    public static QuestAnswer? Build(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, QuestAsk ask, bool laterShown = false, bool doneShown = false,
        StoryView? story = null)
    {
        if (!data.Tasks.ContainsKey(ask.QuestId))
            return null;
        if (ask.Question == QuestQuestion.Ending)
            return EndingsList.Answer(StoryPath.Of(data, story ?? StoryView.None, quests, ask.QuestId), ask, doneShown);
        quests = StoryProgress.WithActive(data, quests, story ?? StoryView.None);
        return ask.Question == QuestQuestion.Opens ? new Walk(data, quests, ask, story).Opens(laterShown, doneShown) : new Walk(data, quests, ask, story).Needs(doneShown);
    }

    // ---- the goal graph laid out ----

    /// <summary>The graph's inset at the left, and at the right (a scroll bar's room).</summary>
    public const double InsetLeft = 18, InsetRight = 36;

    /// <summary>A step's head, between tiles across, between rows of a step, after a step, above the first head.</summary>
    public const double HeadHeight = 28, Across = 20, RowGap = 14, StepGap = 36, Top = 12;

    /// <summary>A tile's least height and greatest width.</summary>
    public const double TileHeight = 56, MaxTile = 260;

    /// <summary>
    /// The graph top to bottom, fitting <paramref name="width"/> (owner, 2026-12-18; build ruling from the mock-up): per
    /// step a head, then its tiles across in rows; with aw the width less 18 DIP at the left and 36 at the right, tiles per
    /// row min(⌊(aw + 20) / 200⌋, the widest step), at least one, each min(260, ⌊(aw − 20 × (perRow − 1)) / perRow⌋) wide;
    /// 20 DIP across, 14 between a step's rows, 36 after a step. Lines from a tile's foot centre to the next one's top
    /// centre. Nothing is wider than the width.
    /// </summary>
    public static QuestGraphLayout Lay(QuestGoalGraph graph, double width, double tileHeight = TileHeight)
    {
        tileHeight = Math.Max(TileHeight, tileHeight);
        var left = Math.Min(InsetLeft, Math.Max(0, width - 1));
        var right = Math.Min(InsetRight, Math.Max(0, width - left - 1));
        var aw = Math.Max(1, width - left - right);
        var steps = graph.Tiles.GroupBy(t => t.Step).OrderBy(g => g.Key).Select(g => g.ToList()).ToList();
        var widest = steps.Count == 0 ? 1 : steps.Max(s => s.Count);
        var perRow = Math.Max(1, Math.Min((int)Math.Floor((aw + Across) / 200), widest));
        var tileWidth = Math.Max(1, Math.Min(MaxTile, Math.Floor((aw - Across * (perRow - 1)) / perRow)));

        var heads = new List<QuestGraphHead>();
        var placed = new List<QuestGraphPlaced>();
        var y = Top;
        for (var s = 0; s < steps.Count; s++)
        {
            heads.Add(new QuestGraphHead(s, y));
            y += HeadHeight;
            var tiles = steps[s];
            for (var i = 0; i < tiles.Count; i++)
            {
                var (row, column) = (i / perRow, i % perRow);
                placed.Add(new QuestGraphPlaced(tiles[i], left + column * (tileWidth + Across), y + row * (tileHeight + RowGap)));
            }
            var rows = (tiles.Count + perRow - 1) / perRow;
            y += rows * tileHeight + Math.Max(0, rows - 1) * RowGap + StepGap;
        }
        var height = steps.Count == 0 ? 0 : y - StepGap + 16;

        var where = placed.ToDictionary(p => p.QuestId, StringComparer.Ordinal);
        var lines = new List<QuestGraphLine>();
        foreach (var edge in graph.Edges)
        {
            if (!where.TryGetValue(edge.From, out var from) || !where.TryGetValue(edge.To, out var to))
                continue;
            var (x1, y1, x2, y2) = (from.X + tileWidth / 2, from.Y + tileHeight, to.X + tileWidth / 2, to.Y);
            // A line whose course would pass behind a tile between its ends runs in the nearest gap between columns
            // instead (build ruling, 2026-12-19): no line reads as passing through a quest it doesn't need.
            var crosses = placed.Any(p => p != from && p != to && p.Y < y2 && p.Y + tileHeight > y1
                && p.X < Math.Max(x1, x2) && p.X + tileWidth > Math.Min(x1, x2));
            lines.Add(new QuestGraphLine(edge.From, edge.To, x1, y1, x2, y2, edge.OnChain, edge.Dashed,
                crosses ? Math.Clamp(Gutter(x1, x2, perRow, tileWidth), 0, width) : null));
        }
        return new QuestGraphLayout(Math.Min(width, left + perRow * tileWidth + (perRow - 1) * Across + right), height, tileWidth, tileHeight,
            perRow, heads, placed, lines);
    }

    // The gap between columns nearest both ends of a line: at the tiles' left, between two columns, or at their right.
    private static double Gutter(double x1, double x2, int perRow, double tileWidth) =>
        Enumerable.Range(0, perRow + 1)
            .Select(k => k == 0 ? InsetLeft / 2 : InsetLeft + k * (tileWidth + Across) - Across / 2)
            .MinBy(g => Math.Abs(g - x1) + Math.Abs(g - x2));

    // ---- the walk ----

    private sealed record Edge(string Needer, string Needed, IReadOnlyList<string> Statuses, bool Met, bool StateNeed);

    private sealed class Walk(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, QuestAsk ask, StoryView? story)
    {
        private readonly QuestFacts _facts = QuestFacts.Of(data);
        private readonly Dictionary<string, QuestRow> _rows = new(StringComparer.Ordinal);

        // A quest the log shows active (or not seen) while a quest that needs it completed is done or active counts as
        // done here, labelled as such (build ruling, 2026-12-18).
        private readonly IReadOnlySet<string> _later = QuestList.DoneByLater(data, quests);

        // The quests of a route the log has closed: what needs them counts that need as met.
        private IReadOnlySet<string> _closed = new HashSet<string>();

        private QuestRow Row(string id)
        {
            if (_rows.TryGetValue(id, out var row))
                return row;
            row = QuestList.Row(data, quests, data.Tasks[id], story);
            if (_later.Contains(id))
                row = row with { Mark = QuestMark.Done, DoneByLater = true };
            _rows[id] = row;
            // Not seen yet, but every quest need met as the answer counts them: it could start.
            if (row.Mark == QuestMark.NotSeen && (data.Tasks[id].TaskRequirements ?? []).All(Met))
                _rows[id] = row = row with { Mark = QuestMark.CouldStart };
            return row;
        }

        // A need met by the states the answer counts (a quest done because a later one shows it included), or one for a
        // quest of a closed route.
        private bool Met(ApiTaskRequirement r) =>
            data.Tasks.ContainsKey(r.Task) && (_closed.Contains(r.Task) || r.Status is { Count: > 0 } statuses && statuses.Any(s => QuestList.Accepts(s, Mark(r.Task))));

        private QuestMark Mark(string id) => Row(id).Mark;

        private string Name(string id) => Row(id).Name;

        // A need for a quest to be active or failed, not done: the logs can't show it once the quest moves on (§6).
        private static bool IsStateNeed(IReadOnlyList<string>? statuses) =>
            statuses is { Count: > 0 } && statuses.All(s => s.Equals("active", StringComparison.OrdinalIgnoreCase) || s.Equals("failed", StringComparison.OrdinalIgnoreCase));

        // Every need among the answer's quests: the steps and the graph follow them, met or not.
        private List<Edge> Edges(IReadOnlySet<string> nodes) =>
            nodes.SelectMany(n => (data.Tasks[n].TaskRequirements ?? [])
                    .Where(r => nodes.Contains(r.Task) && r.Task != n)
                    .Select(r => new Edge(n, r.Task, r.Status ?? [], Met(r), IsStateNeed(r.Status))))
                .DistinctBy(e => (e.Needer, e.Needed))
                .ToList();

        // ---- what a quest still needs, Kappa, an unlock ----

        public QuestAnswer Needs(bool doneShown)
        {
            var goal = ask.QuestId;
            var kappa = ask.Question == QuestQuestion.Kappa;
            // Back from the goal, every quest with an unmet condition, followed through their own unmet conditions; a
            // met condition ends the walk; a need the data lacks stays a named need on its row (§6). Kappa: also the part
            // of its 1.0 set not done that the walk didn't reach because a need accepts its state.
            HashSet<string> Back(IReadOnlySet<string> left)
            {
                var found = new HashSet<string>(StringComparer.Ordinal) { goal };
                var queue = new Queue<string>([goal]);
                while (queue.Count > 0)
                {
                    var at = queue.Dequeue();
                    foreach (var r in data.Tasks[at].TaskRequirements ?? [])
                    {
                        if (data.Tasks.ContainsKey(r.Task) && !left.Contains(r.Task) && !Met(r) && found.Add(r.Task))
                            queue.Enqueue(r.Task);
                    }
                }
                if (kappa)
                    found.UnionWith(_facts.Kappa.Where(id => Mark(id) != QuestMark.Done && !left.Contains(id)));
                if (kappa && Mark(goal) == QuestMark.Done && found.Count == 1)
                    found.Clear();
                return found;
            }
            var nodes = Back(new HashSet<string>());
            var edges = Edges(nodes);
            var routes = Routes(nodes, edges);
            // A route the log has already closed (its deciding quest done, or failed, the other way) leaves the answer
            // with what only it needed (build ruling, 2026-12-18).
            if (routes is { Closed: { } closed })
            {
                _closed = closed;
                nodes = Back(closed);
                edges = Edges(nodes);
                routes = null;
            }
            var steps = Steps(nodes, edges);
            var order = Order(nodes, steps);

            // The shorter route counts; the chain is measured on it (ties: the first).
            var (shorter, longer) = routes is null ? (null, null)
                : routes.A.Count <= routes.B.Count ? (routes.A, routes.B) : (routes.B, routes.A);
            var chain = Chain(nodes.Where(n => longer?.Contains(n) != true).ToHashSet(StringComparer.Ordinal), edges, order, end: goal);

            var counted = kappa ? nodes.Where(n => Mark(n) != QuestMark.Done).ToList() : nodes.Where(n => n != goal).ToList();
            var other = longer is null ? 0 : counted.Count(n => shorter!.Contains(n) is false);
            var count = counted.Count(n => longer?.Contains(n) != true);
            var nothing = count == 0;
            var countText = kappa
                ? routes is null ? SessionTexts.QuestViewAnswerLeft(count: count) : SessionTexts.QuestViewAnswerLeftRoutes(count: count, other: other)
                : routes is null ? SessionTexts.QuestViewAnswerUnmet(count: count) : SessionTexts.QuestViewAnswerUnmetRoutes(count: count, other: other);

            // The rows: steps, the routes under One of these, the goal last.
            var answerRows = nodes.ToDictionary(n => n, n => AnswerRow(n, steps[n], chain.Contains(n), edges, nodes, chosen: null), StringComparer.Ordinal);
            var groups = new List<QuestAnswerGroup>();
            var routed = routes is null ? new HashSet<string>() : routes.A.Union(routes.B).ToHashSet(StringComparer.Ordinal);
            var main = order.Where(n => n != goal && !routed.Contains(n)).ToList();
            foreach (var step in main.GroupBy(n => steps[n]).OrderBy(g => g.Key))
            {
                if (step.Key == 0)
                {
                    // Step zero: what can start now, and the quests kept only because another needs them active or failed.
                    var kept = step.Where(n => edges.Where(e => e.Needed == n).All(e => e.StateNeed) && edges.Any(e => e.Needed == n)).ToList();
                    Add(groups, Now, SessionTexts.QuestViewGroupNow, step.Except(kept).Select(n => answerRows[n]));
                    Add(groups, OtherState, SessionTexts.QuestViewGroupOtherState, kept.Select(n => answerRows[n]));
                }
                else
                {
                    Add(groups, step.Key == 1 ? After : $"answer:step:{step.Key}",
                        step.Key == 1 ? SessionTexts.QuestViewGroupAfter : SessionTexts.QuestViewGroupLater(n: step.Key + 1), step.Select(n => answerRows[n]));
                }
            }
            if (routes is not null)
            {
                // One of these stands before the first group with a quest that needs a route's quest, else before the goal.
                var routeGroups = new List<QuestAnswerGroup> { new(RoutesGroup, SessionTexts.QuestViewGroupRoutes, []) };
                foreach (var (route, id, head) in new[] { (routes.A, "answer:route:a", routes.AHead), (routes.B, "answer:route:b", routes.BHead) })
                    routeGroups.Add(new QuestAnswerGroup(id, head, order.Where(route.Contains).Select(n => answerRows[n]).ToList(), Sub: true));
                var joins = edges.Where(e => routed.Contains(e.Needed) && !routed.Contains(e.Needer)).Select(e => e.Needer).ToHashSet(StringComparer.Ordinal);
                var at = groups.FindIndex(g => g.Rows.Any(r => joins.Contains(r.QuestId)));
                groups.InsertRange(at < 0 ? groups.Count : at, routeGroups);
            }
            if (nodes.Contains(goal))
                Add(groups, Goal, SessionTexts.QuestViewGroupGoal, [answerRows[goal]]);

            var title = ask.Question switch
            {
                QuestQuestion.Kappa => SessionTexts.QuestViewAnswerToKappa,
                QuestQuestion.Unlock => SessionTexts.QuestViewAnswerToUnlock(item: ask.Unlock?.ItemName ?? ""),
                _ => SessionTexts.QuestViewAnswerBefore(quest: Name(goal)),
            };
            var graphTitle = ask.Question switch
            {
                QuestQuestion.Kappa => SessionTexts.QuestViewAnswerToKappa,
                QuestQuestion.Unlock => title,
                _ => SessionTexts.QuestViewGraphWay,
            };
            var graph = Graph(graphTitle, nodes, edges, routes, chain, order, goal, goalStep: true, doneShown, nothing);
            return new QuestAnswer(ask, title, countText, groups, Notes(answerRows.Values), nothing, 0, false, graph)
            {
                Quests = nodes,
                Chain = nothing ? new HashSet<string>() : chain,
            };
        }

        // ---- what a quest opens ----

        public QuestAnswer Opens(bool laterShown, bool doneShown)
        {
            var chosen = ask.QuestId;
            var nodes = new HashSet<string>(StringComparer.Ordinal) { chosen };
            var queue = new Queue<string>([chosen]);
            while (queue.Count > 0)
            {
                foreach (var next in _facts.LeadsTo[queue.Dequeue()])
                {
                    if (nodes.Add(next))
                        queue.Enqueue(next);
                }
            }
            var edges = Edges(nodes);
            var steps = Steps(nodes, edges, start: chosen);
            var order = Order(nodes, steps);
            // The chain on: the longest line of quests not done from the chosen quest, the chosen one included.
            var chain = Chain(nodes, edges, order, end: null);
            var direct = order.Where(n => n != chosen && edges.Any(e => e.Needer == n && e.Needed == chosen)).ToList();
            var later = order.Where(n => n != chosen && !direct.Contains(n)).ToList();
            var answerRows = nodes.Where(n => n != chosen).ToDictionary(n => n, n => AnswerRow(n, steps[n], chain.Contains(n), edges, nodes, chosen), StringComparer.Ordinal);
            var groups = new List<QuestAnswerGroup>();
            Add(groups, Direct, SessionTexts.QuestViewGroupDirect, direct.Select(n => answerRows[n]));
            if (laterShown)
                Add(groups, LaterGroup, SessionTexts.QuestViewGroupLaterFollowUps, later.Select(n => answerRows[n]));
            var count = direct.Count + later.Count;
            var nothing = count == 0;
            var graph = Graph(SessionTexts.QuestViewGraphFollowUps, nodes, edges, null, chain, order, chosen, goalStep: false, doneShown, nothing);
            return new QuestAnswer(ask, SessionTexts.QuestViewAnswerOpens(quest: Name(chosen)),
                SessionTexts.QuestViewAnswerFollowUps(count: count, direct: direct.Count, later: later.Count),
                groups, Notes(laterShown ? answerRows.Values : direct.Select(n => answerRows[n])), nothing, later.Count, laterShown, graph)
            {
                Quests = groups.SelectMany(g => g.Rows).Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal),
                Chain = nothing ? new HashSet<string>() : chain,
            };
        }

        // ---- the parts ----

        private static void Add(List<QuestAnswerGroup> groups, string id, string head, IEnumerable<QuestAnswerRow> rows)
        {
            var list = rows.ToList();
            if (list.Count > 0)
                groups.Add(new QuestAnswerGroup(id, head, list));
        }

        // Each quest after everything it needs in the answer: zero with no need there, else one more than its greatest
        // need's (§6); a cycle counts as no need. For what a quest opens, the chosen quest is step zero.
        private static Dictionary<string, int> Steps(IReadOnlySet<string> nodes, List<Edge> edges, string? start = null)
        {
            var needs = edges.ToLookup(e => e.Needer, e => e.Needed, StringComparer.Ordinal);
            var steps = new Dictionary<string, int>(StringComparer.Ordinal);
            var busy = new HashSet<string>(StringComparer.Ordinal);
            int Of(string id)
            {
                if (steps.TryGetValue(id, out var known))
                    return known;
                if (id == start || !busy.Add(id))
                    return steps[id] = 0;
                var step = needs[id].Select(n => busy.Contains(n) ? -1 : Of(n)).DefaultIfEmpty(-1).Max() + 1;
                busy.Remove(id);
                return steps[id] = Math.Max(0, step);
            }
            foreach (var n in nodes)
                Of(n);
            return steps;
        }

        // In a step: active first, then could start, then level, then the catalogue's order (§6).
        private List<string> Order(IReadOnlySet<string> nodes, Dictionary<string, int> steps)
        {
            var byLevel = QuestList.ByLevel(data, nodes.Select(Row)).Select((r, i) => (r.QuestId, i)).ToDictionary(x => x.QuestId, x => x.i, StringComparer.Ordinal);
            int Rank(string id) => Mark(id) switch { QuestMark.Active => 0, QuestMark.CouldStart => 1, _ => 2 };
            return nodes.OrderBy(n => steps[n]).ThenBy(Rank).ThenBy(n => byLevel[n]).ToList();
        }

        // The longest line of needs counted in quests not done, never time (§6): to the goal, or for what a quest opens
        // from the chosen quest on; of equal chains the first in step order.
        private HashSet<string> Chain(IReadOnlySet<string> allowed, List<Edge> edges, List<string> order, string? end)
        {
            var index = order.Select((n, i) => (n, i)).ToDictionary(x => x.n, x => x.i, StringComparer.Ordinal);
            var needs = edges.Where(e => allowed.Contains(e.Needer) && allowed.Contains(e.Needed)).ToLookup(e => e.Needer, e => e.Needed, StringComparer.Ordinal);
            var best = new Dictionary<string, (int Length, string? From)>(StringComparer.Ordinal);
            foreach (var n in order.Where(allowed.Contains))
            {
                var own = Mark(n) == QuestMark.Done ? 0 : 1;
                var from = needs[n].Where(best.ContainsKey).OrderByDescending(p => best[p].Length).ThenBy(p => index[p]).FirstOrDefault();
                best[n] = (own + (from is null ? 0 : best[from].Length), from);
            }
            var last = end is not null ? (best.ContainsKey(end) ? end : null)
                : best.Keys.OrderByDescending(k => best[k].Length).ThenBy(k => index[k]).FirstOrDefault();
            var chain = new HashSet<string>(StringComparer.Ordinal);
            for (var at = last; at is not null && chain.Add(at); at = best[at].From) { }
            // The chain marks the quests it counts: a done quest at its start is no part of what remains.
            chain.RemoveWhere(n => Mark(n) == QuestMark.Done);
            return chain;
        }

        private QuestAnswerRow AnswerRow(string id, int step, bool onChain, List<Edge> edges, IReadOnlySet<string> nodes, string? chosen)
        {
            var row = Row(id);
            var task = data.Tasks[id];
            var level = row.Level > 0 ? row.Level.ToString(Core.UiLanguage.Culture) : SessionTexts.QuestViewNoLevel;
            var meta = SessionTexts.QuestViewAnswerMeta(trader: row.TraderName, level: level, state: StateOf(row));

            // The needs the logs can't show, on the quest that needs it and on the quest needed (§6).
            var stateNeeds = new List<string>();
            foreach (var r in task.TaskRequirements ?? [])
            {
                if (IsStateNeed(r.Status) && data.Tasks.ContainsKey(r.Task) && !Met(r) && (nodes.Contains(r.Task) || r.Task == chosen))
                    stateNeeds.Add(StateNeedOn(Name(r.Task), QuestList.Statuses(r.Status), Mark(r.Task)));
            }
            foreach (var e in edges.Where(e => e.Needed == id && e.StateNeed && !e.Met))
                stateNeeds.Add(StateNeedOf(Name(e.Needer), QuestList.Statuses(e.Statuses), row.Mark));
            return new QuestAnswerRow(row, step, meta, onChain, Gates(task, row.Mark, chosen), stateNeeds);
        }

        // A row's state word: "Done (a later quest shows it)" where the answer counts it done for a later quest; a story
        // quest's progress (§19).
        private static string StateOf(QuestRow row) => row.DoneByLater ? SessionTexts.QuestViewDoneByLater : QuestList.StateWord(row);

        private static string StateNeedOn(string quest, string statuses, QuestMark mark) => StateWord(mark) is { } state
            ? SessionTexts.QuestViewStateNeedOn(quest: quest, statuses: statuses, state: state)
            : SessionTexts.QuestViewStateNeedOnUnseen(quest: quest, statuses: statuses);

        private static string StateNeedOf(string quest, string statuses, QuestMark mark) => StateWord(mark) is { } state
            ? SessionTexts.QuestViewStateNeedOf(quest: quest, statuses: statuses, state: state)
            : SessionTexts.QuestViewStateNeedOfUnseen(quest: quest, statuses: statuses);

        // A state as "your log shows it {state}" says it, lower case; null for a quest the logs haven't seen.
        private static string? StateWord(QuestMark mark) => mark switch
        {
            QuestMark.Done => SessionTexts.QuestViewStatusDone,
            QuestMark.Active => SessionTexts.QuestViewStatusActive,
            QuestMark.Failed => SessionTexts.QuestViewStatusFailed,
            _ => null,
        };

        // The gates, once, in one line (§6): "Needs {quest} {statuses}, level 42, Jaeger loyalty 2" for unmet quest needs;
        // "Could start" with "· needs …" for its level and trader gates where its quest needs are met. A need for the
        // chosen quest of what it opens is met once that is done: "Could start after this". The needs the logs can't show
        // have lines of their own.
        private string? Gates(ApiTask task, QuestMark mark, string? chosen)
        {
            switch (mark)
            {
                case QuestMark.Done:
                    return _later.Contains(task.Id) ? SessionTexts.QuestViewDoneByLater : SessionTexts.QuestViewDone;
                case QuestMark.Failed:
                    return SessionTexts.QuestViewFailedInLog;
                case QuestMark.Active:
                    return quests.GetValueOrDefault(task.Id)?.WaitsForPart is { } number ? SessionTexts.StoryWaitsForPart(number: number) : SessionTexts.QuestViewAlreadyActive;
            }
            var unmet = new List<string>();
            var stateNeed = false;
            var afterThis = false;
            foreach (var r in task.TaskRequirements ?? [])
            {
                if (!data.Tasks.ContainsKey(r.Task))
                {
                    unmet.Add(SessionTexts.QuestViewGateQuest(quest: QuestList.MissingName(task, r.Task), statuses: QuestList.Statuses(r.Status)));
                    continue;
                }
                if (Met(r))
                    continue;
                if (IsStateNeed(r.Status))
                {
                    stateNeed = true;
                    continue;
                }
                if (r.Task == chosen)
                {
                    afterThis = true;
                    continue;
                }
                unmet.Add(SessionTexts.QuestViewGateQuest(quest: Name(r.Task), statuses: QuestList.Statuses(r.Status)));
            }
            var gates = QuestList.PlayerGates(data, task);
            if (unmet.Count > 0 || (stateNeed || afterThis) && gates.Count > 0)
                return SessionTexts.QuestViewGates(list: QuestList.List(unmet.Concat(gates)));
            // A story quest the logs can't follow gets no estimate of whether it could start (§3, *Honest states*).
            if (stateNeed || mark == QuestMark.Story)
                return null;
            if (afterThis)
                return SessionTexts.QuestViewCouldStartAfter;
            return gates.Count > 0 ? SessionTexts.QuestViewCouldStartNeeds(list: QuestList.List(gates)) : SessionTexts.QuestViewCouldStart;
        }

        // Under the groups, where rows name them: that the level isn't known, that loyalty and standing aren't seen (§6).
        private IReadOnlyList<string> Notes(IEnumerable<QuestAnswerRow> rows)
        {
            var notes = new List<string>();
            var open = rows.Where(r => r.Row.Mark is not (QuestMark.Done or QuestMark.Failed or QuestMark.Active)).Select(r => data.Tasks[r.QuestId]).ToList();
            if (open.Any(t => t.MinPlayerLevel is > 1))
                notes.Add(SessionTexts.QuestViewNoteLevel);
            if (open.Any(t => QuestList.PlayerGates(data, t).Count > (t.MinPlayerLevel is > 1 ? 1 : 0)))
                notes.Add(SessionTexts.QuestViewNoteLoyalty);
            return notes;
        }

        // ---- the routes ----

        private sealed record RouteSplit(HashSet<string> A, HashSet<string> B, string AHead, string BHead, HashSet<string>? Closed);

        // Needs that exclude each other (§6, owner, 2026-12-18): followed back, they ask one quest to be done on one side
        // and failed on the other, with no accepted state in common. Each side's own quests are a route; the quests both
        // need stay in the steps. One deciding quest is split, the first in catalogue order (build ruling).
        private RouteSplit? Routes(IReadOnlySet<string> nodes, List<Edge> edges)
        {
            foreach (var decider in data.Tasks.Keys.Where(nodes.Contains))
            {
                var into = edges.Where(e => e.Needed == decider).ToList();
                var done = into.Where(e => e.Statuses.Any(s => s.Equals("complete", StringComparison.OrdinalIgnoreCase))).ToList();
                var failed = into.Where(e => e.Statuses.Any(s => s.Equals("failed", StringComparison.OrdinalIgnoreCase))
                    && !e.Statuses.Any(s => s.Equals("complete", StringComparison.OrdinalIgnoreCase))).ToList();
                if (done.Count == 0 || failed.Count == 0 || done.Any(d => failed.Any(f => d.Statuses.Intersect(f.Statuses, StringComparer.OrdinalIgnoreCase).Any())))
                    continue;
                var a = Downstream(done.Select(e => e.Needer), edges);
                var b = Downstream(failed.Select(e => e.Needer), edges);
                var shared = a.Intersect(b).ToHashSet(StringComparer.Ordinal);
                a.ExceptWith(shared);
                b.ExceptWith(shared);
                if (a.Count == 0 || b.Count == 0)
                    continue;
                var name = Name(decider);
                var closed = Mark(decider) switch { QuestMark.Done => b, QuestMark.Failed => a, _ => null };
                return new RouteSplit(a, b, SessionTexts.QuestViewRouteDone(quest: name), SessionTexts.QuestViewRouteFailed(quest: name), closed);
            }
            return null;
        }

        // The quests from these on, within the answer, these included.
        private static HashSet<string> Downstream(IEnumerable<string> from, List<Edge> edges)
        {
            var needers = edges.ToLookup(e => e.Needed, e => e.Needer, StringComparer.Ordinal);
            var set = new HashSet<string>(StringComparer.Ordinal);
            var stack = new Stack<string>(from);
            while (stack.Count > 0)
            {
                var at = stack.Pop();
                if (!set.Add(at))
                    continue;
                foreach (var next in needers[at])
                    stack.Push(next);
            }
            return set;
        }

        // ---- the graph ----

        private QuestGoalGraph Graph(string title, IReadOnlySet<string> nodes, List<Edge> edges, RouteSplit? routes, HashSet<string> chain, List<string> order,
            string goal, bool goalStep, bool doneShown, bool nothing)
        {
            // The answer's done quests fold out of the graph, a done quest needed in another state staying (§6).
            var foldable = nodes.Where(n => n != goal && Mark(n) == QuestMark.Done && !edges.Any(e => e.StateNeed && (e.Needed == n || e.Needer == n)))
                .ToHashSet(StringComparer.Ordinal);
            var shown = nodes.Where(n => doneShown || !foldable.Contains(n)).ToHashSet(StringComparer.Ordinal);
            var lines = edges.Where(e => shown.Contains(e.Needer) && shown.Contains(e.Needed)).ToList();
            // Every quest needs at most one other and leads to at most one other: the list shows it all (§6).
            var straight = nothing || lines.GroupBy(e => e.Needer).All(g => g.Count() == 1) && lines.GroupBy(e => e.Needed).All(g => g.Count() == 1);
            var steps = Steps(shown, lines, start: goalStep ? null : goal);
            var routed = routes is null ? new HashSet<string>() : routes.A.Union(routes.B).ToHashSet(StringComparer.Ordinal);
            var leads = lines.ToLookup(e => e.Needed, e => e.Needer, StringComparer.Ordinal);
            var tiles = order.Where(shown.Contains).OrderBy(n => steps[n]).ThenBy(order.IndexOf).Select(n =>
            {
                var state = StateOf(Row(n));
                if (edges.Any(e => e.StateNeed && !e.Met && (e.Needed == n || e.Needer == n)))
                    state = SessionTexts.QuestViewTileStateNeed(state: state);
                if (routes is not null && (routes.A.Contains(n) || routes.B.Contains(n)))
                    state = SessionTexts.QuestViewTileRoute(state: state, route: routes.A.Contains(n) ? routes.AHead : routes.BHead);
                return new QuestGraphTile(Row(n), steps[n], state, chain.Contains(n) && !nothing,
                    (data.Tasks[n].TaskRequirements ?? []).Select(r => QuestList.Need(data, quests, r, data.Tasks[n])).ToList(),
                    leads[n].Distinct().Select(l => new QuestLink(l, Name(l), Row(l).Kind, Mark(l))).ToList());
            }).ToList();
            var graphEdges = lines.Select(e => new QuestGraphEdge(e.Needed, e.Needer, !nothing && chain.Contains(e.Needer) && chain.Contains(e.Needed),
                e.StateNeed || routed.Contains(e.Needed) && !routed.Contains(e.Needer))).ToList();
            return new QuestGoalGraph(title, straight, nodes.Count, nothing ? 0 : chain.Count(c => Mark(c) != QuestMark.Done),
                edges.Any(e => e.StateNeed && !e.Met), doneShown ? 0 : foldable.Count, foldable.Count, goal, goalStep, tiles, graphEdges);
        }
    }
}

/// <summary>A step's head in the laid-out graph: "Step {n}", the last "Step {n} · The goal".</summary>
public sealed record QuestGraphHead(int Step, double Y);

/// <summary>A tile placed in the graph's content, its top left corner in DIP.</summary>
public sealed record QuestGraphPlaced(QuestGraphTile Tile, double X, double Y)
{
    public string QuestId => Tile.QuestId;
}

/// <summary>A line from a needed quest's foot centre to the needing one's top centre, bending halfway; or, where tiles
/// stand between, turning half a row gap under its start into the gap between columns at <paramref name="Via"/>, down
/// it, and back half a row gap above its end.</summary>
public sealed record QuestGraphLine(string From, string To, double X1, double Y1, double X2, double Y2, bool OnChain, bool Dashed, double? Via = null);

/// <summary>The goal graph laid out: never wider than its place.</summary>
public sealed record QuestGraphLayout(double Width, double Height, double TileWidth, double TileHeight, int PerRow, IReadOnlyList<QuestGraphHead> Heads,
    IReadOnlyList<QuestGraphPlaced> Tiles, IReadOnlyList<QuestGraphLine> Lines);
