using Shturmap.Core;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>How a box or a line of the endings graph stands to the chosen way (docs/QUESTVIEW.md §21, <i>The chosen way</i>).</summary>
public enum EndingsLight
{
    Plain,

    /// <summary>On the way to the chosen ending.</summary>
    Way,

    /// <summary>Off it.</summary>
    Dim,
}

/// <summary>A part as a row of a box.</summary>
/// <param name="Number">"Part 7", "Part 17, continued", "Falling Skies · part 14".</param>
/// <param name="More">"From the wiki", "Optional".</param>
/// <param name="Head">The head standing over this row; null for none.</param>
/// <param name="Name">What a screen reader says.</param>
public sealed record EndingsRow(StoryStep Step, string Number, IReadOnlyList<string> More, string? Head, string Name)
{
    public string Key => Of(Step);

    public static string Of(StoryStep step) => "part:" + step.Part + (step.Continued ? "+" : "");

    // Records compare their lists by reference.
    public bool Equals(EndingsRow? other) => other is not null && Step == other.Step && Number == other.Number && Head == other.Head && Name == other.Name && More.SequenceEqual(other.More);

    public override int GetHashCode() => HashCode.Combine(Step, Number, Head);
}

/// <summary>A decision made, in one line: what was asked, what the player answered and what that closed.</summary>
public sealed record EndingsMade(string Fork, bool Decides, string Question, string Said);

/// <summary>An answer of a decision.</summary>
/// <param name="Closes">"Closes Survivor for good."; null where it closes none of the endings shown.</param>
/// <param name="For">"For Savior": the chosen ending that needs it, or while it doesn't one that would, to keep its room.</param>
/// <param name="Wanted">The chosen ending needs it and it isn't given yet.</param>
/// <param name="Mine">The player's choice; null while the decision is open.</param>
public sealed record EndingsAnswer(string Fork, string Side, string Word, string Text, string? Closes, string? For, bool Wanted, bool? Mine, string Name);

/// <summary>A box of the endings graph.</summary>
/// <param name="Key">The same box keeps its key from one drawing to the next.</param>
/// <param name="Endings">The endings behind it.</param>
public abstract record EndingsBox(string Key, IReadOnlyList<string> Endings)
{
    public EndingsLight Light { get; init; }

    /// <summary>The player is here: the active part or decision stands in it.</summary>
    public bool Now { get; init; }

    /// <summary>What a screen reader says of it.</summary>
    public string Name { get; init; } = "";
}

/// <summary>What is done, folded: its parts counted, its decisions named.</summary>
public sealed record EndingsPastBox(string Count, IReadOnlyList<EndingsMade> Made, IReadOnlyList<string> Endings) : EndingsBox("past", Endings);

/// <summary>Over everything done standing in place: folds it again.</summary>
public sealed record EndingsUnfoldedBox(IReadOnlyList<string> Endings) : EndingsBox("unfolded", Endings);

public sealed record EndingsPartBox(EndingsRow Row, IReadOnlyList<string> Endings) : EndingsBox(Row.Key, Endings);

/// <param name="Count">"8 parts", "5 or 6 parts", "1 of 5 done", "8 parts, done".</param>
/// <param name="Hidden">Done rows folded inside an open stretch.</param>
/// <param name="Rows">Its rows while it is open; else its active part alone.</param>
public sealed record EndingsStretchBox(string Id, string Title, string Count, string? Cost, bool Open, bool Done, int Hidden, IReadOnlyList<EndingsRow> Rows, IReadOnlyList<string> Endings)
    : EndingsBox("stretch:" + Id, Endings);

/// <param name="Where">"Part 7", "In Falling Skies, part 13".</param>
/// <param name="Tag">What it decides.</param>
/// <param name="Word">"Decide now", "Running now"; null while it isn't due.</param>
/// <param name="Answers">Its answers inside the box, where no way splits at it; else empty.</param>
public sealed record EndingsForkBox(string Fork, bool Decides, string Question, string Where, string Tag, string? Word, IReadOnlyList<EndingsAnswer> Answers, IReadOnlyList<string> Endings)
    : EndingsBox("fork:" + Fork, Endings)
{
    /// <summary>"A screenshot of Falling Skies settles it.", where it is behind the player and his answer isn't known; else null.</summary>
    public string? Settles { get; init; }
}

