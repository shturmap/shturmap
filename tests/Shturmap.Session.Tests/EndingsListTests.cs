using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// What stands above the endings graph, and the chapter in the list (docs/QUESTVIEW.md §21), from the published file.
public class EndingsListTests
{
    private static readonly GameData Pve = With(GameMode.Pve), Pvp = With(GameMode.Pvp);

    private const string Ticket = "68da33fe00868edcb6025ac4";

    private const string Kept = "FS13F FS14 1 31 ", Card = "5 6 2 3 4 ", Helped = "7 9 10F 11 12 13 14 8 15 ";

    // The trader's quest that closes an ending, which the corrections file alone doesn't name.
    internal static GameData With(GameMode mode)
    {
        var data = StoryWaysTests.Published(mode);
        var quest = data.Tasks[Ticket] with { Id = StoryWaysTests.Skier, Name = "Choose Your Friends Wisely", Trader = "skier", Story = null };
        return new()
        {
            Mode = mode, Language = "en", Maps = data.Maps, Tasks = new Dictionary<string, ApiTask>(data.Tasks) { [quest.Id] = quest }, MapDefinitions = [],
            Traders = new Dictionary<string, ApiTrader> { ["skier"] = new("skier", "Skier", "skier", null) }, ItemNames = data.ItemNames, CheckedAt = data.CheckedAt,
            QuestCorrections = data.QuestCorrections,
        };
    }

    private static IReadOnlyDictionary<string, QuestStatus> Log(params string[] done) =>
        done.ToDictionary(q => q, q => new QuestStatus(q, QuestState.Completed, ObservationSource.Log, new DateTime(2026, 1, 1)));

    private static EndingsHead Head(string steps, string? chosen = null, GameData? data = null, params string[] done) =>
        EndingsHead.Of(StoryPath.Of(data ?? Pve, StoryPathTests.Reading(data ?? Pve, steps), Log(done), Ticket)!, chosen);

    private static QuestAnswer Way(string steps, string ending, bool done = false, GameData? data = null) =>
        QuestAnswers.Build(data ?? Pve, Log(), QuestAsk.To(Ticket, ending), doneShown: done, story: StoryPathTests.Reading(data ?? Pve, steps))!;

    private static string Said(EndingsNote note) => string.Join(" | ", new[] { note.Head, note.Title, note.Wanted, note.Line }.OfType<string>());

    [Fact]
    public void The_cards_name_what_each_ending_is()
    {
        var unread = Head("");
        Assert.Equal(["Savior. TerraGroup falls. $40,000, 8 cases.", "Debtor. You owe Lightkeeper. €30,000, 6 cases.", "Fallen. The world goes mad. 3,000,000 ₽, 1 case.",
            "Survivor. Tarkov burns. Keepsakes only."], unread.Cards.Select(c => c.Said));
        Assert.Equal(("$200,000, 8 cases", "10,000,000 ₽, 1 case"), (Head("", data: Pvp).Cards[0].Reward, Head("", data: Pvp).Cards[2].Reward));
        var closed = Head(Kept + Card + "7F 26 49 50A", "debtor").Cards;
        Assert.Equal(["Closed", "Closed", "Closed", "Your ending"], closed.Select(c => c.State));
        Assert.Equal([false, true, false, false], closed.Select(c => c.Chosen));
        Assert.EndsWith("Closed when you refused Kerman's offer.", closed[1].Tip);
    }

