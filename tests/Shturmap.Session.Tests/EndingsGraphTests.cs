using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The endings graph's boxes, words and places (docs/QUESTVIEW.md §21, "The graph"), from the published file.
public class EndingsGraphTests
{
    private static readonly GameData Pve = StoryWaysTests.Published(GameMode.Pve), Pvp = StoryWaysTests.Published(GameMode.Pvp);

    private const string Kept = "FS13F FS14 1 31 ", Card = "5 6 2 3 4 ", Helped = "7 9 10F 11 12 13 14 8 15 ";

    private static StoryPath Path(GameData data, string steps = "") =>
        StoryPath.Of(data, StoryPathTests.Reading(data, steps), new Dictionary<string, QuestStatus>(), data.QuestCorrections!.StoryEndings.Single().Chapter)!;

    private static EndingsGraph Graph(StoryPath path, string? chosen = null, bool done = false, params string[] open) =>
        EndingsGraph.Build(path, chosen, done, open.ToHashSet(StringComparer.Ordinal));

    // A box as high as its words need, roughly: enough to tell whether anything is placed over anything.
    private static double Measure(EndingsBox box, double width, double text)
    {
        double Lines(string words, double size) => Math.Ceiling(words.Length * size * 0.5 * text / Math.Max(20, width - 40)) * size * 1.35 * text;
        return 14 + Lines(box.Name, 12) + (box is EndingsStretchBox stretch ? stretch.Rows.Sum(r => 11 + Lines(r.Name, 12)) : box is EndingsForkBox fork ? fork.Answers.Sum(a => 15 + Lines(a.Name, 12)) : 0);
    }

    private static EndingsLayout Lay(EndingsGraph graph, double width = 770, double text = 1) => EndingsLayout.Of(graph, width, text, (box, w) => Measure(box, w, text));

    public static TheoryData<string, string?, bool, string> States() => new()
    {
        { "", null, false, "" },
        { Kept + "5 6A", null, false, "" },
        { Kept + "5 6A", "savior", false, "codes open activate" },
        { Kept + "5 6A", "savior", true, "" },
        { Kept + Card + "7A", "debtor", false, "" },
        { "1 " + Card + "7A", null, false, "" },
        { "1 " + Card + "7A", "survivor", true, "keep give" },
        { "1 " + Card + "7F 26 52 28A", null, false, "" },
        { Kept + Card + Helped + "16 17 42 18 19 20A", null, false, "" },
        { Kept + Card + Helped + "16 17 42 18 19 20A", "debtor", false, "" },
        { Kept + Card + "7F 26 49 50A", null, false, "" },
        { Kept + Card + "7F 26 49 50A", "fallen", true, "report" },
        { Kept + Card + Helped + "16F 53 54 55 56 57 58 59", null, false, "" },
    };

    [Theory]
    [MemberData(nameof(States))]
    public void Nothing_stands_over_anything_at_any_width_and_text_size(string steps, string? chosen, bool done, string open)
    {
        foreach (var data in new[] { Pve, Pvp })
            foreach (var (width, text) in new[] { (770.0, 1.0), (1730.0, 1.25), (1730.0, 1.0), (560.0, 1.0), (520.0, 1.5), (420.0, 2.25), (360.0, 1.0), (260.0, 1.0) })
            {
                var graph = Graph(Path(data, steps), chosen, done, open.Split(' ', StringSplitOptions.RemoveEmptyEntries));
                var layout = Lay(graph, width, text);
                Assert.Equal(graph.Boxes.Select(b => b.Key), layout.Boxes.Select(b => b.Box.Key));
                Assert.Equal(layout.Boxes.Count, layout.Boxes.Select(b => b.Box.Key).Distinct().Count());
                Assert.Equal(layout.Lines.Count, layout.Lines.Select(l => l.Key).Distinct().Count());
                Assert.All(layout.Boxes, b => Assert.True(b.X >= EndingsLayout.Left - 0.01 && b.X + b.Width <= Math.Max(width - EndingsLayout.Right, EndingsLayout.Left + 1) + 0.01 && b.Width > 0));
                for (var i = 0; i < layout.Boxes.Count; i++)
                    for (var j = i + 1; j < layout.Boxes.Count; j++)
                        Assert.False(Over(layout.Boxes[i], layout.Boxes[j]), $"{layout.Boxes[i].Box.Key} over {layout.Boxes[j].Box.Key} at {width} × {text}");
                // No line runs through a box, and every one has a length.
                Assert.All(layout.Lines, l => Assert.True(l.Height > 0 && l.Width > 0));
                Assert.DoesNotContain(layout.Lines, l => layout.Boxes.Any(b => l.X + l.Width > b.X + 1.6 && l.X < b.X + b.Width - 1.6 && l.Y + l.Height > b.Y + 1.6 && l.Y < b.Y + b.Height - 1.6));
                var ends = layout.Boxes.Where(b => b.Box is EndingsEndBox).ToList();
                Assert.Equal(graph.Endings, ends.Select(e => ((EndingsEndBox)e.Box).Ending));
                if (!layout.Narrow)
                {
                    // Every ending stands at the foot, and no box is wider than 420 times the text factor.
                    Assert.All(ends, e => Assert.Equal(layout.Height - EndingsLayout.Foot, e.Y + e.Height, 6));
                    Assert.All(layout.Boxes, b => Assert.True(b.Width <= EndingsLayout.MaxBox * text + 0.01));
                }
            }
    }

