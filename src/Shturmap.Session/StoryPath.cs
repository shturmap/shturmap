using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session;

/// <summary>An ending's state (docs/QUESTVIEW.md §21).</summary>
public enum EndingState
{
    /// <summary>Nothing of the chapter was read: no state word.</summary>
    NotRead,
    Open,

    /// <summary>The only one left.</summary>
    Yours,
    Closed,

    /// <summary>Its last part is done.</summary>
    Reached,
}

/// <summary>Where a part stands on the way.</summary>
public enum StoryStepState
{
    NotRead,
    NotStarted,

    /// <summary>The player is past it, but whether his way led through it only an answer not known tells: no tick, and not
    /// ahead of him either.</summary>
    Behind,
    Active,
    Done,
}

/// <summary>A place on the way to an ending: a part or a decision.</summary>
public abstract record StoryPlace(string Part)
{
    /// <summary>What the player should know first of it: a head's key among <see cref="StoryWords.Heads"/>, for a part that
    /// holds for one answer not given yet or comes up only sometimes; null for any other.</summary>
    public string? Head { get; init; }
}

/// <summary>A part as the graph, the list and the details show it.</summary>
/// <param name="Continued">The part after the decision it goes on behind.</param>
/// <param name="Optional">It comes up only sometimes: counted nowhere.</param>
public sealed record StoryStep(string Part, string Title, ObjectiveKind Kind, StoryStepState State, bool Continued, bool Optional) : StoryPlace(Part)
{
    /// <summary>"Active", "Probably active · last seen 2 h ago", "Done"; null where there is nothing to say.</summary>
    public string? Word { get; init; }

    public bool Done => State == StoryStepState.Done;

    public bool Now => State == StoryStepState.Active;
}

/// <summary>A decision on the way.</summary>
/// <param name="Taken">The side known as taken; null while it is open.</param>
/// <param name="Now">Its part is active.</param>
public sealed record StoryChoice(string Id, string Part, StoryForkWords Words, StoryFork Fork, string? Taken, bool Now) : StoryPlace(Part)
{
    /// <summary>The player is past it, but nothing read says which answer he gave.</summary>
    public bool Passed { get; init; }
}

/// <summary>A node of the graph of decisions (§21, <i>The graph</i>), in play order.</summary>
public abstract record StoryNode;

/// <summary>One part, or the parts between two decisions, in play order.</summary>
/// <param name="Stretch">The stretch; null for a part that stands by itself.</param>
public sealed record StoryPartsNode(StoryStretch? Stretch, IReadOnlyList<StoryStep> Steps) : StoryNode;

/// <param name="Ways">What follows each answer until the ways join again or end, by side; empty for a decision that no way
/// splits at.</param>
public sealed record StoryForkNode(StoryChoice Choice, IReadOnlyDictionary<string, IReadOnlyList<StoryNode>> Ways) : StoryNode;

/// <param name="Last">The last raid's part.</param>
public sealed record StoryEndNode(StoryEnding Ending, StoryStep Last) : StoryNode;

/// <summary>What is still ahead on the way to an ending, or all of it where nothing is read.</summary>
/// <param name="Most">More parts than <paramref name="Parts"/> where a decision not made yet changes how many; else the same.</param>
public sealed record StoryAhead(int Parts, int Most, int Decisions)
{
    /// <summary>A decision behind the player whose answer isn't known is what changes how many.</summary>
    public bool Passed { get; init; }
}

/// <summary>
/// The ways through a story chapter with endings, as far as the player's screenshots and the log tell where he stands
/// (docs/QUESTVIEW.md §21). Pure: from the data, the chapter's record and its words, the readings and the quests' states.
/// </summary>
public sealed class StoryPath
{
    private readonly GameData _data;
    private readonly StoryView _story;
    private readonly IReadOnlyDictionary<string, QuestStatus> _quests;
    private readonly Dictionary<string, StoryStepState> _states = new(StringComparer.Ordinal);
    private readonly HashSet<string> _passed;