    public static TheoryData<string, string?, string> Boxes() => new()
    {
        { "", null, "Your next step | Not read yet. Open The Ticket in the game's story screen and take a screenshot. / First decision | Who gets the armored case? | In Falling Skies, part 13 · Changes only the price" },
        { Kept + "5 6A", null, "Your next step | Find the signal jammer | Part 6 · Active / Next decision | Take Kerman's offer? | 4 parts from here · Decides the ending" },
        // Falling Skies not read: its decision is behind the player all the same.
        { "1 5 6A", null, "Your next step | Find the signal jammer | Part 6 · Active / Next decision | Take Kerman's offer? | 4 parts from here · Decides the ending" },
        { Kept + Card + "7A", null, "Decide now · it can't be undone | Take Kerman's offer? | Accept: closes Survivor for good. Refuse: closes Savior, Debtor and Fallen for good." },
        { Kept + Card + "7A", "debtor", "Decide now · it can't be undone | Take Kerman's offer? | For Debtor: accept. | Accept: closes Survivor for good. Refuse: closes Savior, Debtor and Fallen for good." },
        { Kept + Card + Helped + "16 17 42 18 19 20A", null, "Your next step | Fence standing 4.0 | Part 20 · Active / Next decision | BTR Driver or Skier? | 1 part from here · Can close Savior, at any time" },
        { Kept + Card + "7F 26 49 50A", null, "72 hours are running | Finish Prapor's tasks in time | Too late, and Prapor wants your Kappa container. Survivor stays open either way." },
        { Kept + Card + "7F 26 49 50 52 28A", null, "Your next step | Terminal with Prapor's letter | Part 28 · Active / Next decision | None left on this way." },
        { Kept + Card + "7F 26 49 50 52 28", null, "Finished | You escaped. Another ending needs a profile reset or Prestige." },
        { "FS13A", null, "Decide now · it can't be undone | Who gets the armored case? | This changes the price, not the ending." },
        { Kept + Card + "7 9 16F 53 17 18", null, "Your screenshots don't agree | They show parts of different endings, so none is left out. A new screenshot of The Ticket settles it." },
    };

    [Theory]
    [MemberData(nameof(Boxes))]
    public void The_boxes_say_what_comes_next(string steps, string? chosen, string said) => Assert.Equal(said, string.Join(" / ", Head(steps, chosen).Notes.Select(Said)));

    [Fact]
    public void Skiers_quest_is_named_while_Savior_can_still_be_lost()
    {
        var line = Head(Kept + "5 6A").Rival;
        Assert.Equal(("Want Savior?", "Skier's quest Choose Your Friends Wisely closes it, and you can be offered it at any time.", "fork:btrOrSkier"), line);
        Assert.Null(Head("").Rival);
        Assert.Null(Head(Kept + Card + Helped + "16 17 42 18 19 20A").Rival);
        Assert.Null(Head(Kept + Card + "7F 26").Rival);
        // Done in the log it closes Savior; where only Savior was left, the box says what the wiki doesn't.
        var done = Head(Kept + "5 6A", data: null, chosen: null, done: StoryWaysTests.Skier);
        Assert.Null(done.Rival);
        Assert.Equal("Closed", done.Cards[0].State);
        Assert.StartsWith("Your screenshots and your log don't agree | The log shows Skier's quest Choose Your Friends Wisely done, which closes Savior.",
            Said(Assert.Single(Head(Kept + Card + Helped + "16 17 42 18 19 20A", null, null, StoryWaysTests.Skier).Notes)));
    }

    public static TheoryData<string, string, string, string> Counts() => new()
    {
        { "", "savior", "27 parts, or 35 if you give the case to Prapor, 5 decisions", "order goal" },
        { Kept + "5 6A", "savior", "24 parts to go, 4 decisions ahead", "now after goal" },
        { Kept + Card + "7A", "debtor", "17 parts to go, 3 decisions ahead", "now after goal" },
        { Kept + Card + Helped + "16 17 42 18 19 20A", "debtor", "Closed when you went on after two pieces of evidence. This is what its way would be.", "order goal" },
        { "1 " + Card + "7A", "savior", "20 parts to go, 4 decisions ahead", "now after goal" },
        { "1 " + Card + "7A", "survivor", "5 or 6 parts to go, 2 decisions ahead", "now after goal" },
        { Kept + Card + "7F 26 49 50A", "survivor", "3 parts to go, 1 decision ahead", "now after goal" },
        { Kept + Card + "7F 26 49 50 52 28", "survivor", "You reached this ending.", "goal" },
    };

