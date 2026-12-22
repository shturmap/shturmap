using System.Text.RegularExpressions;
using Shturmap.Core.Quests;

namespace Shturmap.Session;

/// <summary>An ending named in the details (docs/QUESTVIEW.md §21, <i>The details</i>); a click chooses it.</summary>
/// <param name="State">"Open", "Closed"; empty while nothing is read.</param>
/// <param name="Said">What a screen reader says of it.</param>
public sealed record EndingsLead(string Ending, string Name, string Short, string State, bool Closed, string Said);

/// <summary>A decision named in the details; a click shows it.</summary>
/// <param name="Line">The answer the ending needs, or the one given.</param>
/// <param name="Done">Given as the ending needs it.</param>
/// <param name="Against">Given, and the ending needs the other.</param>
public sealed record EndingsDecision(string Fork, string Question, string Line, bool Decides, bool Done, bool Against)
{
    public string Said => EndingsGraph.Sentences(Question, Line);
}

/// <summary>A part named in the details; a click shows it.</summary>
public sealed record EndingsPart(string Part, string Title, string Number, ObjectiveKind Kind, bool Done)
{
    public string Said => EndingsGraph.Sentences(Title, Number, Done ? SessionTexts.QuestViewDone : null);
}

/// <summary>What the details of an ending and of a decision have in common.</summary>
/// <param name="Lit">The state stands in Amber.</param>
/// <param name="Credit">Where the texts come from.</param>
public abstract record EndingsStep(string Eyebrow, string Name, string Under, string State, bool Lit, string Credit, string? WikiLink);

/// <summary>An ending in the details: what it is and what it implies before what it pays.</summary>
/// <param name="Closed">What closed it; null for an open one.</param>
/// <param name="Means">What it means for the player, this ending alone.</param>
/// <param name="Every">What holds for every ending.</param>
/// <param name="AfterHead">The head over the parts during or after the last raid.</param>
public sealed record EndingDetails(string Eyebrow, string Name, string Under, string State, bool Lit, string Credit, string? WikiLink, string? Closed, string Happens, IReadOnlyList<string> Means,
    IReadOnlyList<string> Every, string? Money, IReadOnlyList<string> Gets, string Keepsakes, IReadOnlyList<EndingsDecision> Decisions, string WayOut, string? Hours,
    string AfterHead, IReadOnlyList<EndingsPart> After) : EndingsStep(Eyebrow, Name, Under, State, Lit, Credit, WikiLink);

/// <summary>An answer in a decision's details.</summary>
/// <param name="Mine">The player's; null while none is given.</param>
/// <param name="Lines">What follows, a sentence or a list.</param>
/// <param name="Leads">The endings it leaves, where it decides that.</param>
public sealed record DecisionAnswer(string Word, bool? Mine, IReadOnlyList<string> Lines, IReadOnlyList<EndingsLead> Leads, string? Closes);

/// <summary>A decision in the details.</summary>
/// <param name="Tag">What it decides.</param>
/// <param name="About">What that means, under <paramref name="Tag"/>.</param>
public sealed record DecisionDetails(string Eyebrow, string Name, string Under, string State, bool Lit, string Credit, string? WikiLink, bool Decides, string Tag, string About, string AnswersHead,
    IReadOnlyList<DecisionAnswer> Answers, string? Note, EndingsPart Part) : EndingsStep(Eyebrow, Name, Under, State, Lit, Credit, WikiLink);

/// <summary>An ending in its chapter's details.</summary>
public sealed record ChapterEnding(EndingsLead Lead, string How, string Reward);

/// <summary>What a chapter with endings, or a part on the way to them, says beyond every other quest's details.</summary>
/// <param name="Endings">The chapter's; empty for a part.</param>
/// <param name="Decision">The decision made in this part.</param>
/// <param name="Note">What is peculiar about the part.</param>
/// <param name="OnTheWay">The endings that need the part; null for a chapter.</param>
public sealed record EndingsInDetails(IReadOnlyList<ChapterEnding> Endings, EndingsDecision? Decision, string? Note, IReadOnlyList<EndingsLead>? OnTheWay, string Credit);

/// <summary>The details of a chapter's endings and decisions (docs/QUESTVIEW.md §21, <i>The details</i>), from the path and
/// its words alone.</summary>
public static partial class EndingsDetails
{
    /// <summary>The details of an ending or of a decision by the key the graph gives it: "end:…", "fork:…"; null for any
    /// other, and where the chapter has none of that id.</summary>
    public static EndingsStep? Of(StoryPath path, string key) => key.Split(':', 2) switch
    {
        ["end", var id] when path.Words.Endings.ContainsKey(id) => Ending(path, id),
        ["fork", var id] when path.Words.Forks.ContainsKey(id) => Decision(path, id),
        _ => null,
    };

    /// <summary>The name of an ending, or a decision's question, by the same key.</summary>
    public static string NameOf(StoryPath path, string key) => key.Split(':', 2) is ["fork", var fork] ? path.Words.Forks[fork].Question : path.Ending(key[(key.IndexOf(':') + 1)..]).Name;