    private StoryPath(GameData data, StoryView story, IReadOnlyDictionary<string, QuestStatus> quests, StoryEndings endings)
    {
        (_data, _story, _quests, Endings) = (data, story, StoryProgress.WithActive(data, quests, story), endings);
        Words = endings.Words!;
        Chapter = story.Of(endings.Chapter);
        Known = StoryWays.Known(data, endings, story.Chapters.Where(c => c.Value.Record is not null).ToDictionary(c => c.Key, c => c.Value.Record!, StringComparer.Ordinal), quests);
        foreach (var part in Words.Titles.Keys)
            _states[part] = StateOf(part);
        var behind = Behind();
        _passed = endings.Forks.Where(f => !Known.Answers.ContainsKey(f.Id) && (behind.Contains(Words.Forks[f.Id].Part)
            || endings.Parts.All(p => p.Part != Words.Forks[f.Id].Part) && endings.Parts.Any(p => p.On.ContainsKey(f.Id) && (behind.Contains(p.Part) || Begun(p.Part)))))
            .Select(f => f.Id).ToHashSet(StringComparer.Ordinal);
        // Another chapter's part lies before this one's: with one of these begun it is behind the player.
        if (endings.Parts.Any(p => Begun(p.Part)))
            behind.UnionWith(Words.Titles.Keys.Where(t => endings.Parts.All(p => p.Part != t)));
        var stand = Words.Titles.Keys.ToDictionary(p => p, p => Standing(p, behind.Contains(p)), StringComparer.Ordinal);
        foreach (var (part, state) in stand)
            _states[part] = state;
        // Where nothing is surely active, what probably started is where the player is.
        if (Read && endings.Parts.All(p => _states[p.Part] != StoryStepState.Active))
            foreach (var part in endings.Parts.Where(p => Chapter.Record!.Parts.GetValueOrDefault(p.Part) == StoryPartState.ProbablyStarted
                && _states[p.Part] == StoryStepState.NotStarted && _quests.GetValueOrDefault(p.Part) is { CanBeWorkedOn: true }))
                _states[part.Part] = StoryStepState.Active;
        Nodes = Tree(Known.Answers);
    }

    /// <summary>The chapter's ways; null for a chapter without endings or without the words for them.</summary>
    public static StoryPath? Of(GameData data, StoryView story, IReadOnlyDictionary<string, QuestStatus> quests, string? chapter) =>
        chapter is not null && data.QuestCorrections?.StoryEndings.FirstOrDefault(e => e.Chapter == chapter) is { Words: not null } endings && data.Tasks.ContainsKey(chapter)
            ? new StoryPath(data, story, quests, endings) : null;

    /// <summary>The chapter with endings a quest belongs to, itself or as one of its parts; null for any other.</summary>
    public static string? ChapterOf(GameData data, string? questId) =>
        questId is not null && (QuestFacts.Of(data).ChapterOf.GetValueOrDefault(questId) ?? questId) is var chapter
            && data.QuestCorrections?.StoryEndings.Any(e => e.Chapter == chapter && e.Words is not null) == true ? chapter : null;

    public StoryEndings Endings { get; }

    public StoryWords Words { get; }

    public StoryChapterState Chapter { get; }

    public StoryKnown Known { get; }

    /// <summary>The chapter's wiki page.</summary>
    public string? WikiLink => _data.Tasks[Endings.Chapter].WikiLink;

    /// <summary>A decision as it stands, wherever the answers given leave it.</summary>
    public StoryChoice Choice(string fork) => Words.Order.SelectMany(Way).OfType<StoryChoice>().FirstOrDefault(c => c.Id == fork)
        ?? new StoryChoice(fork, Words.Forks[fork].Part, Words.Forks[fork], Endings.Forks.First(f => f.Id == fork), Known.Answers.GetValueOrDefault(fork), false) { Passed = _passed.Contains(fork) };

    public string ChapterName => _data.Tasks[Endings.Chapter].Name;

    /// <summary>The chapter was read at least once.</summary>
    public bool Read => Chapter.Record is not null;

    /// <summary>The whole graph as the answers given leave it: parts of the other answer of a decision on the price are
    /// left out, every ending's way stands.</summary>
    public IReadOnlyList<StoryNode> Nodes { get; }