    [Theory]
    [MemberData(nameof(Counts))]
    public void The_way_to_an_ending_is_a_complete_answer(string steps, string ending, string count, string groups)
    {
        var answer = Way(steps, ending);
        Assert.Equal(count, answer.Count);
        Assert.Equal(groups, string.Join(" ", answer.Groups.Select(g => g.Id["answer:".Length..])));
        Assert.StartsWith("The way to ", answer.Title);
        var keys = answer.Groups.SelectMany(g => g.Rows).Select(r => r.Row.Way!.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal("end:" + ending, keys[^1]);
        // With what is done shown it holds the whole way.
        var all = Way(steps, ending, done: true);
        Assert.Equal(answer.Groups.Sum(g => g.Rows.Count) + answer.Done, all.Groups.Sum(g => g.Rows.Count));
    }

    [Fact]
    public void A_decision_in_the_list_says_the_answer_the_ending_needs()
    {
        string Line(QuestAnswer answer, string fork) => answer.Groups.SelectMany(g => g.Rows).Single(r => r.Row.Way!.Key == "fork:" + fork).Row.Way!.Line!;
        var way = Way(Kept + "5 6A", "savior", done: true);
        Assert.Equal(5, way.Done);
        Assert.Equal(("Falling Skies · part 13 · You kept it", "Part 7 · For Savior: accept", "Part 24 · The Price of Independence"), (Line(way, "armoredCase"), Line(way, "kermanOffer"), Line(way, "btrOrSkier")));
        Assert.Equal("Falling Skies · part 13 · Either way works", Line(Way("", "savior"), "armoredCase"));
        Assert.Equal("Part 50 · In time, you keep your Kappa", Line(Way(Kept + Card + "7F 26 49 50A", "survivor"), "praporTasks"));
        // The parts after a time limit missed stand under their head, those in both cases under theirs.
        var after = Way(Kept + Card + "7F 26 49 50A", "survivor").Groups.Single(g => g.Id == QuestAnswers.After).Rows;
        Assert.Equal(["Only if you were too late", "In both cases", ""], after.Select(r => string.Concat(r.Row.Way!.Over)));
        // The armored case's answer not known: not ahead any more, but what it still changes says so in its place.
        after = Way("1 " + Card + "7A", "survivor").Groups.Single(g => g.Id == QuestAnswers.After).Rows;
        Assert.Equal(["", "If you gave him the case", "If you kept the case", "", "Only if you were too late", "In both cases", ""], after.Select(r => string.Concat(r.Row.Way!.Over)));
        Assert.Equal("Falling Skies · part 13 · Not known yet", Chapter("1 5 6A").Single(r => r.Way?.Key == "fork:armoredCase").Way!.Line);
    }

    private static IReadOnlyList<QuestRow> Chapter(string steps, QuestFilter? filter = null, GameData? data = null) =>
        QuestList.Build(data ?? Pve, null, Log(), filter ?? QuestFilter.None, new HashSet<string> { Ticket }, StoryPathTests.Reading(data ?? Pve, steps))
            .Groups.Single(g => g.Id == QuestList.StoryGroup).Rows.Where(r => r.Chapter == Ticket).ToList();

    [Fact]
    public void The_chapter_shows_its_parts_under_their_stretches()
    {
        foreach (var data in new[] { Pve, Pvp })
        {
            // Every part of the mode's way stands once where nothing is closed, but the one that goes on behind a decision.
            var rows = Chapter("", data: data).Where(r => r.Way is not { Decides: not null }).Select(r => r.QuestId).ToList();
            var parts = StoryWaysTests.Parts(data).Except(data.QuestCorrections!.StoryEndings.Single().Words!.Forks.Values.Select(f => f.Part)).ToList();
            Assert.Empty(parts.Except(rows));
            Assert.Equal([StoryPathTests.Id("17")], rows.GroupBy(r => r).Where(g => g.Count() > 1).Select(g => g.Key));
        }
        var early = Chapter(Kept + "5 6A");
        Assert.Equal(["part:", "fork:armoredCase", "Keep the case, talk to Kerman"], new[] { early[0].Way!.Key[..5], early[1].Way!.Key, early[2].Way!.Over[0] });
        // What closed endings alone need is left out.
        var late = Chapter(Kept + Card + Helped + "16 17 42 18 19 20A").Select(r => r.QuestId).ToHashSet();
        Assert.DoesNotContain(late, r => new[] { "26", "28", "43", "47", "48", "53", "59" }.Select(StoryPathTests.Id).Contains(r));
        Assert.Contains(StoryPathTests.Id("29"), late);
        // A search finds a part by the name it has here, a decision by its question, and keeps those alone.
        var found = Chapter("", QuestFilter.None with { Search = "jammer" });
        Assert.Contains(found, r => r.Name == "Find the signal jammer");
        Assert.Equal(["Take Kerman's offer?"], Chapter("", QuestFilter.None with { Search = "kerman's offer" }).Select(r => r.Name));
    }
}