    /// <summary>A chapter's details with its endings, or a part's with its short title and what it is on the way to; any
    /// other quest's as they are.</summary>
    public static QuestDetails With(StoryPath path, QuestDetails details)
    {
        var quest = details.Card.QuestId;
        // A part named in the details by its short title too; one with other words behind its name keeps them.
        QuestLink Short(QuestLink link) => path.Words.Titles.TryGetValue(link.QuestId, out var brief) && link.Text == path.Label(link.QuestId)
            ? link with { Text = brief, Kind = path.Kind(link.QuestId), Number = path.Number(link.QuestId) } : link;
        if (quest == path.Endings.Chapter)
            return details with
            {
                Parts = details.Parts.Select(p => p with { Link = Short(p.Link) }).ToList(),
                Facts = SessionTexts.EndingsChapterFacts(parts: details.Parts.Count, endings: path.Words.Order.Count),
                Endings = new EndingsInDetails(path.Order.Select(e => new ChapterEnding(Lead(path, e.Id), path.Words.Endings[e.Id].How, RewardLine(path.Words.Endings[e.Id].Rewards))).ToList(),
                    null, null, null, Credit(path)),
            };
        if (!path.Words.Titles.TryGetValue(quest, out var title))
            return details;
        var fork = path.Words.Forks.FirstOrDefault(f => f.Value.Part == quest).Key;
        return details with
        {
            Name = title, Card = details.Card with { Kind = path.Kind(quest) },
            Needs = details.Needs.Select(Short).ToList(),
            Opens = details.Opens.Select(Short).ToList(),
            Facts = path.Label(quest),
            Endings = new EndingsInDetails([], fork is null ? null : Row(path, fork, null), path.Words.Notes.GetValueOrDefault(quest),
                path.OnTheWay(quest).Select(e => Lead(path, e)).ToList(), Credit(path)),
        };
    }

    private static EndingDetails Ending(StoryPath path, string id)
    {
        var (words, state) = (path.Words.Endings[id], path.State(id));
        var after = path.Afterwards(id);
        var last = path.Ending(id).Last;
        return new EndingDetails(SessionTexts.EndingsEyebrowEnding(chapter: path.ChapterName), path.Ending(id).Name, words.How,
            EndingsGraph.StateWord(state) is { Length: > 0 } word ? word : SessionTexts.StoryNotRead, state is EndingState.Open or EndingState.Yours or EndingState.Reached,
            Credit(path), path.WikiLink,
            state == EndingState.Closed ? EndingsGraph.WhyClosed(path, id) + " " + SessionTexts.EndingsAnother : null, words.Happens,
            words.Means.Where(m => Stands(path, m)).Select(m => m.Text).ToList(), path.Words.Every.Where(m => Stands(path, m)).Select(m => m.Text).ToList(),
            words.Rewards.Money is { } money ? EndingsGraph.Money(money) : null,
            new[] { SessionTexts.EndingsExp(count: EndingsGraph.Amount(words.Rewards.Exp)), words.Rewards.Summary }.OfType<string>().ToList(), Keepsakes(words.Rewards.Keepsakes),
            path.Way(id).OfType<StoryChoice>().Select(c => Row(path, c.Id, id)).ToList(), words.WayOut, path.Words.WayOutHours,
            // What waits for the last raid's part lies behind it.
            after.Any(p => path.Endings.Parts.First(x => x.Part == p).After.Contains(last)) ? SessionTexts.EndingsDuringAfter : SessionTexts.EndingsDuring,
            after.Select(p => Part(path, p)).ToList());
    }

    // A line for one answer stands while that answer is given or still open.
    private static bool Stands(StoryPath path, Shturmap.Data.TarkovDev.StoryLine line) => line.On.All(o => !path.Known.Answers.TryGetValue(o.Key, out var side) || o.Value.Contains(side));

    private static DecisionDetails Decision(StoryPath path, string id)
    {
        var words = path.Words.Forks[id];
        var choice = path.Choice(id);
        var taken = path.Known.Answers.GetValueOrDefault(id);
        var now = choice.Now && taken is null;
        var state = !path.Read ? SessionTexts.StoryNotRead : taken is not null ? words.Sides[taken].Done
            : now ? words.Timed ? SessionTexts.EndingsRunningNow : SessionTexts.EndingsDecideNow : choice.Passed ? SessionTexts.EndingsNotKnown : SessionTexts.EndingsStillAhead;
        var answers = choice.Fork.Sides.Select(side =>
        {
            var said = words.Sides[side.Id];
            var closes = path.Closes(id, side.Id);
            return new DecisionAnswer(said.Word, taken is null ? null : taken == side.Id, said.Details.Count > 0 ? said.Details : [said.Text],
                words is { Decides: true, AnyTime: false } ? path.On(id).Where(side.Endings.Contains).Select(e => Lead(path, e)).ToList() : [],
                closes.Count > 0 ? SessionTexts.EndingsCloses(endings: EndingsGraph.Names(path, closes)) : null);
        }).ToList();
        return new DecisionDetails(SessionTexts.EndingsEyebrowDecision(chapter: path.ChapterName), words.Question,
            path.Elsewhere(words.Part) is { } other ? SessionTexts.EndingsDecidedIn(chapter: other.Chapter, number: other.Number) : path.Label(words.Part),
            state, now, Credit(path), path.WikiLink, words.Decides, words.Tag,
            EndingsGraph.Sentences(words.About ?? (words.Decides ? SessionTexts.EndingsClosesOne : SessionTexts.EndingsClosesNone), words.Timed ? null : SessionTexts.EndingsNoUndo),
            words.Timed ? SessionTexts.EndingsHowItGoes : SessionTexts.EndingsTwoAnswers, answers,
            EndingsGraph.Sentences(EndingsGraph.Settles(path, choice), words.Note) is { Length: > 0 } note ? note : null, Part(path, words.Part));
    }