/// <summary>An answer at the head of its way.</summary>
public sealed record EndingsAnswerBox(EndingsAnswer Answer, bool Decides, IReadOnlyList<string> Endings) : EndingsBox($"answer:{Answer.Fork}.{Answer.Side}", Endings);

/// <summary>A decision made, where it isn't folded.</summary>
public sealed record EndingsMadeBox(EndingsMade Made, IReadOnlyList<string> Endings) : EndingsBox("fork:" + Made.Fork, Endings);

/// <summary>The last raid's part and the ending.</summary>
/// <param name="State">"Open", "Your ending"; null while nothing is read.</param>
public sealed record EndingsEndBox(string Ending, string Title, string? State, bool Closed, string Reward, EndingsRow Last) : EndingsBox("end:" + Ending, [Ending]);

/// <summary>What stands below one another in a column of the graph.</summary>
public abstract record EndingsItem;

public sealed record EndingsBoxItem(EndingsBox Box) : EndingsItem;

/// <param name="Joins">Its ways come together again below.</param>
public sealed record EndingsSplit(EndingsForkBox Fork, IReadOnlyList<EndingsSide> Sides, bool Joins) : EndingsItem;

/// <param name="Span">Its share of the width.</param>
public sealed record EndingsSide(EndingsAnswerBox Answer, int Span, IReadOnlyList<EndingsItem> Way);

/// <summary>The endings graph before it is laid out (§21, <i>The graph</i>).</summary>
/// <param name="Endings">The endings shown, from left to right.</param>
public sealed record EndingsGraph(IReadOnlyList<EndingsItem> Items, IReadOnlyList<string> Endings)
{
    /// <summary>The boxes in reading order: down each way, the left way before the right one.</summary>
    public IEnumerable<EndingsBox> Boxes => All(Items);

    private static IEnumerable<EndingsBox> All(IReadOnlyList<EndingsItem> items) => items.SelectMany(i => i switch
    {
        EndingsBoxItem box => [box.Box],
        EndingsSplit split => split.Sides.SelectMany(s => All(s.Way).Prepend(s.Answer)).Prepend(split.Fork),
        _ => (IEnumerable<EndingsBox>)[],
    });

    /// <summary>The graph as it stands for what is known, what the player chose and what he unfolded.</summary>
    /// <param name="chosen">The ending whose way is lit; a closed one brings every way back.</param>
    /// <param name="doneShown">Everything done stands in place.</param>
    /// <param name="open">The stretches unfolded, and with "done:" before one, its done parts shown too.</param>
    public static EndingsGraph Build(StoryPath path, string? chosen, bool doneShown, IReadOnlySet<string> open) => new Builder(path, chosen, open).Graph(doneShown);

    // ---- texts shared by the graph, the list, the cards and the details ----

    /// <summary>"Savior", "Savior and Debtor", "Savior, Debtor and Fallen".</summary>
    public static string Names(StoryPath path, IEnumerable<string> endings)
    {
        var names = endings.Select(e => path.Ending(e).Name).ToList();
        return names.Count < 2 ? string.Concat(names) : SessionTexts.EndingsNames(first: QuestList.List(names[..^1]), last: names[^1]);
    }

    /// <summary>What a new reading or the log closed, "Savior and Debtor are closed for good."; null where nothing, or for
    /// another chapter.</summary>
    public static string? NowClosed(StoryPath? was, StoryPath? now)
    {
        if (was is null || now is null || was.Endings.Chapter != now.Endings.Chapter)
            return null;
        var closed = now.Words.Order.Where(e => now.State(e) == EndingState.Closed && was.State(e) != EndingState.Closed).ToList();
        return closed.Count == 0 ? null : SessionTexts.EndingsClosedForGood(count: closed.Count, endings: Names(now, closed));
    }

    /// <summary>"Open", "Closed", …; empty while nothing is read.</summary>
    public static string StateWord(EndingState state) => state switch
    {
        EndingState.Open => SessionTexts.EndingsOpen,
        EndingState.Yours => SessionTexts.EndingsYours,
        EndingState.Closed => SessionTexts.EndingsClosed,
        EndingState.Reached => SessionTexts.EndingsReached,
        _ => "",
    };

