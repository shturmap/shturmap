using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The details of a story chapter's endings and decisions (docs/QUESTVIEW.md §21, "The details"), from the published file.
public class EndingsDetailsTests
{
    private static readonly GameData Pve = EndingsListTests.With(GameMode.Pve), Pvp = EndingsListTests.With(GameMode.Pvp);

    private const string Ticket = "68da33fe00868edcb6025ac4", Kept = "FS13F FS14 1 31 ", Card = "5 6 2 3 4 ", Helped = "7 9 10F 11 12 13 14 8 15 ";

    private static StoryPath Path(string steps, GameData? data = null) => StoryPath.Of(data ?? Pve, StoryPathTests.Reading(data ?? Pve, steps), new Dictionary<string, QuestStatus>(), Ticket)!;

    private static EndingDetails Ending(string steps, string id, GameData? data = null) => Assert.IsType<EndingDetails>(EndingsDetails.Of(Path(steps, data), "end:" + id));

    private static DecisionDetails Decision(string steps, string id) => Assert.IsType<DecisionDetails>(EndingsDetails.Of(Path(steps), "fork:" + id));

    [Fact]
    public void An_ending_says_what_it_is_and_what_it_implies()
    {
        var savior = Ending(Kept + "5 6A", "savior");
        Assert.Equal(("Story · The Ticket · Ending", "Savior", "Collect all the evidence Kerman wants and win over Fence.", "Open", true),
            (savior.Eyebrow, savior.Name, savior.Under, savior.State, savior.Lit));
        Assert.Null(savior.Closed);
        Assert.StartsWith("You get out by boat", savior.Happens);
        Assert.Equal((2, 4), (savior.Means.Count, savior.Every.Count));
        Assert.Equal("$40,000", savior.Money);
        Assert.Equal("320,000 EXP", savior.Gets[0]);
        Assert.Equal("Only from this ending: dogtag and achievement Savior, armband and poster For Humanity, a hideout look and the menu background Peaceful Sky.", savior.Keepsakes);
        Assert.Equal(["You kept it. The shorter way.", "Accept.", "Agree.", "Go on.", "Do The Price of Independence, not Choose Your Friends Wisely."], savior.Decisions.Select(d => d.Line));
        Assert.Equal([true, false, false, false, false], savior.Decisions.Select(d => d.Done));
        Assert.Equal("The intercom on Shoreline answers from 21:00 to 06:00.", savior.Hours);
        Assert.Equal(("During and after the last raid", 2), (savior.AfterHead, savior.After.Count));
        Assert.Equal("Endings and decisions from the Escape from Tarkov Wiki · CC BY-NC-SA", savior.Credit);
        var debtor = Ending("", "debtor");
        Assert.Equal(("During the last raid", 1, "Not read yet", false), (debtor.AfterHead, debtor.After.Count, debtor.State, debtor.Lit));
        Assert.Equal("Keep it: the shorter way. Give it to Prapor: 9 more parts to get it back.", debtor.Decisions[0].Line);
        // Every ending's keepsakes fit the one sentence.
        Assert.All(Path("").Words.Order, e => Assert.Contains("the menu background", Ending("", e).Keepsakes));
    }

    [Fact]
    public void A_line_for_one_answer_or_one_mode_stands_only_there()
    {
        Assert.Contains(Ending("", "fallen").Means, m => m.StartsWith("You get 3,000,000 roubles", StringComparison.Ordinal));
        Assert.Contains(Ending("", "fallen", Pvp).Means, m => m.StartsWith("You get 10,000,000 roubles", StringComparison.Ordinal));
        Assert.Equal("$200,000", Ending("", "savior", Pvp).Money);
        Assert.Equal(3, Ending("", "survivor").Means.Count);
        Assert.Equal(2, Ending("FS13 1 32A", "survivor", Pvp).Means.Count);
        Assert.Equal("If you kept the case · In time, you keep your Kappa", Ending("", "survivor").Decisions.Single(d => d.Fork == "praporTasks").Line);
        Assert.Null(Ending("", "survivor").Money);
        Assert.Equal("192,000 EXP", Assert.Single(Ending("", "survivor").Gets));
    }