    /// <summary>The endings from left to right.</summary>
    public IEnumerable<StoryEnding> Order => Words.Order.Select(Ending);

    public StoryEnding Ending(string id) => Endings.Endings.First(e => e.Id == id);

    public bool IsOpen(string ending) => Known.Open.Contains(ending);

    public EndingState State(string ending) =>
        !IsOpen(ending) ? EndingState.Closed
        : !Read ? EndingState.NotRead
        : _states.GetValueOrDefault(Ending(ending).Last) == StoryStepState.Done ? EndingState.Reached
        : Known.Open.Count == 1 ? EndingState.Yours : EndingState.Open;

    /// <summary>The ending reached; null while none is.</summary>
    public string? Reached => Known.Open.FirstOrDefault(e => State(e) == EndingState.Reached);

    /// <summary>The decision that closed an ending and the answer that did; null for an open one.</summary>
    public (string Fork, string Side)? ClosedBy(string ending)
    {
        foreach (var fork in Endings.Forks)
            if (Known.Answers.TryGetValue(fork.Id, out var side) && !fork.Sides.First(s => s.Id == side).Endings.Contains(ending))
                return (fork.Id, side);
        return null;
    }

    /// <summary>The endings an answer closes for good, among those it can still matter for: every ending the decision's own
    /// way leads to.</summary>
    public IReadOnlyList<string> Closes(string fork, string side)
    {
        var all = Endings.Forks.First(f => f.Id == fork).Sides;
        var leaves = all.First(s => s.Id == side).Endings;
        return Words.Order.Where(e => On(fork).Contains(e) && !leaves.Contains(e)).ToList();
    }

    /// <summary>The endings whose way a decision stands on.</summary>
    public IReadOnlyList<string> On(string fork)
    {
        var part = Words.Forks[fork].Part;
        return Endings.Parts.FirstOrDefault(p => p.Part == part)?.Endings is { } own ? Words.Order.Where(own.Contains).ToList() : Words.Order;
    }

    /// <summary>The answer an ending needs of a decision; null where either will do or its way doesn't meet it.</summary>
    public string? Needs(string ending, string fork) =>
        On(fork).Contains(ending) && Endings.Forks.First(f => f.Id == fork).Sides.Where(s => s.Endings.Contains(ending)).ToList() is [var only] ? only.Id : null;

    /// <summary>The way to an ending: its parts and decisions in play order. While a decision that changes only the way isn't
    /// made, both of its ways stand one after the other, each part under its head.</summary>
    public IReadOnlyList<StoryPlace> Way(string ending)
    {
        var way = new List<StoryPlace>();
        void Walk(IReadOnlyList<StoryNode> nodes)
        {
            foreach (var node in nodes)
                switch (node)
                {
                    case StoryPartsNode parts:
                        way.AddRange(parts.Steps);
                        break;
                    case StoryEndNode end when end.Ending.Id == ending:
                        way.Add(end.Last);
                        break;
                    case StoryForkNode fork:
                        way.Add(fork.Choice);
                        foreach (var (side, kids) in fork.Ways.Where(w => fork.Choice.Words.Decides ? Needs(ending, fork.Choice.Id) == w.Key : true))
                        {
                            var from = way.Count;
                            Walk(kids);
                            if (!fork.Choice.Words.Decides && fork.Choice.Taken is null)
                                for (var i = from; i < way.Count; i++)
                                    way[i] = way[i] with { Head = way[i].Head ?? StoryWords.Head(fork.Choice.Id, side) };
                        }
                        break;
                }
        }
        Walk(Nodes);
        return way;
    }

    /// <summary>What is still ahead on the way to an ending, its last raid included.</summary>
    public StoryAhead Ahead(string ending)
    {
        var whole = Way(ending);
        var way = whole.Where(p => !IsBehind(p) && p is not StoryStep { Optional: true }).ToList();
        // Parts of the chapter itself, once each.
        var own = Endings.Parts.Select(p => p.Part).ToHashSet(StringComparer.Ordinal);
        return Count(way.Select(p => p.Part).Where(own.Contains).Distinct()) with
        {
            Decisions = way.Count(p => p is StoryChoice), Passed = whole.Any(p => p is StoryChoice { Passed: true }),
        };
    }