    /// <summary>"$40,000, 8 cases", "Keepsakes only".</summary>
    public static string Reward(StoryRewards rewards) => rewards.Money is not { } money ? SessionTexts.EndingsKeepsakesOnly
        : rewards.Cases == 0 ? Money(money) : SessionTexts.EndingsReward(money: Money(money), cases: rewards.Cases);

    /// <summary>"3,000,000 ₽", "$40,000", "€30,000".</summary>
    public static string Money(StoryMoney money) => money.Currency switch
    {
        "dollars" => SessionTexts.EndingsDollars(amount: Amount(money.Amount)),
        "euros" => SessionTexts.EndingsEuros(amount: Amount(money.Amount)),
        _ => SessionTexts.EndingsRoubles(amount: Amount(money.Amount)),
    };

    /// <summary>A number as the language groups it.</summary>
    public static string Amount(long amount) => amount.ToString("N0", UiLanguage.Culture);

    /// <summary>"In Falling Skies, part 13" for another chapter's part, else "Part 7".</summary>
    public static string Where(StoryPath path, string part) => path.Elsewhere(part) is { } other ? SessionTexts.EndingsInChapter(chapter: other.Chapter, number: other.Number) : path.Number(part);

    /// <summary>What settles a decision that is behind the player with his answer not known; null for any other, and for a time
    /// limit, which no screenshot of its own shows.</summary>
    public static string? Settles(StoryPath path, StoryChoice choice) =>
        choice is { Passed: true, Taken: null, Words.Timed: false } ? SessionTexts.EndingsSettles(chapter: path.Elsewhere(choice.Part)?.Chapter ?? path.ChapterName) : null;

    /// <summary>What a decision decides, or that it comes up only on one answer to an earlier one.</summary>
    public static string Tag(StoryPath path, StoryChoice choice) => choice.Head is { } head && path.Words.Heads.GetValueOrDefault(head) is { } only ? only : choice.Words.Tag;

    /// <summary>An answer inside a sentence: "accept"; a quest's name as it is.</summary>
    public static string Inside(StoryForkWords fork, string side) =>
        fork.AnyTime ? fork.Sides[side].Word : Lower(fork.Sides[side].Word);

    /// <summary>A sentence of the words after a colon: with a small first letter.</summary>
    public static string Lower(string text) => char.ToLower(text[0], UiLanguage.Culture) + text[1..];

    /// <summary>"Closed when you refused Kerman's offer."</summary>
    public static string WhyClosed(StoryPath path, string ending) =>
        path.ClosedBy(ending) is { } by && path.Words.Forks[by.Fork].Sides[by.Side].Closed is { } why ? SessionTexts.EndingsClosedWhy(why: why) : SessionTexts.EndingsClosed + ".";

    /// <summary>A decision made: "You accepted. Survivor is closed for good."</summary>
    public static EndingsMade Made(StoryPath path, StoryChoice choice)
    {
        var closed = path.Words.Order.Where(e => path.ClosedBy(e)?.Fork == choice.Id).ToList();
        var said = choice.Words.Sides[choice.Taken!].Done + ".";
        return new EndingsMade(choice.Id, choice.Words.Decides, choice.Words.Question,
            closed.Count == 0 ? said : said + " " + SessionTexts.EndingsClosedForGood(count: closed.Count, endings: Names(path, closed)));
    }

    /// <summary>A part's row: its number, its word and what else is to say.</summary>
    /// <param name="head">The head of the row before it, so that one stands once over several.</param>
    public static EndingsRow Row(StoryPath path, StoryStep step, string? head = null)
    {
        var number = step.Continued ? SessionTexts.EndingsContinued(part: path.Number(step.Part)) : path.Number(step.Part);
        List<string> more = [];
        if (path.IsFromWiki(step.Part))
            more.Add(SessionTexts.EndingsFromWiki);
        if (step.Optional)
            more.Add(SessionTexts.EndingsOptional);
        var on = path.On(step);
        return new EndingsRow(step, number, more, head, Sentences([step.Title, number, step.Word, .. more, on.Count == 0 ? null : SessionTexts.EndingsOnTheWayTo(endings: Names(path, on))]));
    }

