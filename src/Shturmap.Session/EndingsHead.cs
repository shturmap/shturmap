using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>An ending as a card above its chapter's graph (docs/QUESTVIEW.md §21, <i>Above the graph</i>).</summary>
/// <param name="Short">What it is, in a few words.</param>
/// <param name="State">"Open", "Your ending"; empty while nothing is read.</param>
/// <param name="Tip">How to get there, and for a closed one what closed it.</param>
/// <param name="Said">What a screen reader says of it.</param>
public sealed record EndingsCard(string Ending, string Name, string Short, EndingState Known, string State, string Reward, bool Chosen, string Tip, string Said);

/// <summary>A box over the graph: the next step, the next decision, what must be decided now, or that it is over.</summary>
/// <param name="Head">Its head; an alert's stands in Amber.</param>
/// <param name="Line">What it says, or what stands under <paramref name="Title"/>.</param>
public sealed record EndingsNote(string Head, string Line)
{
    /// <summary>What a click shows, as the graph names it: "part:…", "fork:…"; null for a box with words alone.</summary>
    public string? Key { get; init; }

    /// <summary>The part's title or the decision's question; null for words alone.</summary>
    public string? Title { get; init; }

    /// <summary>"For Savior: accept.", after the title.</summary>
    public string? Wanted { get; init; }

    /// <summary>The part's kind; null for a decision.</summary>
    public ObjectiveKind? Kind { get; init; }

    /// <summary>The decision decides the ending; null for a part.</summary>
    public bool? Decides { get; init; }

    /// <summary>It can't wait: it takes the place of the others.</summary>
    public bool Alert { get; init; }

    public string Said => EndingsGraph.Sentences(Head, Title, Wanted, Line);
}

/// <summary>What stands over the endings graph (§21, <i>Above the graph</i>).</summary>
/// <param name="Line">"The Ticket · Show the way to".</param>
/// <param name="Rival">The decision nobody announces: "Want Savior?", what it says, and the key a click shows; null where
/// it is settled.</param>
public sealed record EndingsHead(string Line, IReadOnlyList<EndingsCard> Cards, IReadOnlyList<EndingsNote> Notes, (string Ask, string Say, string Key)? Rival)
{
    /// <param name="chosen">The ending whose way is lit.</param>
    public static EndingsHead Of(StoryPath path, string? chosen) => new(
        path.Read ? SessionTexts.EndingsShowTheWay(chapter: path.ChapterName) : SessionTexts.EndingsShowTheWayNotRead(chapter: path.ChapterName),
        path.Order.Select(e =>
        {
            var (words, state) = (path.Words.Endings[e.Id], path.State(e.Id));
            var (word, reward) = (EndingsGraph.StateWord(state), EndingsGraph.Reward(words.Rewards));
            return new EndingsCard(e.Id, e.Name, words.Short, state, word, reward, e.Id == chosen,
                state == EndingState.Closed ? words.How + " " + EndingsGraph.WhyClosed(path, e.Id) : words.How, EndingsGraph.Sentences(e.Name, words.Short, word, reward));
        }).ToList(),
        NotesOf(path, chosen),
        path.Rival is { } rival && path.Read && path.Known.Conflict == StoryConflict.None && path.IsOpen(rival.Ending) && path.Known.Open.Count > 1 && !path.Known.Answers.ContainsKey(rival.Fork)
            ? (SessionTexts.EndingsWant(ending: path.Ending(rival.Ending).Name), SessionTexts.EndingsRival(trader: rival.Trader, quest: rival.Quest), "fork:" + rival.Fork) : null);

    private static List<EndingsNote> NotesOf(StoryPath path, string? chosen)
    {
        if (path.Known.Conflict == StoryConflict.Screenshots)
            return [new EndingsNote(SessionTexts.EndingsConflict, SessionTexts.EndingsConflictLine(chapter: path.ChapterName)) { Alert = true }];
        if (path.Known.Conflict == StoryConflict.Log && path.Rival is { } rival)
            return [new EndingsNote(SessionTexts.EndingsConflictLog, SessionTexts.EndingsConflictLogLine(trader: rival.Trader, quest: rival.Quest, ending: path.Ending(rival.Ending).Name)) { Alert = true }];
        if (path.Reached is not null)
            return [new EndingsNote(SessionTexts.EndingsFinished, SessionTexts.EndingsFinishedLine)];
        if (path.DecideNow(chosen) is { } now)
            return [Now(path, now, chosen)];
        var toward = path.Toward(chosen);
        var notes = new List<EndingsNote>();
        if (!path.Read)
            notes.Add(new EndingsNote(SessionTexts.EndingsNextStep, SessionTexts.EndingsHowToRead(chapter: path.ChapterName)));
        else if (path.Next(toward) is StoryStep step)
        {
            var row = EndingsGraph.Row(path, step);
            notes.Add(new EndingsNote(SessionTexts.EndingsNextStep, string.Join(" · ", new[] { row.Number, step.Word }.OfType<string>())) { Key = row.Key, Title = step.Title, Kind = step.Kind });
        }
        if (path.NextChoice(toward) is var (choice, parts))
            notes.Add(new EndingsNote(path.Read ? SessionTexts.EndingsNextDecision : SessionTexts.EndingsFirstDecision,
                (path.Read && parts > 0 ? SessionTexts.EndingsPartsFromHere(count: parts) : EndingsGraph.Where(path, choice.Part)) + " · " + EndingsGraph.Tag(path, choice))
                { Key = "fork:" + choice.Id, Title = choice.Words.Question, Decides = choice.Words.Decides });
        else
            notes.Add(new EndingsNote(SessionTexts.EndingsNextDecision, SessionTexts.EndingsNoDecision));
        return notes;
    }

    // A decision due: what each answer closes among the endings still open, and the answer the chosen ending needs.
    private static EndingsNote Now(StoryPath path, StoryChoice choice, string? chosen)
    {
        var note = new EndingsNote(SessionTexts.EndingsDecideNowFinal, SessionTexts.EndingsOnlyPrice)
        {
            Key = "fork:" + choice.Id, Title = choice.Words.Question, Decides = choice.Words.Decides, Alert = true,
        };
        if (choice.Words.Timed)
            return note with { Head = SessionTexts.EndingsHours, Title = SessionTexts.EndingsHoursTitle, Line = SessionTexts.EndingsHoursLine };
        if (!choice.Words.Decides)
            return note;
        var closes = choice.Fork.Sides.Select(s => (Side: s.Id, Endings: path.Closes(choice.Id, s.Id).Where(path.IsOpen).ToList())).Where(s => s.Endings.Count > 0)
            .Select(s => SessionTexts.EndingsAnswerCloses(answer: choice.Words.Sides[s.Side].Word, endings: EndingsGraph.Names(path, s.Endings)));
        return note with
        {
            Line = string.Join(" ", closes),
            Wanted = chosen is not null && path.IsOpen(chosen) && path.Needs(chosen, choice.Id) is { } side
                ? SessionTexts.EndingsForAnswer(ending: path.Ending(chosen).Name, answer: EndingsGraph.Inside(choice.Words, side)) + "." : null,
        };
    }
}