    // A decision on the way to an ending: what that one needs of it, or the answer given.
    private static EndingsDecision Row(StoryPath path, string id, string? ending)
    {
        var words = path.Words.Forks[id];
        var taken = path.Known.Answers.GetValueOrDefault(id);
        var need = ending is null ? null : path.Needs(ending, id);
        var against = taken is not null && need is not null && taken != need;
        var cost = ending is null ? null : words.Cost.GetValueOrDefault(ending);
        string line;
        if (ending is null)
            line = taken is null ? words.Tag : words.Sides[taken].Done;
        else if (taken is not null)
            line = EndingsGraph.Sentences(words.Sides[taken].Done, cost?[taken], against ? SessionTexts.EndingsNeedsOther(ending: path.Ending(ending).Name) : null);
        else if (words.Timed)
            line = path.Choice(id).Head is { } head && path.Words.Heads.GetValueOrDefault(head) is { } only ? $"{only} · {SessionTexts.EndingsInTime}" : SessionTexts.EndingsInTime;
        else if (need is not null)
            line = words.AnyTime && words.Sides.Keys.FirstOrDefault(s => s != need) is { } other ? SessionTexts.EndingsDoNot(quest: words.Sides[need].Word, other: words.Sides[other].Word)
                : EndingsGraph.Sentences(words.Sides[need].Word);
        else
            line = cost is null ? SessionTexts.EndingsEitherWay
                : string.Join(" ", cost.Select(c => SessionTexts.EndingsCosts(answer: words.Sides[c.Key].Word, cost: EndingsGraph.Lower(c.Value))));
        return new EndingsDecision(id, words.Question, line, words.Decides, taken is not null && !against, against);
    }

    private static EndingsLead Lead(StoryPath path, string id)
    {
        var (name, state) = (path.Ending(id).Name, path.State(id));
        var (word, brief) = (EndingsGraph.StateWord(state), path.Words.Endings[id].Short);
        return new EndingsLead(id, name, brief, word, state == EndingState.Closed, EndingsGraph.Sentences(name, brief, word));
    }

    private static EndingsPart Part(StoryPath path, string part)
    {
        var row = path.Row(part);
        return new EndingsPart(part, path.Words.Titles[part], path.Number(part), path.Kind(part), row.Mark == QuestMark.Done);
    }

    // "$40,000 · 320,000 EXP · 8 cases".
    private static string RewardLine(Shturmap.Data.TarkovDev.StoryRewards rewards) => string.Join(" · ", new[]
    {
        rewards.Money is { } money ? EndingsGraph.Money(money) : null, SessionTexts.EndingsExp(count: EndingsGraph.Amount(rewards.Exp)),
        rewards.Cases > 0 ? SessionTexts.EndingsCases(count: rewards.Cases) : EndingsGraph.Lower(SessionTexts.EndingsKeepsakesOnly),
    }.OfType<string>());

    private static string Credit(StoryPath path) => SessionTexts.EndingsCredit(licence: path.Words.Licence);

    // The wiki's names of what only this ending gives in one sentence: they come in pairs of one name each.
    private static string Keepsakes(IReadOnlyList<string> all)
    {
        string? Named(Regex pattern) => all.Select(k => pattern.Match(k)).FirstOrDefault(m => m.Success)?.Groups[1].Value;
        return Named(Dogtag()) is { } own && Named(Achievement()) == own && Named(Armband()) is { } band && Named(Poster()) == band && Named(Menu()) is { } menu
            && all.Count(k => k.Contains("Hideout", StringComparison.Ordinal)) == all.Count - 5
            ? SessionTexts.EndingsKeepsakes(ending: own, band: band, menu: menu) : SessionTexts.EndingsKeepsakesList(keepsakes: string.Join(", ", all));
    }

    [GeneratedRegex(@"^Dogtag \((.+)\)$")]
    private static partial Regex Dogtag();

    [GeneratedRegex("^\"(.+)\" Achievement$")]
    private static partial Regex Achievement();

    [GeneratedRegex(@"^Armband \((.+)\)$")]
    private static partial Regex Armband();

    [GeneratedRegex("^(.+) poster$")]
    private static partial Regex Poster();

    [GeneratedRegex("^\"(.+)\" main menu background$")]
    private static partial Regex Menu();
}