    private static bool Over(EndingsPlace a, EndingsPlace b) => a.X < b.X + b.Width - 0.01 && b.X < a.X + a.Width - 0.01 && a.Y < b.Y + b.Height - 0.01 && b.Y < a.Y + a.Height - 0.01;

    [Fact]
    public void The_columns_are_the_contracts()
    {
        var graph = Graph(Path(Pve));
        var layout = Lay(graph);
        EndingsPlace Box(string key) => layout.Boxes.Single(b => b.Box.Key == key);
        Assert.False(layout.Narrow);
        // 1600 × 900: two sides alike for a decision on the price, by the endings behind them for one on the ending.
        Assert.Equal((18, 351), (Box("answer:armoredCase.kept").X, Box("answer:armoredCase.kept").Width));
        Assert.Equal((383, 351), (Box("answer:armoredCase.given").X, Box("answer:armoredCase.given").Width));
        Assert.Equal((166, 420), (Box("fork:kermanOffer").X, Box("fork:kermanOffer").Width));
        Assert.Equal(175.5, Box("end:survivor").Width);
        Assert.Equal((18, 163.8), (Box("end:savior").X, Math.Round(Box("end:savior").Width, 1)));
        // 2560 at 1.25: a way's share caps the graph no more; one way alone is 560 times the factor.
        Assert.Equal(525, Lay(graph, 1730, 1.25).Boxes.Max(b => b.Width));
        var late = Lay(Graph(Path(Pve, Kept + Card + Helped + "16 17 42 18 19 20A")));
        Assert.All(late.Boxes, b => Assert.Equal((88, 420), (b.X, b.Width)));
        // Too narrow for four columns: under each other, and no cross lines.
        Assert.True(Lay(graph, 600).Narrow);
        Assert.DoesNotContain(Lay(graph, 600).Lines, l => l.Across);
    }

    [Fact]
    public void Choosing_an_open_ending_moves_nothing_and_a_closed_one_brings_every_way_back()
    {
        var early = Path(Pve, Kept + "5 6A");
        var before = Lay(Graph(early));
        foreach (var ending in early.Words.Order)
        {
            var after = Graph(early, ending);
            var layout = EndingsLayout.Of(after, 770, 1, (box, w) => Measure(before.Boxes.Single(b => b.Box.Key == box.Key).Box, w, 1));
            Assert.Equal(before.Boxes.Select(b => (b.Box.Key, b.X, b.Y, b.Width, b.Height)), layout.Boxes.Select(b => (b.Box.Key, b.X, b.Y, b.Width, b.Height)));
            Assert.All(after.Boxes, b => Assert.Equal(b.Endings.Contains(ending) ? EndingsLight.Way : EndingsLight.Dim, b.Light));
            // An answer it needs says so where another ending's stood before; the room is kept.
            foreach (var answer in Answers(after))
                Assert.Equal(answer.Wanted, answer.Fork is not ("armoredCase" or "praporTasks") && early.Needs(ending, answer.Fork) == answer.Side);
        }
        Assert.Contains(Answers(Graph(early, "debtor")), a => a is { Side: "no", Fork: "goOn", For: "For Debtor", Wanted: true });
        var late = Path(Pve, Kept + Card + Helped + "16 17 42 18 19 20A");
        Assert.Equal(["savior"], Graph(late).Endings);
        var closed = Graph(late, "debtor");
        Assert.Equal(["savior", "debtor", "fallen", "survivor"], closed.Endings);
        Assert.Equal(["Your choice", ""], Answers(closed).Where(a => a.Fork == "goOn").Select(a => a.Mine == true ? "Your choice" : ""));
        Assert.Equal(["savior", "debtor", "fallen", "survivor"], closed.Boxes.OfType<EndingsEndBox>().Select(e => e.Ending));
        Assert.Equal(["Your ending", "Closed", "Closed", "Closed"], closed.Boxes.OfType<EndingsEndBox>().Select(e => e.State));
    }

    private static IEnumerable<EndingsAnswer> Answers(EndingsGraph graph) =>
        graph.Boxes.SelectMany(b => b is EndingsAnswerBox answer ? [answer.Answer] : b is EndingsForkBox fork ? fork.Answers : (IEnumerable<EndingsAnswer>)[]);