    /// <summary>How many of these parts the player will have: fewer and more where an answer not given yet changes it. What
    /// only a time limit missed brings isn't counted before it is.</summary>
    public StoryAhead Count(IEnumerable<string> parts)
    {
        var own = Endings.Parts.ToDictionary(p => p.Part, p => p.On, StringComparer.Ordinal);
        IReadOnlyDictionary<string, string> On(string part) => own.GetValueOrDefault(part) ?? new Dictionary<string, string>();
        var open = Endings.Forks.Where(f => !Known.Answers.ContainsKey(f.Id)).ToList();
        var counted = parts.Where(p => !open.Any(f => Words.Forks[f.Id].Timed && On(p).ContainsKey(f.Id))).ToList();
        // A decision whose answer all of them wait for alike changes nothing between them.
        var counts = open.Where(f => counted.Where(own.ContainsKey).Select(p => On(p).GetValueOrDefault(f.Id)).Distinct().Count() > 1)
            .SelectMany(f => f.Sides.Select(s => counted.Count(p => On(p).GetValueOrDefault(f.Id) is not { } on || on == s.Id))).DefaultIfEmpty(counted.Count).ToList();
        return new StoryAhead(counts.Min(), counts.Max(), 0);
    }

    /// <summary>A line of the words holds for the answers given and those still open.</summary>
    public bool Holds(StoryLine line) => line.On.All(o => o.Value.Contains(Known.Answers.GetValueOrDefault(o.Key) ?? StoryLine.Undecided));

    public static bool IsDone(StoryPlace place) => place is StoryStep { Done: true } or StoryChoice { Taken: not null };

    /// <summary>It is behind the player, known as done or not.</summary>
    public static bool IsBehind(StoryPlace place) => IsDone(place) || place is StoryStep { State: StoryStepState.Behind } or StoryChoice { Passed: true };

    /// <summary>The ending the next steps lead to: the one chosen while it is open, else the first open one.</summary>
    public string Toward(string? chosen) => chosen is not null && IsOpen(chosen) ? chosen : Words.Order.First(IsOpen);

    /// <summary>The next step on a way: the first part or decision that is active, else the first one not behind the player; null at the end.</summary>
    public StoryPlace? Next(string ending)
    {
        var way = Way(ending).Where(p => p is not StoryStep { Optional: true }).ToList();
        return way.FirstOrDefault(p => p is StoryStep { Now: true } or StoryChoice { Now: true, Taken: null }) ?? way.FirstOrDefault(p => !IsBehind(p));
    }

    /// <summary>The next decision on a way not made yet, and how many parts lie before it from where the player is.</summary>
    public (StoryChoice Choice, int Parts)? NextChoice(string ending)
    {
        var way = Way(ending);
        var from = Read && Next(ending) is { } next ? way.ToList().IndexOf(next) : 0;
        for (var i = Math.Max(0, from); i < way.Count; i++)
            if (way[i] is StoryChoice { Taken: null, Passed: false } choice)
                return (choice, way.Skip(from).Take(i - from).Where(p => p is StoryStep { Optional: false } && !IsBehind(p) && Together(p.Part, choice.Part)).Select(p => p.Part).Distinct().Count());
        return null;
    }

    // Both can lie on one way: no decision puts them on different answers.
    private bool Together(string part, string other) => Sides(part) is var a && Sides(other) is var b && a.All(s => b.GetValueOrDefault(s.Key, s.Value) == s.Value);

    /// <summary>The first decision to make now, on an open ending's way; null while none is.</summary>
    public StoryChoice? DecideNow(string? chosen) =>
        Words.Order.Where(IsOpen).OrderBy(e => e == chosen ? 0 : 1).SelectMany(Way).OfType<StoryChoice>().FirstOrDefault(c => c is { Now: true, Taken: null });

    /// <summary>The parts during or after the last raid of an ending: no step of its way.</summary>
    public IReadOnlyList<string> Afterwards(string ending) =>
        Endings.Parts.Where(p => p.Aside && p.Endings.Contains(ending) && Words.Stretches.All(s => s.Parts.All(x => x.Part != p.Part))).Select(p => p.Part).ToList();