    /// <summary>The rows with their heads: one over the parts that hold for one answer, and "In both cases" where they end.</summary>
    public static List<EndingsRow> Rows(StoryPath path, IEnumerable<StoryStep> steps)
    {
        var rows = new List<EndingsRow>();
        string? last = null;
        foreach (var step in steps)
        {
            rows.Add(Row(path, step, HeadText(path, last, step.Head)));
            last = step.Head;
        }
        return rows;
    }

    /// <summary>The head over a place where it changes from the one before it; null where it doesn't.</summary>
    public static string? HeadText(StoryPath path, string? before, string? head) => head == before ? null
        : head is not null ? path.Words.Heads.GetValueOrDefault(head) : path.Words.Heads.ContainsKey(before!) && before!.Contains('.') ? SessionTexts.EndingsInBoth : null;

    /// <summary>Texts said one after the other, each closed by its own mark or a full stop.</summary>
    public static string Sentences(params IEnumerable<string?> texts) =>
        string.Join(" ", texts.Where(t => !string.IsNullOrEmpty(t)).Select(t => t![^1] is '.' or '!' or '?' ? t : t + "."));

    /// <summary>"8 parts", "5 or 6 parts".</summary>
    public static string Parts(StoryAhead count) => count.Parts == count.Most ? SessionTexts.EndingsParts(count: count.Parts) : SessionTexts.EndingsPartsRange(least: count.Parts, most: count.Most);

    // ---- the graph ----

    private sealed class Builder(StoryPath path, string? chosen, IReadOnlySet<string> open)
    {
        // A closed ending chosen shows every way again.
        private readonly bool _all = chosen is not null && !path.IsOpen(chosen);

        public EndingsGraph Graph(bool doneShown)
        {
            var shown = path.Words.Order.Where(e => _all || path.IsOpen(e)).ToList();
            var items = Items(path.Nodes, shown, fold: !doneShown);
            if (doneShown && Items(path.Nodes, shown, fold: true).Any(i => i is EndingsBoxItem { Box: EndingsPastBox }))
                items.Insert(0, new EndingsBoxItem(Lit(new EndingsUnfoldedBox(shown) { Name = Sentences(SessionTexts.EndingsAllShown, SessionTexts.EndingsFold) })));
            return new EndingsGraph(items, shown);
        }

        private T Lit<T>(T box) where T : EndingsBox => box with
        {
            Light = chosen is null ? path.Known.Open.Overlaps(box.Endings) ? EndingsLight.Plain : EndingsLight.Dim : box.Endings.Contains(chosen) ? EndingsLight.Way : EndingsLight.Dim,
        };

        private List<EndingsItem> Items(IReadOnlyList<StoryNode> from, IReadOnlyList<string> endings, bool fold)
        {
            var nodes = from.ToList();
            var items = new List<EndingsItem>();
            for (var i = 0; i < nodes.Count; i++)
            {
                if (fold)
                {
                    if (Fold(nodes, i, endings) is { } past)
                        items.Add(new EndingsBoxItem(Lit(items.Any(b => b is EndingsBoxItem { Box: EndingsPastBox }) ? past with { Key = $"past:{i}" } : past)));
                    if (i == nodes.Count)
                        break;
                    // A decision behind the player that nothing read settles stands in its place, and folding goes on after it.
                    fold = Done(nodes[i]) || nodes[i] is StoryForkNode { Choice.Passed: true };
                }
                switch (nodes[i])
                {
                    case StoryPartsNode node:
                        items.Add(new EndingsBoxItem(Lit(Box(node, endings))));
                        break;
                    case StoryEndNode end:
                        items.Add(new EndingsBoxItem(Lit(End(end))));
                        break;
                    case StoryForkNode fork:
                        var sides = Shown(fork, endings);
                        if (fork.Choice.Taken is not null && (sides.Count == 1 || fork.Ways.Count == 0 && !_all))
                            items.Add(new EndingsBoxItem(Lit(MadeBox(fork.Choice, endings))));
                        else if (sides.Count > 1 && fork.Ways.Count > 0)
                        {
                            var decides = fork.Choice.Words.Decides;
                            items.Add(new EndingsSplit(Lit(Fork(fork.Choice, endings, inside: false)), sides.Select(s =>
                            {
                                var behind = decides ? endings.Where(s.Endings.Contains).ToList() : endings;
                                return new EndingsSide(Lit(new EndingsAnswerBox(Answer(fork.Choice, s, endings), decides, behind) { Name = Answer(fork.Choice, s, endings).Name }),
                                    decides ? behind.Count : 1, Items(fork.Ways.GetValueOrDefault(s.Id) ?? [], behind, fold: false));
                            }).ToList(), Joins: i < nodes.Count - 1));
                            break;
                        }
                        else
                            items.Add(new EndingsBoxItem(Lit(Fork(fork.Choice, endings, inside: true))));
                        // One answer alone leads on: its way goes on here.
                        if (sides.Count == 1 && fork.Ways.GetValueOrDefault(sides[0].Id) is { } way)
                            nodes.InsertRange(i + 1, way);
                        break;
                }
            }
            return items;
        }