    [Fact]
    public void What_is_done_folds_with_its_decisions()
    {
        var early = Graph(Path(Pve, Kept + "5 6A"));
        var past = Assert.IsType<EndingsPastBox>(early.Boxes.First());
        Assert.Equal(("4 parts", "You kept it."), (past.Count, Assert.Single(past.Made).Said));
        var now = Assert.Single(early.Boxes, b => b.Now);
        Assert.Equal(("stretch:open", "1 of 5 done"), (now.Key, ((EndingsStretchBox)now).Count));
        Assert.Equal("Part 6", Assert.Single(((EndingsStretchBox)now).Rows).Number);
        var late = Assert.IsType<EndingsPastBox>(Graph(Path(Pve, Kept + Card + Helped + "16 17 42 18 19 20A")).Boxes.First());
        Assert.Equal(["You kept it.", "You accepted. Survivor is closed for good.", "You agreed. Fallen is closed for good.", "You went on. Debtor is closed for good."], late.Made.Select(m => m.Said));
        // Shown in place, the box over them folds them again; a single part done doesn't fold at all.
        Assert.IsType<EndingsUnfoldedBox>(Graph(Path(Pve, Kept + "5 6A"), done: true).Boxes.First());
        Assert.IsType<EndingsPartBox>(Graph(Path(Pve, "1 32A")).Boxes.First());
        // A decision whose answer isn't known stays open in its place, both sides with it, and folding goes on behind it.
        var unknown = Graph(Path(Pve, "1 " + Card + "7A"));
        Assert.Equal(["part:" + StoryPathTests.Id("1"), "fork:armoredCase", "answer:armoredCase.kept", "stretch:keep", "answer:armoredCase.given", "stretch:give", "past", "fork:kermanOffer"],
            unknown.Boxes.Take(8).Select(b => b.Key));
        Assert.Equal(("5 parts", "2 parts", "9 parts"), (((EndingsPastBox)unknown.Boxes.ElementAt(6)).Count, ((EndingsStretchBox)unknown.Boxes.ElementAt(3)).Count, ((EndingsStretchBox)unknown.Boxes.ElementAt(5)).Count));
        Assert.Equal(("A screenshot of Falling Skies settles it.", null), (Fork(unknown, "armoredCase").Settles, Fork(unknown, "armoredCase").Word));
        Assert.Null(Fork(unknown, "kermanOffer").Settles);
        // Finished: the last part stays with its ending.
        var over = Graph(Path(Pve, Kept + Card + "7F 26 49 50 52 28"));
        Assert.Equal(["past", "end:survivor"], over.Boxes.Select(b => b.Key));
        Assert.Equal("Reached", ((EndingsEndBox)over.Boxes.Last()).State);
    }

    [Fact]
    public void Boxes_say_what_they_hold()
    {
        var unread = Graph(Path(Pve), open: ["codes", "give"]);
        string Count(EndingsGraph graph, string id) => ((EndingsStretchBox)graph.Boxes.Single(b => b.Key == "stretch:" + id)).Count;
        Assert.Equal(("2 parts", "5 or 6 parts", "2 parts", "1 part", "9 parts"), (Count(unread, "keep"), Count(unread, "codes"), Count(unread, "pay"), Count(unread, "report"), Count(unread, "give")));
        var codes = (EndingsStretchBox)unread.Boxes.Single(b => b.Key == "stretch:codes");
        Assert.Equal([null, "If you kept the case", "In both cases", null, null, null], codes.Rows.Select(r => r.Head));
        Assert.Equal("Only if you lost access to Lightkeeper", ((EndingsStretchBox)unread.Boxes.Single(b => b.Key == "stretch:give")).Rows[^1].Head);
        Assert.Equal(("In Falling Skies, part 13", "Changes only the price"), (Fork(unread, "armoredCase").Where, Fork(unread, "armoredCase").Tag));
        Assert.Equal(("Part 50", "If you kept the case", 2), (Fork(unread, "praporTasks").Where, Fork(unread, "praporTasks").Tag, Fork(unread, "praporTasks").Answers.Count));
        Assert.Equal(["$40,000, 8 cases", "€30,000, 6 cases", "3,000,000 ₽, 1 case", "Keepsakes only"], unread.Boxes.OfType<EndingsEndBox>().Select(e => e.Reward));
        Assert.Equal("Decide now", Fork(Graph(Path(Pve, Kept + Card + "7A")), "kermanOffer").Word);
        Assert.Equal("Running now", Fork(Graph(Path(Pve, Kept + Card + "7F 26 49 50A")), "praporTasks").Word);
        Assert.Equal("Closes Savior, Debtor and Fallen for good.", Answers(unread).Single(a => a is { Fork: "kermanOffer", Side: "no" }).Closes);
        Assert.Equal("Leave Woods and Reserve, each with a Scav.", ((EndingsStretchBox)Graph(Path(Pvp)).Boxes.Single(b => b.Key == "stretch:fence")).Cost);
    }

    private static EndingsForkBox Fork(EndingsGraph graph, string id) => (EndingsForkBox)graph.Boxes.Single(b => b.Key == "fork:" + id);
}