    /// <summary>The trader's quest that closes an ending and that nobody announces; null for a chapter without one.</summary>
    public (string Fork, string Ending, string Trader, string Quest)? Rival
    {
        get
        {
            foreach (var fork in Endings.Forks.Where(f => Words.Forks[f.Id].AnyTime))
                foreach (var side in fork.Sides)
                    if (Closes(fork.Id, side.Id).FirstOrDefault() is { } ending && side.When.Select(w => _data.Tasks.GetValueOrDefault(w.Quest)).OfType<ApiTask>().FirstOrDefault() is { } quest)
                        return (fork.Id, ending, _data.TraderName(quest.Trader), quest.Name);
            return null;
        }
    }

    /// <summary>A part of the record that is no step of a way: during or after the last raid; null for any other.</summary>
    public StoryStep? Aside(string part) => Endings.Parts.Any(p => p.Part == part && p.Aside) && Words.Titles.ContainsKey(part) ? Step(part, null, false, false) : null;

    /// <summary>A part as the list's row has it.</summary>
    internal QuestRow Row(string part) => QuestList.Row(_data, _quests, _data.Tasks[part], _story);

    /// <summary>The endings that need a part: none for one that comes up only sometimes, during or after the last raid.</summary>
    public IReadOnlyList<string> OnTheWay(string part) =>
        Endings.Parts.FirstOrDefault(p => p.Part == part) is not { } own ? Words.Order : own.Aside ? [] : Words.Order.Where(own.Endings.Contains).ToList();

    /// <summary>The endings a part leads to; every one for another chapter's.</summary>
    public IReadOnlyList<string> On(StoryStep step) => Endings.Parts.FirstOrDefault(p => p.Part == step.Part)?.Endings is { } own ? Words.Order.Where(own.Contains).ToList() : Words.Order;

    /// <summary>What the player goes out to do in a part: as the record says, else as its objectives do.</summary>
    public ObjectiveKind Kind(string part) => Endings.Kinds.TryGetValue(part, out var kind) ? kind : _data.Tasks.TryGetValue(part, out var task) ? QuestCards.KindOf(task) : ObjectiveKind.Trader;

    /// <summary>Only the wiki tells of the part.</summary>
    public bool IsFromWiki(string part) => _data.Tasks.GetValueOrDefault(part)?.Story?.WikiLicence is not null;

    /// <summary>The chapter and the number of a part of another chapter; null for one of this chapter's.</summary>
    public (string Chapter, int Number)? Elsewhere(string part) =>
        QuestFacts.Of(_data).ChapterOf.GetValueOrDefault(part) is { } chapter && chapter != Endings.Chapter
            ? (_data.Tasks[chapter].Name, QuestFacts.Of(_data).Chapters[chapter].ToList().IndexOf(part) + 1) : null;

    /// <summary>"Part 7", or "Falling Skies · part 13" for another chapter's.</summary>
    public string Number(string part) =>
        QuestFacts.Of(_data).Chapters.GetValueOrDefault(Endings.Chapter)?.ToList().IndexOf(part) is >= 0 and var i ? SessionTexts.EndingsPart(number: i + 1)
            : Label(part);

    /// <summary>"The Ticket · part 7": the name a part has everywhere else.</summary>
    public string Label(string part) => _data.Tasks.TryGetValue(part, out var task) ? QuestList.Label(_data, task) : part;

    // ---- where the player stands ----

    private StoryStepState StateOf(string part)
    {
        var status = _quests.GetValueOrDefault(part);
        StoryPartState? read = QuestFacts.Of(_data).ChapterOf.GetValueOrDefault(part) is { } chapter && _story.Of(chapter).Record?.Parts.TryGetValue(part, out var r) == true ? r : null;
        // A part over is behind the player, failed or not: the game fails some on every way.
        if (status?.State is QuestState.Completed or QuestState.Failed || read is StoryPartState.Done or StoryPartState.Failed)
            return StoryStepState.Done;
        if (status?.State == QuestState.Active && read != StoryPartState.ProbablyStarted)
            return StoryStepState.Active;
        return Read ? StoryStepState.NotStarted : StoryStepState.NotRead;
    }