    [Fact]
    public void A_closed_ending_says_what_closed_it_and_where_it_needed_the_other_answer()
    {
        var late = Kept + Card + Helped + "16 17 42 18 19 20A";
        var debtor = Ending(late, "debtor");
        Assert.Equal(("Closed", false, "Closed when you went on after two pieces of evidence. Another ending needs a profile reset or Prestige."), (debtor.State, debtor.Lit, debtor.Closed));
        var against = debtor.Decisions.Single(d => d.Against);
        Assert.Equal(("goOn", "You went on. Debtor needs the other answer.", false), (against.Fork, against.Line, against.Done));
        Assert.Equal(("Your ending", true), (Ending(late, "savior").State, Ending(late, "savior").Lit));
        Assert.Equal("Reached", Ending(Kept + Card + "7F 26 49 50 52 28", "survivor").State);
    }

    [Fact]
    public void What_a_reading_closed_is_said_once()
    {
        var (before, refused) = (Path(Kept + Card + "7A"), Path(Kept + Card + "7F 26A"));
        Assert.Equal("Savior, Debtor and Fallen are closed for good.", EndingsGraph.NowClosed(before, refused));
        Assert.Equal("Survivor is closed for good.", EndingsGraph.NowClosed(before, Path(Kept + Card + "7 9A")));
        Assert.Null(EndingsGraph.NowClosed(refused, refused));
        Assert.Null(EndingsGraph.NowClosed(null, refused));
        Assert.Null(EndingsGraph.NowClosed(before, null));
    }

    [Fact]
    public void A_decision_says_where_each_answer_leads()
    {
        var offer = Decision(Kept + Card + "7A", "kermanOffer");
        Assert.Equal(("Story · The Ticket · Decision", "Take Kerman's offer?", "The Ticket · part 7", "Decide now", true), (offer.Eyebrow, offer.Name, offer.Under, offer.State, offer.Lit));
        Assert.Equal(("Decides the ending", "Each answer closes at least one ending for good. This can't be undone.", "Your two answers"), (offer.Tag, offer.About, offer.AnswersHead));
        Assert.Equal(["Savior Debtor Fallen", "Survivor"], offer.Answers.Select(a => string.Join(' ', a.Leads.Select(l => l.Name))));
        Assert.Equal(["Closes Survivor for good.", "Closes Savior, Debtor and Fallen for good."], offer.Answers.Select(a => a.Closes));
        Assert.All(offer.Answers, a => Assert.Null(a.Mine));
        Assert.Equal(("Kerman's offer", "Part 7"), (offer.Part.Title, offer.Part.Number));
        Assert.Equal("Still ahead", Decision(Kept + "5 6A", "kermanOffer").State);
        // Of the evidence Survivor is no answer's: its way doesn't come there.
        Assert.Equal(["Savior Debtor", "Fallen"], Decision(Kept + "5 6A", "evidence").Answers.Select(a => string.Join(' ', a.Leads.Select(l => l.Name))));
        // Made: the answer given and the other one.
        var made = Decision(Kept + Card + "7 9A", "kermanOffer");
        Assert.Equal(("You accepted", false), (made.State, made.Lit));
        Assert.Equal([true, false], made.Answers.Select(a => a.Mine));
        Assert.True(made.Answers[1].Leads.Single().Closed);
    }

    [Fact]
    public void A_decision_on_the_price_and_one_between_trader_quests_name_no_endings()
    {
        var armoredCase = Decision("", "armoredCase");
        Assert.Equal(("Decided in Falling Skies, part 13", "Not read yet", "Every ending that is open stays open. This can't be undone."), (armoredCase.Under, armoredCase.State, armoredCase.About));
        Assert.All(armoredCase.Answers, a => Assert.True(a is { Lines.Count: 4, Leads.Count: 0, Closes: null }));
        Assert.NotNull(armoredCase.Note);
        var unknown = Decision("1 5 6A", "armoredCase");
        Assert.Equal(("Not known yet", false, "A screenshot of Falling Skies settles it. " + armoredCase.Note), (unknown.State, unknown.Lit, unknown.Note));
        var hours = Decision(Kept + Card + "7F 26 49 50A", "praporTasks");
        Assert.Equal(("Running now", "How it can go", "Every ending that is open stays open."), (hours.State, hours.AnswersHead, hours.About));
        var skier = Decision(Kept + "5 6A", "btrOrSkier");
        Assert.StartsWith("Savior needs standing 0.4 with the BTR Driver", skier.About);
        Assert.Equal([null, "Closes Savior for good."], skier.Answers.Select(a => a.Closes));
        Assert.All(skier.Answers, a => Assert.Empty(a.Leads));
    }

