namespace Shturmap.Session;

/// <summary>
/// A story chapter with endings in the list (docs/QUESTVIEW.md §21, <i>The list</i>): its parts under their stretches' titles
/// with the decisions between them, and the way to an ending as a complete answer.
/// </summary>
public static class EndingsList
{
    /// <summary>The answer's groups (§12, <i>Row identity</i>).</summary>
    public const string Done = "answer:done", InOrder = "answer:order";

    /// <summary>
    /// The chapter's rows in play order, parts of closed endings left out; those of its parts the record doesn't place come
    /// last. A list narrowed to some of its parts keeps those alone.
    /// </summary>
    /// <param name="parts">The chapter's parts as the list has them, in its order.</param>
    /// <param name="all">The list isn't narrowed.</param>
    public static IReadOnlyList<QuestRow> Rows(StoryPath path, IReadOnlyList<QuestRow> parts, bool all)
    {
        var own = parts.ToDictionary(p => p.QuestId, StringComparer.Ordinal);
        var places = new List<(StoryPlace Place, string? Title)>();
        void Walk(IReadOnlyList<StoryNode> nodes)
        {
            foreach (var node in nodes)
                switch (node)
                {
                    case StoryPartsNode stretch:
                        places.AddRange(stretch.Steps.Select(s => ((StoryPlace)s, stretch.Steps.Count > 1 ? stretch.Stretch?.Title : null)));
                        break;
                    case StoryEndNode end when path.IsOpen(end.Ending.Id):
                        places.Add((end.Last, null));
                        break;
                    case StoryForkNode fork:
                        places.Add((fork.Choice, null));
                        foreach (var side in fork.Choice.Fork.Sides.Where(s => s.Endings.Any(path.IsOpen) && fork.Ways.ContainsKey(s.Id)))
                            Walk(fork.Ways[side.Id]);
                        break;
                }
        }
        Walk(path.Nodes);
        var rows = new List<QuestRow>();
        (string? Title, string? Head) last = (null, null);
        foreach (var (place, title) in places)
        {
            var part = own.GetValueOrDefault(place.Part);
            if (!all && part is null)
                continue;
            var over = new[] { title == last.Title ? null : title, EndingsGraph.HeadText(path, last.Head, place.Head) }.OfType<string>().ToList();
            last = (title, place.Head);
            rows.Add(Row(path, place, null, over) with { Chapter = path.Endings.Chapter, Notes = part?.Notes.Where(n => n != part.Progress?.Part && n != part.Progress?.Line).ToList() ?? [] });
        }
        var closed = path.Endings.Parts.Where(p => !p.Endings.Any(path.IsOpen) || p.On.Any(o => path.Known.Answers.TryGetValue(o.Key, out var side) && side != o.Value)).Select(p => p.Part);
        var placed = places.Select(p => p.Place.Part).Concat(closed).ToHashSet(StringComparer.Ordinal);
        rows.AddRange(parts.Where(p => !placed.Contains(p.QuestId)).Select(p => (path.Aside(p.QuestId) is { } aside ? Row(path, aside, null, []) : p)
            with { Chapter = path.Endings.Chapter, Notes = p.Notes.Where(n => n != p.Progress?.Line && (n != p.Progress?.Part || path.Aside(p.QuestId) is null)).ToList() }));
        return rows;
    }

    /// <summary>The way to an ending as an answer; null where the chapter has no such ending.</summary>
    public static QuestAnswer? Answer(StoryPath? path, QuestAsk ask, bool doneShown)
    {
        if (path is null || ask.Ending is not { } ending || path.Endings.Endings.All(e => e.Id != ending))
            return null;
        var state = path.State(ending);
        var way = path.Way(ending);
        // What comes up only sometimes goes once what follows it is done.
        way = way.Where((p, i) => p is not StoryStep { Optional: true } || way.Skip(i).FirstOrDefault(n => n is not StoryStep { Optional: true }) is { } next && !StoryPath.IsBehind(next)).ToList();
        List<QuestAnswerRow> Rows(IEnumerable<StoryPlace> places)
        {
            var rows = new List<QuestAnswerRow>();
            string? last = null;
            foreach (var place in places)
            {
                rows.Add(new QuestAnswerRow(Row(path, place, ending, EndingsGraph.HeadText(path, last, place.Head) is { } head ? [head] : []), 0, "", false, null, []));
                last = place.Head;
            }
            return rows;
        }
        var groups = new List<QuestAnswerGroup>();
        // What is behind the player without being known as done stands in neither: it isn't to do any more.
        var done = way.Where(StoryPath.IsDone).ToList();
        void Add(string id, string head, IEnumerable<StoryPlace> places)
        {
            if (Rows(places) is { Count: > 0 } rows)
                groups.Add(new QuestAnswerGroup(id, head, rows));
        }
        var ordered = state is EndingState.NotRead or EndingState.Closed;
        if (ordered)
            Add(InOrder, SessionTexts.EndingsInOrder, way);
        else
        {
            if (doneShown)
                Add(Done, "", done);
        }
        if (!ordered && state != EndingState.Reached)
        {
            var next = path.Next(ending);
            Add(QuestAnswers.Now, SessionTexts.EndingsNextStep, way.Where(p => ReferenceEquals(p, next) || p == next).Take(1));
            Add(QuestAnswers.After, SessionTexts.EndingsAfterThat, way.Where(p => p != next && !StoryPath.IsBehind(p)));
        }
        groups.Add(new QuestAnswerGroup(QuestAnswers.Goal, SessionTexts.EndingsTheEnding, [new QuestAnswerRow(End(path, ending), 0, "", false, null, [])]));
        var title = SessionTexts.EndingsWayTo(ending: path.Ending(ending).Name);
        return new QuestAnswer(ask, title, Count(path, ending, state), groups, [], Nothing: false, Later: 0, LaterShown: false,
            new QuestGoalGraph(title, Straight: true, 0, 0, false, 0, 0, "", false, [], [])) { Done = ordered ? 0 : done.Count, DoneShown = doneShown };
    }