    // The answers a part lies on alone, by decision: for another chapter's part the one it shows.
    private IReadOnlyDictionary<string, string> Sides(string part) => Endings.Parts.FirstOrDefault(p => p.Part == part)?.On
        ?? Endings.Forks.Select(f => (f.Id, Sides: f.Sides.Where(s => s.When.Any(w => w.Quest == part)).Select(s => s.Id).ToList())).Where(f => f.Sides.Count == 1)
            .ToDictionary(f => f.Id, f => f.Sides[0], StringComparer.Ordinal);

    // Every ending still open needs it: only such a part tells where the player is. One of an ending among several open is
    // one the game shows on another way too.
    private bool OnEveryWay(string part) => Endings.Parts.FirstOrDefault(p => p.Part == part) is { } own && Known.Open.IsSubsetOf(own.Endings);

    private bool Begun(string part) => _states[part] is StoryStepState.Active or StoryStepState.Done;

    // The parts that lie before one the player has reached: by what each needs, by the order of play, and all of an ending's
    // before its last raid. Of a decision not known that is both answers' parts.
    private HashSet<string> Behind()
    {
        var own = Endings.Parts.ToDictionary(p => p.Part, StringComparer.Ordinal);
        var behind = new HashSet<string>(StringComparer.Ordinal);
        var reached = own.Keys.Where(p => Begun(p) && OnEveryWay(p)).ToList();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var from = new Stack<string>(reached);
        while (from.TryPop(out var part))
        {
            if (!seen.Add(part))
                continue;
            IEnumerable<string> needs = _data.Tasks.TryGetValue(part, out var task) ? (task.TaskRequirements ?? []).Where(r => r.Status?.Contains("active") != true).Select(r => r.Task) : [];
            foreach (var need in needs.Concat(own[part].After).Where(own.ContainsKey))
            {
                // One that goes on behind a decision isn't over at that decision.
                if (!Words.FirstTitles.ContainsKey(need) || Words.Forks.Values.All(f => f.Part != part))
                    behind.Add(need);
                from.Push(need);
            }
        }
        // A part nothing waits for (a time to wait out) lies before what comes later in play order all the same. Not one done
        // beside others or at any time, nor one of the other answer.
        var order = Endings.Parts.Select(p => p.Part).ToList();
        bool Beside(string part) => Words.FirstTitles.ContainsKey(part) || Words.Forks.Values.Any(f => f.AnyTime && f.Part == part)
            || _data.Tasks.TryGetValue(part, out var task) && (task.TaskRequirements ?? []).Any(r => r.Status?.Contains("active") == true);
        var passed = reached.Concat(behind).ToList();
        behind.UnionWith(own.Values.Where(p => !p.Aside && OnEveryWay(p.Part) && !Beside(p.Part)
            && passed.Any(q => order.IndexOf(q) > order.IndexOf(p.Part) && Together(p.Part, q))).Select(p => p.Part));
        foreach (var ending in Endings.Endings.Where(e => reached.Contains(e.Last)))
            behind.UnionWith(own.Values.Where(p => !p.Aside && p.Part != ending.Last && p.Endings.Contains(ending.Id)).Select(p => p.Part));
        return behind;
    }

    // A part's state with what the rest of the chapter tells of it. Done is what was read as done, or what lies behind the
    // player on every way that is still possible.
    private StoryStepState Standing(string part, bool behind)
    {
        var state = _states[part];
        var own = Endings.Parts.Any(p => p.Part == part);
        // Worked out from a later part that two ways share, it may lie on the other one.
        if (state == StoryStepState.Done && own && !OnEveryWay(part) && !WasSeen(part))
            state = Read ? StoryStepState.NotStarted : StoryStepState.NotRead;
        var sides = Sides(part);
        if (sides.Keys.Where(f => !Known.Answers.ContainsKey(f)).ToList() is { Count: > 0 } open)
            return state == StoryStepState.Active ? state
                : state == StoryStepState.Done || (own ? behind : open.Any(_passed.Contains)) ? StoryStepState.Behind : state;
        return behind && (state != StoryStepState.Active || !own && sides.Count > 0) && sides.All(s => Known.Answers[s.Key] == s.Value) ? StoryStepState.Done : state;
    }

