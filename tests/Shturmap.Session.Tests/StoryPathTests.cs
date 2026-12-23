using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// The ways to a story chapter's endings, from the published file (docs/QUESTVIEW.md §21). Parts by the app's numbers.
public class StoryPathTests
{
    private static readonly GameData Pve = StoryWaysTests.Published(GameMode.Pve), Pvp = StoryWaysTests.Published(GameMode.Pvp);

    private static readonly string Ticket = Pve.QuestCorrections!.StoryEndings.Single().Chapter;

    // Another chapter's two parts on the way, by the numbers they have there.
    private const string Case = "679cdee4ce3a208fee0ad657", KeptIt = "68cd7d6d9510d63fdb05a76a";

    internal static string Id(string number) => number switch { "FS13" => Case, "FS14" => KeptIt, _ => StoryWaysTests.Parts(Pvp)[int.Parse(number, null) - 1] };

    private static string Number(string part) => part switch { Case => "FS13", KeptIt => "FS14", _ => (StoryWaysTests.Parts(Pvp).ToList().IndexOf(part) + 1).ToString((IFormatProvider?)null) };

    /// <summary>A reading of the chapter, and of the one before it, with a line of each part read: "FS13F" failed, "5" done,
    /// "6A" active.</summary>
    internal static StoryView Reading(GameData data, string steps)
    {
        var states = steps.Split(' ', StringSplitOptions.RemoveEmptyEntries).GroupBy(s => Id(s.TrimEnd('F', 'A'))).Select(g => g.Last()).ToDictionary(s => Id(s.TrimEnd('F', 'A')),
            s => s[^1] == 'F' ? StoryPartState.Failed : s[^1] == 'A' ? StoryPartState.Active : StoryPartState.Done);
        return new StoryView(states.Where(s => QuestList.ChapterOf(data, s.Key) is not null).GroupBy(s => QuestList.ChapterOf(data, s.Key)!).ToDictionary(c => c.Key, c =>
            new StoryChapterState(StoryFreshness.Fresh, new StoryRecord(new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc), c.ToDictionary(s => s.Key, s => s.Value))
            {
                ObjectiveWords = c.SelectMany(s => StoryWaysTests.Lines(data, s.Key)).ToDictionary(o => o.Id, _ => "a line read"),
            }, TimeSpan.FromMinutes(4), 0, false)));
    }

    private static StoryPath Path(GameData data, string steps = "", params (string Quest, QuestState State)[] log) =>
        StoryPath.Of(data, Reading(data, steps), log.ToDictionary(l => l.Quest, l => new QuestStatus(l.Quest, l.State, ObservationSource.Log, new DateTime(2026, 1, 1))), Ticket)!;

    private static string Text(IReadOnlyList<StoryNode> nodes) => string.Join(" ", nodes.Select(n => n switch
    {
        StoryPartsNode { Stretch: null } p => Text(p.Steps[0]),
        StoryPartsNode p => $"{p.Stretch!.Id}({string.Join(' ', p.Steps.Select(Text))})",
        StoryEndNode e => $"{Text(e.Last)}={e.Ending.Id}",
        StoryForkNode { Ways.Count: 0 } f => f.Choice.Id + "?",
        StoryForkNode f => $"{f.Choice.Id}{{{string.Join(" | ", f.Ways.Select(w => w.Key + ": " + Text(w.Value)))}}}",
        _ => "",
    }));

    private static string Text(StoryStep step) => Number(step.Part) + (step.Continued ? "+" : "") + (step.Head is { } head ? "[" + (head.Contains('.') ? head.Split('.')[1] : "sometimes") + "]" : "");

    private const string Rest = "evidence{yes: 17 goOn{yes: rest(17+ 18 19 20) btrOrSkier? fence(21 22 23) 25=savior | no: debt(43 44 45 46) 47=debtor} | ";

    // Part 8 left active behind the ending: the chapter is over, so nothing of it is active, on its chip or in the plan.
    [Fact]
    public void A_reached_ending_leaves_no_part_active()
    {
        bool Active(string steps) => Reading(Pve, steps).Chips(Pve, new Dictionary<string, QuestStatus>()).Single(c => c.Id == Ticket).Active;
        Assert.True(Active("1 2 3 8A"));
        Assert.False(Active("1 2 3 8A 25"));
        Assert.NotEmpty(StoryProgress.WithActive(Pve, new Dictionary<string, QuestStatus>(), Reading(Pve, "1 2 3 8A")));
        Assert.Empty(StoryProgress.WithActive(Pve, new Dictionary<string, QuestStatus>(), Reading(Pve, "1 2 3 8A 25")));
    }

    [Fact]
    public void The_graph_follows_from_the_record()
    {
        const string Activate = "kermanOffer{yes: activate(9 10 11 12 13 14 8 15) ";
        Assert.Equal("1 armoredCase{kept: keep(FS14 31) | given: give(32 33 34 35 36 37 38 39 40 41[sometimes])} open(5 6 2 3 4) " + Activate + Rest
            + "no: codes(53 54[kept] 55 56 57 58) 59=fallen} | no: pay(26 27[given] 49[kept]) praporTasks? report(51[late] 52) 28=survivor}", Text(Path(Pve).Nodes));
        Assert.Equal(Text(Path(Pve).Nodes).Replace("21 22 23", "21 60 61", StringComparison.Ordinal), Text(Path(Pvp).Nodes));
        // One answer known: its parts alone, and what holds for it no longer says so.
        Assert.Equal("1 armoredCase{kept: keep(FS14 31)} open(5 6 2 3 4) " + Activate + Rest.Replace("46)", "46 41[sometimes])", StringComparison.Ordinal)
            + "no: codes(53 54 55 56 57 58) 59=fallen} | no: pay(26 49) praporTasks? report(51[late] 52) 28=survivor}", Text(Path(Pve, "FS13F").Nodes));
        Assert.Equal("1 armoredCase{given: give(32 33 34 35 36 37 38 39 40 41[sometimes])} open(5 6 2 3 4) " + Activate + Rest
            + "no: codes(53 55 56 57 58) 59=fallen} | no: pay(26 27) report(52) 28=survivor}", Text(Path(Pve, "FS13").Nodes));
        Assert.Null(StoryPath.Of(Pve, StoryView.None, new Dictionary<string, QuestStatus>(), KeptIt));
        Assert.Equal((Ticket, Ticket, null), (StoryPath.ChapterOf(Pve, Id("5")), StoryPath.ChapterOf(Pve, Ticket), StoryPath.ChapterOf(Pve, KeptIt)));
    }

    // Every way through the chapter, as read from the wiki part by part: "F" for one the game or the answer ends as failed.
    // Part 17 goes on behind its decision, and stays unfinished where the answer is to stop.
    private const string Kept = "FS13F FS14 1 31 ", Given = "FS13 1 32 33 34 35 36 37 38 39 40 ", Card = "5 6 2 3 4 ", Helped = "7 9 10F 11 12 13 14 8 15 ";

    public static TheoryData<GameMode, string, string, string> Ways()
    {
        var ways = new TheoryData<GameMode, string, string, string>();
        foreach (var mode in new[] { GameMode.Pve, GameMode.Pvp })
            foreach (var (kept, start) in new[] { (true, Kept + Card), (false, Given + Card) })
            {
                var answers = kept ? "armoredCase=kept " : "armoredCase=given ";
                ways.Add(mode, "savior", start + Helped + "16 17A 42 17 18 19 20 24 21 " + (mode == GameMode.Pve ? "22 23 " : "60 61 ") + "25", answers + "kermanOffer=yes evidence=yes goOn=yes btrOrSkier=btr");
                ways.Add(mode, "debtor", start + Helped + "16 17A 42F 43 44 45 46 47", answers + "kermanOffer=yes evidence=yes goOn=no");
                ways.Add(mode, "fallen", start + Helped + (kept ? "16F 53 54 55 56 57 58 59" : "16F 53 55 56 57 58 59"), answers + "kermanOffer=yes evidence=no");
                ways.Add(mode, "survivor", start + (kept ? "7F 26 49 50 52 28" : "7F 26 27 52 28"), answers + "kermanOffer=no" + (kept ? " praporTasks=inTime" : ""));
            }
        foreach (var mode in new[] { GameMode.Pve, GameMode.Pvp })
            ways.Add(mode, "survivor", Kept + Card + "7F 26 49 50F 51 52 28", "armoredCase=kept kermanOffer=no praporTasks=late");
        return ways;
    }

    [Theory]
    [MemberData(nameof(Ways))]
    public void Each_way_is_walked_to_its_ending(GameMode mode, string ending, string way, string answers)
    {
        var data = mode == GameMode.Pve ? Pve : Pvp;
        var steps = way.Split(' ');
        var given = answers.Split(' ').Select(a => a.Split('=')).ToDictionary(a => a[0], a => a[1]);
        var left = int.MaxValue;
        for (var at = 0; at <= steps.Length; at++)
        {
            // Everything before is done, this one active.
            var path = Path(data, string.Join(' ', steps.Take(at)) + (at < steps.Length ? " " + steps[at].TrimEnd('F', 'A') + "A" : ""));
            Assert.Equal(StoryConflict.None, path.Known.Conflict);
            Assert.True(path.IsOpen(ending));
            Assert.All(path.Known.Answers, a => Assert.Equal(given[a.Key], a.Value));
            // The way shown holds every step still to come, in its order, and nothing that is behind the player as open.
            var shown = path.Way(ending);
            var ahead = shown.Where(p => !StoryPath.IsDone(p)).Select(p => Number(p.Part)).ToList();
            var rest = steps.Skip(at).Select(s => s.TrimEnd('F', 'A')).Where(s => !s.StartsWith("FS", StringComparison.Ordinal)).ToList();
            Assert.Equal(rest, ahead.Where(rest.Contains));
            if (at == steps.Length)
            {
                Assert.Equal((EndingState.Reached, ending), (path.State(ending), path.Reached));
                Assert.Null(path.Next(ending));
                Assert.Equal(new StoryAhead(0, 0, 0), path.Ahead(ending));
                Assert.Equal(given.OrderBy(a => a.Key), path.Known.Answers.OrderBy(a => a.Key));
                break;
            }
            // Where the player is, it says; a decision's part stands there as the decision.
            if (path.Read)
            {
                Assert.Equal(steps[at].TrimEnd('F', 'A'), Number(path.Next(ending)!.Part));
                Assert.Equal(path.Endings.Forks.Any(f => path.Words.Forks[f.Id].Part == Id(steps[at].TrimEnd('F', 'A'))), path.Next(ending) is StoryChoice);
                Assert.Equal(path.Next(ending) is StoryChoice, path.DecideNow(null) is not null);
            }
            var count = path.Ahead(ending);
            var togo = rest.Distinct().Count();
            Assert.InRange(togo, count.Parts, count.Most + (way.Contains("51", StringComparison.Ordinal) ? 1 : 0));
            Assert.True(count.Most <= left);
            left = count.Most;
            // Once the case is settled the count is exact; only a time limit missed later adds a part.
            if (path.Known.Answers.ContainsKey("armoredCase"))
                Assert.Equal(togo - (rest.Contains("51") && !path.Known.Answers.ContainsKey("praporTasks") ? 1 : 0), count.Parts);
        }
    }

    // The chapter before it read not at all, in part, or with the answer: no side of a decision not known is done, and
    // nothing before the furthest part read is ahead (§21, "What is known of the player's way").
    [Theory]
    [MemberData(nameof(Ways))]
    public void What_was_not_read_is_neither_done_nor_ahead(GameMode mode, string ending, string way, string answers)
    {
        var data = mode == GameMode.Pve ? Pve : Pvp;
        var kept = answers.Contains("armoredCase=kept", StringComparison.Ordinal);
        var steps = way.Split(' ').Where(s => !s.StartsWith("FS", StringComparison.Ordinal)).ToArray();
        foreach (var before in new[] { "", "FS13A ", kept ? "FS13F " : "FS13 ", kept ? "FS13F FS14 " : "FS13 " })
            for (var at = 0; at <= steps.Length; at++)
            {
                var path = Path(data, before + string.Join(' ', steps.Take(at)) + (at < steps.Length ? " " + steps[at].TrimEnd('F', 'A') + "A" : ""));
                Assert.True(path.IsOpen(ending));
                var settled = path.Known.Answers.ContainsKey("armoredCase");
                Assert.True(settled || before is "" or "FS13A ");
                var sides = path.Endings.Parts.Where(p => p.On.ContainsKey("armoredCase")).Select(p => p.Part).Append(KeptIt).ToHashSet();
                foreach (var place in path.Words.Order.SelectMany(path.Way))
                    if (!settled && (sides.Contains(place.Part) || place is StoryChoice { Id: "armoredCase" }))
                        Assert.False(StoryPath.IsDone(place), $"{Number(place.Part)} done at {at} of {way}");
                var past = steps.Take(at + 1).Any(s => s.TrimEnd('F', 'A') != "1");
                var choice = path.Choice("armoredCase");
                Assert.Equal(!settled && past, choice.Passed);
                Assert.False(choice.Passed && (choice.Now || path.DecideNow(null)?.Id == "armoredCase" || path.NextChoice(ending)?.Choice.Id == "armoredCase"));
                var ahead = path.Way(ending).Where(p => !StoryPath.IsBehind(p)).Select(p => Number(p.Part)).ToList();
                var rest = steps.Skip(at).Select(s => s.TrimEnd('F', 'A')).ToList();
                Assert.Empty(steps.Take(at).Select(s => s.TrimEnd('F', 'A')).Except(rest).Intersect(ahead));
                Assert.Equal(rest, ahead.Where(rest.Contains));
                if (past)
                    Assert.DoesNotContain("FS14", ahead);
                var count = path.Ahead(ending);
                Assert.InRange(rest.Distinct().Count(), count.Parts, count.Most + (way.Contains("51", StringComparison.Ordinal) ? 1 : 0));
                Assert.Equal(at < steps.Length ? rest[0] : null, path.Next(ending) is { } next ? Number(next.Part) : null);
                // The graph names the undecided one in its place, and never among what is done.
                var graph = EndingsGraph.Build(path, null, false, new HashSet<string>());
                Assert.Equal(!settled, graph.Boxes.Any(b => b is EndingsForkBox { Fork: "armoredCase" } fork
                    && fork.Settles == (past ? "A screenshot of Falling Skies settles it." : null)));
                Assert.True(settled || graph.Boxes.OfType<EndingsPastBox>().All(b => b.Made.All(m => m.Fork != "armoredCase")));
            }
    }

    // The reader works out what lies before a part it reads; on a way that parts, that proves neither side.
    [Fact]
    public void What_was_only_worked_out_is_done_where_every_way_needs_it()
    {
        StoryPath Seen(string steps, string read)
        {
            var view = Reading(Pve, steps);
            var state = view.Of(Ticket);
            var lines = read.Split(' ').SelectMany(n => StoryWaysTests.Lines(Pve, Id(n))).Select(o => o.Id).ToHashSet();
            var record = state.Record! with { ObjectiveWords = state.Record!.ObjectiveWords.Where(w => lines.Contains(w.Key)).ToDictionary(w => w.Key, w => w.Value) };
            return StoryPath.Of(Pve, new StoryView(new Dictionary<string, StoryChapterState> { [Ticket] = state with { Record = record } }), new Dictionary<string, QuestStatus>(), Ticket)!;
        }
        Dictionary<string, StoryStepState> States(StoryPath path, string ending) =>
            path.Way(ending).OfType<StoryStep>().Where(s => !s.Continued && !s.Optional).ToDictionary(s => Number(s.Part), s => s.State);

        var last = Seen("1 5 6 2 3 4 7F 26 27 49 50 51 52 28A", "28");
        var states = States(last, "survivor");
        Assert.All(["1", "5", "4", "26", "52"], n => Assert.Equal(StoryStepState.Done, states[n]));
        Assert.All(["FS14", "31", "32", "40", "27", "49", "51"], n => Assert.Equal(StoryStepState.Behind, states[n]));
        Assert.Equal((1, 1, 0), (last.Ahead("survivor").Parts, last.Ahead("survivor").Most, last.Ahead("survivor").Decisions));
        // Part 43 can be offered on another way too, so it proves nothing of the ways before it.
        var unsure = Seen("1 5 6 2 3 4 7 9 10F 11 12 13 14 8 15 16 43A", "43");
        Assert.Equal(4, unsure.Known.Open.Count);
        Assert.Equal(StoryStepState.NotStarted, States(unsure, "savior")["9"]);
        Assert.Equal(StoryStepState.Done, States(unsure, "savior")["5"]);
    }

    // The last raid lies behind the part that waits for one of the two trader quests.
    [Fact]
    public void Saviors_last_raid_shows_the_BTR_Drivers_quest_done()
    {
        Assert.Equal("btr", Path(Pve, "25A").Known.Answers["btrOrSkier"]);
        Assert.False(Path(Pve, "47A").Known.Answers.ContainsKey("btrOrSkier"));
        Assert.False(Path(Pve, "20A").Known.Answers.ContainsKey("btrOrSkier"));
    }

    [Fact]
    public void A_part_has_the_sign_of_what_the_player_goes_out_to_do()
    {
        foreach (var (kind, parts) in new[]
        {
            (ObjectiveKind.Exploration, "10 15 26"), (ObjectiveKind.Pickup, "35"), (ObjectiveKind.FindInRaid, "6 2 3 9 13 14 8 17 44 50 54 55 57 58 38"), (ObjectiveKind.Elimination, "22 23 39 45"),
            (ObjectiveKind.Place, "46"), (ObjectiveKind.Survive, "25 28 47 59 60 61"), (ObjectiveKind.Trader, "1 31 32 33 5 7 11 12 16 42 18 19 20 27 49 51 52 53 56"),
        })
            foreach (var part in parts.Split(' '))
            {
                Assert.Equal((part, kind), (part, Path(Pvp).Kind(Id(part))));
                // The same sign on the part's card, in the lists and in Plan.
                Assert.Equal((part, kind), (part, QuestCards.Build(Pvp, new Dictionary<string, QuestStatus>(), Id(part))!.Kind));
            }
        Assert.Equal(ObjectiveKind.FindInRaid, Path(Pve).Way("savior").OfType<StoryStep>().First(s => Number(s.Part) == "17").Kind);
    }

    [Fact]
    public void What_is_ahead_counts_the_shorter_and_the_longer_way()
    {
        var unread = Path(Pve);
        Assert.Equal(new Dictionary<string, StoryAhead>
        {
            ["savior"] = new(27, 35, 5), ["debtor"] = new(24, 32, 4), ["fallen"] = new(24, 31, 3), ["survivor"] = new(13, 20, 3),
        }, unread.Words.Order.ToDictionary(e => e, unread.Ahead));
        Assert.All(unread.Words.Order, e => Assert.Equal(EndingState.NotRead, unread.State(e)));
        Assert.Equal(("armoredCase", 1), (unread.NextChoice("savior")!.Value.Choice.Id, unread.NextChoice("savior")!.Value.Parts));
        // What each answer closes on its own way, and what closed an ending.
        Assert.Equal(["survivor"], unread.Closes("kermanOffer", "yes"));
        Assert.Equal(["savior", "debtor", "fallen"], unread.Closes("kermanOffer", "no"));
        Assert.Equal(["debtor"], unread.Closes("goOn", "yes"));
        Assert.Equal(["savior"], unread.Closes("btrOrSkier", "skier"));
        Assert.Equal(["29", "30"], unread.Afterwards("savior").Select(Number));
        Assert.Equal(["48"], unread.Afterwards("debtor").Select(Number));
        Assert.Empty(unread.Afterwards("fallen"));
        var refused = Path(Pve, Kept + Card + "7 9 10F 11 12 13 14 8 15 16F 53A");
        Assert.Equal((EndingState.Closed, EndingState.Closed, EndingState.Yours, EndingState.Closed),
            (refused.State("savior"), refused.State("debtor"), refused.State("fallen"), refused.State("survivor")));
        Assert.Equal((("kermanOffer", "yes"), ("evidence", "no")), (refused.ClosedBy("survivor")!.Value, refused.ClosedBy("savior")!.Value));
    }

    [Fact]
    public void The_collecting_goes_on_behind_its_decision()
    {
        const string Before = Kept + Card + Helped + "16 ";
        StoryStep[] Pieces(StoryPath path) => path.Way("savior").OfType<StoryStep>().Where(s => Number(s.Part) == "17").ToArray();
        var first = Pieces(Path(Pve, Before + "17A"));
        Assert.Equal((StoryStepState.Active, StoryStepState.NotStarted), (first[0].State, first[1].State));
        Assert.NotEqual(first[0].Title, first[1].Title);
        // Both stand on the game's screen while it asks.
        var asked = Pieces(Path(Pve, Before + "17A 42A"));
        Assert.Equal((StoryStepState.Done, StoryStepState.NotStarted), (asked[0].State, asked[1].State));
        var on = Path(Pve, Before + "17A 42");
        Assert.Equal((StoryStepState.Done, StoryStepState.Active), (Pieces(on)[0].State, Pieces(on)[1].State));
        Assert.True(on.Next("savior") is StoryStep { Continued: true });
    }

    [Fact]
    public void The_log_closes_the_traders_ending_before_anything_is_read()
    {
        var path = Path(Pve, "", (StoryWaysTests.Skier, QuestState.Completed));
        Assert.Equal((EndingState.Closed, EndingState.NotRead), (path.State("savior"), path.State("debtor")));
        Assert.Equal(("btrOrSkier", "skier"), path.ClosedBy("savior")!.Value);
        Assert.False(path.Read);
    }
}