        // What is done folds into one box, down to the first place where two ways still show, and leaves the nodes; null for
        // less than two parts, which stay.
        private EndingsPastBox? Fold(List<StoryNode> nodes, int at, IReadOnlyList<string> endings)
        {
            var gone = new List<StoryNode>();
            var rest = nodes[at..];
            while (rest.Count > 0 && Done(rest[0]) && !(rest[0] is StoryForkNode { Ways.Count: > 0 } split && Shown(split, endings).Count > 1))
            {
                gone.Add(rest[0]);
                rest.RemoveAt(0);
                if (gone[^1] is StoryForkNode { Ways.Count: > 0 } on)
                    rest.InsertRange(0, on.Ways[Shown(on, endings)[0].Id]);
            }
            var parts = gone.Sum(n => n is StoryPartsNode p ? p.Steps.Count(s => !s.Optional) : 1);
            if (parts < 2)
                return null;
            nodes.RemoveRange(at, nodes.Count - at);
            nodes.AddRange(rest);
            var count = SessionTexts.EndingsParts(count: parts);
            return new EndingsPastBox(count, gone.OfType<StoryForkNode>().Select(f => Made(path, f.Choice)).ToList(), endings) { Name = Sentences(SessionTexts.EndingsDoneSoFar, count) };
        }

        // The answers that still show: the one given, or with a closed ending chosen every one; of a deciding one only those
        // that lead to an ending shown.
        private List<StoryForkSide> Shown(StoryForkNode fork, IReadOnlyList<string> endings) => fork.Choice.Fork.Sides
            .Where(s => fork.Choice.Taken is null || fork.Choice.Taken == s.Id || fork.Choice.Words.Decides && _all)
            .Where(s => !fork.Choice.Words.Decides || s.Endings.Any(endings.Contains)).ToList();

        private static bool Done(StoryNode node) => node switch
        {
            StoryPartsNode parts => parts.Steps.Where(s => !s.Optional).All(s => s.Done),
            StoryForkNode fork => fork.Choice.Taken is not null,
            _ => false,
        };

        private EndingsBox Box(StoryPartsNode node, IReadOnlyList<string> endings)
        {
            if (node.Steps.Count == 1)
            {
                var row = Row(path, node.Steps[0], HeadText(path, null, node.Steps[0].Head));
                return new EndingsPartBox(row, endings) { Now = row.Step.Now, Name = row.Name };
            }
            var stretch = node.Stretch!;
            var steps = node.Steps.Where(s => !s.Optional).ToList();
            var done = steps.Count(s => s.Done);
            var all = done == steps.Count;
            var isOpen = open.Contains(stretch.Id);
            var now = steps.FirstOrDefault(s => s.Now);
            var hidden = isOpen && !all && !open.Contains("done:" + stretch.Id) ? done : 0;
            var rows = isOpen ? Rows(path, node.Steps.Where(s => hidden == 0 || !s.Done)) : now is null ? [] : [Row(path, now)];
            // Those behind the player that aren't known as done count neither as done nor as open.
            var of = steps.Count(s => s.State != StoryStepState.Behind);
            var count = all && done > 0 ? SessionTexts.EndingsPartsDone(count: done) : done > 0 && done < of ? SessionTexts.EndingsDoneOf(done: done, all: of) : Parts(path.Count(steps.Select(s => s.Part)));
            var cost = stretch.Costs.FirstOrDefault(path.Holds)?.Text;
            return new EndingsStretchBox(stretch.Id, stretch.Title, count, cost, isOpen, all, hidden, rows, endings) { Now = now is not null, Name = Sentences(stretch.Title, count, cost) };
        }