    private static QuestDetails Of(string part, string steps = "", GameData? data = null)
    {
        var story = StoryPathTests.Reading(data ?? Pve, steps);
        return EndingsDetails.With(Path(steps, data), QuestList.Details(data ?? Pve, null, new Dictionary<string, QuestStatus>(), part, story: story)!);
    }

    [Fact]
    public void The_chapter_names_its_endings_and_a_part_what_it_is_on_the_way_to()
    {
        var chapter = Of(Ticket);
        Assert.Equal(["Savior", "Debtor", "Fallen", "Survivor"], chapter.Endings!.Endings.Select(e => e.Lead.Name));
        Assert.Equal(["$40,000 · 320,000 EXP · 8 cases", "€30,000 · 224,000 EXP · 6 cases", "3,000,000 ₽ · 272,000 EXP · 1 case", "192,000 EXP · keepsakes only"], chapter.Endings.Endings.Select(e => e.Reward));
        Assert.Equal(("59 parts, 4 endings", "61 parts, 4 endings"), (chapter.Facts, Of(Ticket, data: Pvp).Facts));
        Assert.Null(chapter.Endings.OnTheWay);

        var offer = Of(StoryPathTests.Id("7"), Kept + Card + "7A");
        Assert.Equal(("Kerman's offer", "The Ticket · part 7", "Take Kerman's offer?", 4), (offer.Name, offer.Facts, offer.Endings!.Decision!.Question, offer.Endings.OnTheWay!.Count));
        Assert.StartsWith("The game always ends this part as failed.", Of(StoryPathTests.Id("10")).Endings!.Note);
        Assert.StartsWith("You only get this part", Of(StoryPathTests.Id("41")).Endings!.Note);
        // What it needs and opens by their short titles too, and the chapter's parts.
        var cargo = Of(StoryPathTests.Id("55"));
        Assert.Contains(("Ask Prapor for a way out", "Part 53"), cargo.Needs.Select(n => (n.Text, n.Number)));
        Assert.Contains(("Pay Prapor 1,000,000 dollars", "Part 56"), cargo.Opens.Select(n => (n.Text, n.Number)));
        Assert.Equal(("Kerman's offer", "Part 7"), (chapter.Parts[6].Link.Text, chapter.Parts[6].Link.Number));
        // During or after the last raid, or only sometimes: no ending needs it.
        Assert.All(["29", "30", "48", "41"], p => Assert.Empty(Of(StoryPathTests.Id(p)).Endings!.OnTheWay!));
        Assert.Equal(["Fallen"], Of(StoryPathTests.Id("55")).Endings!.OnTheWay!.Select(e => e.Name));
        // Another chapter's part on the way, by the name it has here; any other quest as it is.
        Assert.Equal(("Falling Skies · part 13", 4), (Of(StoryPathTests.Id("FS13")).Facts, Of(StoryPathTests.Id("FS13")).Endings!.OnTheWay!.Count));
        var other = Pve.Tasks.Values.First(t => t.Story is { Chapter: null } && t.Id != Ticket).Id;
        Assert.Null(Of(other).Endings);
        Assert.Null(EndingsDetails.Of(Path(""), "part:" + Ticket));
        Assert.Null(EndingsDetails.Of(Path(""), "end:nobody"));
        Assert.Equal(("Savior", "BTR Driver or Skier?"), (EndingsDetails.NameOf(Path(""), "end:savior"), EndingsDetails.NameOf(Path(""), "fork:btrOrSkier")));
    }
}