    // The log names it, or a line of it was read on the screen.
    private bool WasSeen(string part) => _quests.GetValueOrDefault(part)?.State is QuestState.Completed or QuestState.Failed
        || Chapter.Record is { } record && _data.Tasks.TryGetValue(part, out var task) && (task.Objectives ?? []).Any(o => record.ObjectiveWords.ContainsKey(o.Id));

    private StoryStep Step(string part, string? title, bool continued, bool optional)
    {
        var state = _states.GetValueOrDefault(part);
        var next = Words.Forks.FirstOrDefault(f => Words.FirstTitles.ContainsKey(part) && Endings.Parts.Any(p => p.Part == f.Value.Part && p.After.Contains(part)));
        // A part that goes on behind a decision is over before it once the decision stands or is made, and begins again behind it.
        if (next.Key is { } fork && state != StoryStepState.NotRead)
        {
            var past = Known.Answers.ContainsKey(fork) || _states.GetValueOrDefault(next.Value.Part) is StoryStepState.Active or StoryStepState.Done;
            state = continued ? Known.Answers.ContainsKey(fork) ? state : StoryStepState.NotStarted : past ? StoryStepState.Done : state;
        }
        var word = state switch
        {
            StoryStepState.Done => StateOf(part) == StoryStepState.Done && _data.Tasks.TryGetValue(part, out var t) && _story.Note(_data, _quests, t)?.Part is { } said ? said : SessionTexts.QuestViewDone,
            StoryStepState.NotRead => SessionTexts.StoryNotRead,
            StoryStepState.Active => _data.Tasks.TryGetValue(part, out var t) ? _story.Note(_data, _quests, t)?.Part ?? SessionTexts.QuestActive : SessionTexts.QuestActive,
            StoryStepState.Behind => null,
            // Not started says nothing; what probably started, or waits for another part, does.
            _ => _states.GetValueOrDefault(part) == state && Chapter.Record?.Parts.GetValueOrDefault(part) == StoryPartState.ProbablyStarted
                && _data.Tasks.TryGetValue(part, out var t) ? _story.Note(_data, _quests, t)?.Part : null,
        };
        return new StoryStep(part, title ?? (continued ? null : Words.FirstTitles.GetValueOrDefault(part)) ?? Words.Titles[part],
            Kind(part), state, continued, optional) { Word = word };
    }

    // ---- the graph, from the record alone ----

    private sealed record Unit(StoryNode Node, IReadOnlyList<string> Endings, IReadOnlyDictionary<string, string> On);