        private EndingsBox End(StoryEndNode end)
        {
            var (id, state) = (end.Ending.Id, path.State(end.Ending.Id));
            var word = StateWord(state);
            var reward = Reward(path.Words.Endings[id].Rewards);
            return new EndingsEndBox(id, end.Ending.Name, word.Length == 0 ? null : word, state == EndingState.Closed, reward, Row(path, end.Last))
            {
                Now = end.Last.Now, Name = Sentences(end.Ending.Name, word, reward, SessionTexts.EndingsLastRaid(part: end.Last.Title)),
            };
        }

        private EndingsBox MadeBox(StoryChoice choice, IReadOnlyList<string> endings)
        {
            var made = Made(path, choice);
            return new EndingsMadeBox(made, endings) { Name = Sentences(made.Question, made.Said) };
        }

        private EndingsForkBox Fork(StoryChoice choice, IReadOnlyList<string> endings, bool inside)
        {
            var where = Where(path, choice.Part);
            var tag = Tag(path, choice);
            var word = choice.Taken is null && choice.Now ? choice.Words.Timed ? SessionTexts.EndingsRunningNow : SessionTexts.EndingsDecideNow : null;
            var settles = Settles(path, choice);
            return new EndingsForkBox(choice.Id, choice.Words.Decides, choice.Words.Question, where, tag, word,
                inside ? choice.Fork.Sides.Select(s => Answer(choice, s, endings)).ToList() : [], endings)
            {
                Now = choice.Now && choice.Taken is null, Name = Sentences(choice.Words.Question, where, tag, word, settles), Settles = settles,
            };
        }

        private EndingsAnswer Answer(StoryChoice choice, StoryForkSide side, IReadOnlyList<string> endings)
        {
            var words = choice.Words.Sides[side.Id];
            var closed = path.Closes(choice.Id, side.Id).Where(endings.Contains).ToList();
            var closes = closed.Count == 0 ? null : SessionTexts.EndingsCloses(endings: Names(path, closed));
            var needing = path.Words.Order.Where(e => !choice.Words.AnyTime && path.Needs(e, choice.Id) == side.Id).ToList();
            var wanted = chosen is not null && choice.Taken is null && path.Needs(chosen, choice.Id) == side.Id;
            var room = needing.Contains(chosen!) ? chosen : needing.OrderByDescending(e => path.Ending(e).Name.Length).FirstOrDefault();
            bool? mine = choice.Taken is null ? null : choice.Taken == side.Id;
            return new EndingsAnswer(choice.Id, side.Id, words.Word, words.Text, closes, room is null ? null : SessionTexts.EndingsFor(ending: path.Ending(room).Name), wanted, mine,
                Sentences(words.Word, words.Text, closes, mine == true ? SessionTexts.EndingsYourChoice : null, wanted ? SessionTexts.EndingsNeededFor(ending: path.Ending(chosen!).Name) : null));
        }
    }
}

/// <summary>A box as placed.</summary>
public sealed record EndingsPlace(EndingsBox Box, double X, double Y, double Width, double Height);

/// <summary>A line as placed: upright, or across at a split.</summary>
public sealed record EndingsLine(string Key, double X, double Y, double Width, double Height, EndingsLight Light, bool Across);

/// <summary>The endings graph laid out (§21): no box over another, nothing wider than the width it was given.</summary>
/// <param name="Narrow">The answers stand under each other, each way indented under its own.</param>
public sealed record EndingsLayout(double Width, double Height, bool Narrow, IReadOnlyList<EndingsPlace> Boxes, IReadOnlyList<EndingsLine> Lines)
{
    /// <summary>Between boxes, over and under a cross line, between columns, the graph's edges.</summary>
    public const double Gap = 12, Drop = 9, Across = 14, Left = 18, Right = 36, Top = 16, Foot = 60, Indent = 12, NarrowGap = 10;