    private static string Count(StoryPath path, string ending, EndingState state)
    {
        if (state == EndingState.Closed)
            return EndingsGraph.WhyClosed(path, ending) + " " + SessionTexts.EndingsWouldBe;
        if (state == EndingState.Reached)
            return SessionTexts.EndingsYouReached;
        var ahead = path.Ahead(ending);
        return state == EndingState.NotRead
            ? ahead.Parts == ahead.Most ? SessionTexts.EndingsAll(parts: ahead.Parts, decisions: ahead.Decisions) : SessionTexts.EndingsAllCase(least: ahead.Parts, most: ahead.Most, decisions: ahead.Decisions)
            : ahead.Parts == ahead.Most ? SessionTexts.EndingsAhead(parts: ahead.Parts, decisions: ahead.Decisions)
            : ahead.Passed ? SessionTexts.EndingsAheadEither(least: ahead.Parts, most: ahead.Most, decisions: ahead.Decisions) : SessionTexts.EndingsAheadCase(least: ahead.Parts, most: ahead.Most, decisions: ahead.Decisions);
    }

    // A part or a decision as a row; toward an ending a decision says the answer that one needs.
    private static QuestRow Row(StoryPath path, StoryPlace place, string? ending, IReadOnlyList<string> over)
    {
        var row = path.Row(place.Part);
        if (place is StoryStep step)
        {
            var said = EndingsGraph.Row(path, step);
            return row with
            {
                Name = step.Title, Kind = step.Kind, Mark = Mark(step.Done, step.Now, path.Read), Progress = null, Notes = [],
                Way = new QuestWay(said.Key, over, said.Name) { Step = said },
            };
        }
        var choice = (StoryChoice)place;
        var word = choice.Taken is { } taken ? choice.Words.Sides[taken].Done : choice.Passed ? SessionTexts.EndingsNotKnown
            : ending is not null && choice.Words.Decides ? path.Needs(ending, choice.Id) is { } side
                ? choice.Words.AnyTime ? choice.Words.Sides[side].Word : SessionTexts.EndingsForAnswer(ending: path.Ending(ending).Name, answer: EndingsGraph.Inside(choice.Words, side)) : null
            : choice.Words.Timed ? SessionTexts.EndingsInTime : choice.Words.Decides ? null : SessionTexts.EndingsEitherWay;
        var line = string.Join(" · ", new[] { path.Number(choice.Part), word }.OfType<string>());
        var now = choice.Now && choice.Taken is null;
        return row with
        {
            Name = choice.Words.Question, Mark = Mark(choice.Taken is not null, now, path.Read), Progress = null, Notes = [],
            Way = new QuestWay("fork:" + choice.Id, over, EndingsGraph.Sentences(choice.Words.Question, line, now ? choice.Words.Timed ? SessionTexts.EndingsRunningNow : SessionTexts.EndingsDecideNow : EndingsGraph.Settles(path, choice)))
                { Decides = choice.Words.Decides, Line = line },
        };
    }

    private static QuestRow End(StoryPath path, string ending)
    {
        var (name, reward) = (path.Ending(ending).Name, EndingsGraph.Reward(path.Words.Endings[ending].Rewards));
        return path.Row(path.Ending(ending).Last) with
        {
            Name = name, Mark = QuestMark.NotSeen, Progress = null, Notes = [],
            Way = new QuestWay("end:" + ending, [], EndingsGraph.Sentences(name, EndingsGraph.StateWord(path.State(ending)), reward)) { Line = reward },
        };
    }

    private static QuestMark Mark(bool done, bool now, bool read) => done ? QuestMark.Done : now ? QuestMark.Active : read ? QuestMark.NotSeen : QuestMark.Story;
}