    private IReadOnlyList<StoryNode> Tree(IReadOnlyDictionary<string, string> answers)
    {
        var own = Endings.Parts.ToDictionary(p => p.Part, StringComparer.Ordinal);
        bool Holds(StoryWayPart part) => part.On.All(o => !answers.TryGetValue(o.Key, out var side) || side == o.Value);
        // The head of a part that holds for one answer: the last of its decisions still open.
        string? HeadOf(StoryWayPart part) => Endings.Forks.Where(f => part.On.ContainsKey(f.Id) && !answers.ContainsKey(f.Id)).Select(f => StoryWords.Head(f.Id, part.On[f.Id])).LastOrDefault();
        var choices = Words.Forks.ToDictionary(f => f.Value.Part, f => f.Key, StringComparer.Ordinal);
        StoryForkNode Fork(string id) => new(new StoryChoice(id, Words.Forks[id].Part, Words.Forks[id], Endings.Forks.First(f => f.Id == id), answers.GetValueOrDefault(id),
            !_passed.Contains(id) && _states.GetValueOrDefault(Words.Forks[id].Part) == StoryStepState.Active) { Passed = _passed.Contains(id) }, new Dictionary<string, IReadOnlyList<StoryNode>>());

        var units = new List<Unit>();
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var stretched = new HashSet<string>(StringComparer.Ordinal);
        foreach (var part in Endings.Parts)
        {
            if (choices.TryGetValue(part.Part, out var id))
            {
                if (Holds(part))
                    units.Add(new Unit(Fork(id) is var fork ? fork with { Choice = fork.Choice with { Head = HeadOf(part) } } : fork, part.Endings, part.On));
            }
            else if (Words.Stretches.FirstOrDefault(s => s.Parts.Any(p => p.Part == part.Part && !p.Continued && !p.Optional)) is { } stretch)
            {
                if (!placed.Add(stretch.Id))
                    continue;
                var inside = stretch.Parts.Where(p => !own.TryGetValue(p.Part, out var o) || Holds(o)).ToList();
                var core = inside.Where(p => !p.Optional && own.ContainsKey(p.Part)).Select(p => own[p.Part]).ToList();
                if (core.Count == 0)
                    continue;
                // What every part of it holds for, the stretch does; a part of it for less says so by its head.
                var on = core[0].On.Where(o => core.All(c => c.On.GetValueOrDefault(o.Key) == o.Value)).ToDictionary(o => o.Key, o => o.Value, StringComparer.Ordinal);
                var steps = inside.Where(p => !p.Optional || stretched.Add(p.Part)).Select(p => Step(p.Part, p.Title, p.Continued, p.Optional) with
                {
                    Head = p.Optional ? p.Part : own.TryGetValue(p.Part, out var o) && o.On.Any(x => !on.ContainsKey(x.Key)) ? HeadOf(o) : null,
                }).ToList();
                units.Add(new Unit(new StoryPartsNode(stretch, steps), core.Skip(1).Aggregate((IEnumerable<string>)core[0].Endings, (e, p) => e.Intersect(p.Endings)).ToList(), on));
            }
            else if (!part.Aside && Holds(part))
                units.Add(new Unit(Endings.Endings.FirstOrDefault(e => e.Last == part.Part) is { } ending ? new StoryEndNode(ending, Step(part.Part, null, false, false))
                    : new StoryPartsNode(null, [Step(part.Part, null, false, false) with { Head = HeadOf(part) }]), part.Endings, part.On));
        }
        // A decision made in another chapter stands before the first part its answers part.
        foreach (var fork in Words.Forks.Where(f => !own.ContainsKey(f.Value.Part)))
            if (units.FindIndex(u => u.On.ContainsKey(fork.Key)) is >= 0 and var at)
                units.Insert(at, new Unit(Fork(fork.Key), Words.Order, new Dictionary<string, string>()));
        return Nest(units, Words.Order.ToHashSet(StringComparer.Ordinal));

        List<StoryNode> Nest(List<Unit> rest, IReadOnlySet<string> endings)
        {
            var nodes = new List<StoryNode>();
            for (var i = 0; i < rest.Count; i++)
            {
                if (rest[i].Node is not StoryForkNode fork)
                {
                    nodes.Add(rest[i].Node);
                    continue;
                }
                var after = rest[(i + 1)..];
                var sides = fork.Choice.Fork.Sides;
                if (fork.Choice.Words.Decides)
                {
                    var ways = sides.ToDictionary(s => s.Id, s => s.Endings.Where(endings.Contains).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
                    // Two answers that both lead on split the graph; where only one does, the way goes on under the decision.
                    if (ways.Count(w => after.Any(u => u.Endings.All(w.Value.Contains))) > 1)
                    {
                        nodes.Add(fork with { Ways = ways.ToDictionary(w => w.Key, w => (IReadOnlyList<StoryNode>)Nest(after.Where(u => u.Endings.All(w.Value.Contains)).ToList(), w.Value), StringComparer.Ordinal) });
                        return nodes;
                    }
                }
                else if (after.TakeWhile(u => u.On.ContainsKey(fork.Choice.Id)).ToList() is { Count: > 0 } split)
                {
                    nodes.Add(fork with { Ways = sides.Where(s => fork.Choice.Taken is null || fork.Choice.Taken == s.Id).ToDictionary(s => s.Id,
                        s => (IReadOnlyList<StoryNode>)Nest(split.Where(u => u.On[fork.Choice.Id] == s.Id).ToList(), endings), StringComparer.Ordinal) });
                    i += split.Count;
                    continue;
                }
                nodes.Add(fork);
            }
            return nodes;
        }
    }
}