    /// <summary>The widest box, one ending's share, one way alone, the narrowest column; at text factor 1.</summary>
    public const double MaxBox = 420, PerWay = 380, OneWay = 560, MinColumn = 140;

    /// <param name="width">The viewport's width.</param>
    /// <param name="text">The text factor.</param>
    /// <param name="measure">How high a box is at a width.</param>
    public static EndingsLayout Of(EndingsGraph graph, double width, double text, Func<EndingsBox, double, double> measure)
    {
        var room = Math.Max(1, width - Left - Right);
        var ways = Math.Max(1, graph.Endings.Count);
        var narrow = (room - (ways - 1) * Across) / ways < MinColumn * Math.Max(1, 0.95 * text);
        var wide = narrow ? room : Math.Min(room, ways == 1 ? OneWay * text : ways * PerWay * text);
        var pass = new Pass(narrow, narrow ? double.PositiveInfinity : MaxBox * text, measure);
        var height = pass.Height(graph.Items, wide);
        pass.Place(graph.Items, Left, Top, wide, height);
        return new EndingsLayout(width, Top + height + Foot, narrow, pass.Boxes, pass.Lines);
    }

    private sealed class Pass(bool narrow, double maxBox, Func<EndingsBox, double, double> measure)
    {
        private readonly Dictionary<(string, double), double> _heights = [];

        public List<EndingsPlace> Boxes { get; } = [];

        public List<EndingsLine> Lines { get; } = [];

        private double BoxHeight(EndingsBox box, double width)
        {
            var key = (box.Key, Math.Min(width, maxBox));
            return _heights.TryGetValue(key, out var height) ? height : _heights[key] = measure(box, key.Item2);
        }

        // The columns under a split: each answer's share of the width.
        private List<(double X, double Width)> Columns(EndingsSplit split, double x, double width)
        {
            if (narrow)
                return split.Sides.Select(_ => (x + Indent, Math.Max(1, width - Indent))).ToList();
            var free = width - (split.Sides.Count - 1) * Across;
            var spans = split.Sides.Sum(s => s.Span);
            var columns = new List<(double, double)>();
            foreach (var side in split.Sides)
            {
                columns.Add((x, free * side.Span / spans));
                x += free * side.Span / spans + Across;
            }
            return columns;
        }

        private double SideHeight(EndingsSide side, double width) => BoxHeight(side.Answer, width) + (side.Way.Count == 0 ? 0 : Gap + Height(side.Way, width));

        /// <summary>The least height of a column of the graph.</summary>
        public double Height(IReadOnlyList<EndingsItem> items, double width) => (items.Count - 1) * Gap + items.Sum(i => i switch
        {
            EndingsBoxItem box => BoxHeight(box.Box, width),
            EndingsSplit split => BoxHeight(split.Fork, width) + (narrow ? split.Sides.Select((s, n) => NarrowGap + SideHeight(s, Columns(split, 0, width)[n].Width)).Sum()
                : 2 * Drop + split.Sides.Select((s, n) => SideHeight(s, Columns(split, 0, width)[n].Width)).Max()) + (split.Joins ? Gap : 0),
            _ => 0,
        });

        /// <summary>Places a column, its last ending at its foot.</summary>
        public void Place(IReadOnlyList<EndingsItem> items, double x, double y, double width, double height)
        {
            var bottom = y + height;
            var centre = x + width / 2;
            for (var i = 0; i < items.Count; i++)
            {
                if (i > 0)
                {
                    var to = y + Gap;
                    // The free length of a way is one line over its ending.
                    if (items[i] is EndingsBoxItem { Box: EndingsEndBox end } && i == items.Count - 1)
                        to = Math.Max(to, bottom - BoxHeight(end, width));
                    Upright(Key(items[i]), centre, y, to, Light(items[i]));
                    y = to;
                }
                switch (items[i])
                {
                    case EndingsBoxItem box:
                        y = Put(box.Box, x, y, width);
                        break;
                    case EndingsSplit split:
                        // A split that ends its column reaches down to the column's foot, so every ending stands at one height.
                        y = i == items.Count - 1 ? Split(split, x, y, width, bottom - y) : Split(split, x, y, width, Height([split], width));
                        break;
                }
            }
        }

        private double Put(EndingsBox box, double x, double y, double width)
        {
            var own = Math.Min(width, maxBox);
            var height = BoxHeight(box, width);
            Boxes.Add(new EndingsPlace(box, x + (width - own) / 2, y, own, height));
            return y + height;
        }

        private double Split(EndingsSplit split, double x, double y, double width, double height)
        {
            var bottom = y + height;
            var centre = x + width / 2;
            var under = Put(split.Fork, x, y, width);
            var columns = Columns(split, x, width);
            if (narrow)
            {
                y = under;
                for (var i = 0; i < split.Sides.Count; i++)
                    y = Side(split.Sides[i], columns[i], y + NarrowGap, SideHeight(split.Sides[i], columns[i].Width));
                if (split.Joins)
                    Upright("join:" + split.Fork.Key, centre, y, y += Gap, split.Fork.Light);
                return y;
            }
            var top = under + 2 * Drop;
            var most = split.Sides.Any(s => s.Answer.Light == EndingsLight.Way) ? EndingsLight.Way
                : split.Sides.All(s => s.Answer.Light == EndingsLight.Dim) ? EndingsLight.Dim : EndingsLight.Plain;
            Upright("stem:" + split.Fork.Key, centre, under, under + Drop, most);
            for (var i = 0; i < split.Sides.Count; i++)
            {
                var side = split.Sides[i];
                var middle = columns[i].X + columns[i].Width / 2;
                Cross("over:" + side.Answer.Key, centre, middle, under + Drop, side.Answer.Light);
                Upright("drop:" + side.Answer.Key, middle, under + Drop, top, side.Answer.Light);
                var end = Side(side, columns[i], top, bottom - top - (split.Joins ? Gap : 0));
                if (!split.Joins)
                    continue;
                Upright("join:" + side.Answer.Key, middle, end, bottom, side.Answer.Light);
                Cross("under:" + side.Answer.Key, centre, middle, bottom, side.Answer.Light);
            }
            return bottom;
        }

        private double Side(EndingsSide side, (double X, double Width) column, double y, double height)
        {
            var bottom = y + height;
            y = Put(side.Answer, column.X, y, column.Width);
            if (side.Way.Count == 0)
                return y;
            var middle = column.X + column.Width / 2;
            // An ending alone behind its answer still stands at the foot.
            var to = side.Way is [EndingsBoxItem { Box: EndingsEndBox end }] ? Math.Max(y + Gap, bottom - BoxHeight(end, column.Width)) : y + Gap;
            Upright(Key(side.Way[0]), middle, y, to, side.Answer.Light);
            Place(side.Way, column.X, to, column.Width, bottom - to);
            return side.Way[^1] is EndingsBoxItem { Box: EndingsEndBox } or EndingsSplit { Joins: false } ? bottom : to + Height(side.Way, column.Width);
        }

        private static string Key(EndingsItem item) => "to:" + (item is EndingsBoxItem box ? box.Box.Key : ((EndingsSplit)item).Fork.Key);

        private static EndingsLight Light(EndingsItem item) => item is EndingsBoxItem box ? box.Box.Light : ((EndingsSplit)item).Fork.Light;

        private void Upright(string key, double middle, double from, double to, EndingsLight light)
        {
            var thick = light == EndingsLight.Way ? 3 : 2;
            Lines.Add(new EndingsLine(key, middle - thick / 2.0, from, thick, to - from, light, Across: false));
        }

        // Half a line's thickness further than both middles, so the corners close.
        private void Cross(string key, double from, double to, double y, EndingsLight light)
        {
            var thick = light == EndingsLight.Way ? 3 : 2;
            Lines.Add(new EndingsLine(key, Math.Min(from, to) - thick / 2.0, y - 1, Math.Abs(from - to) + thick, thick, light, Across: true));
        }
    }
}
