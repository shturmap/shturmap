using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session.Tests;

// Which endings the published file's facts leave open for a reading, and what the desk then keeps (docs/QUESTVIEW.md §19,
// "The endings").
public class StoryWaysTests
{
    private const string All = "savior debtor survivor fallen";

    private static readonly GameData Pve = Published(GameMode.Pve), Pvp = Published(GameMode.Pvp);
    private static readonly StoryEndings Ticket = Assert.Single(Pve.QuestCorrections!.StoryEndings);

    internal static GameData Published(GameMode mode, params ApiTask[] more)
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "Shturmap.slnx")))
            root = root.Parent;
        var result = QuestCorrections.Apply(more.ToDictionary(t => t.Id), File.ReadAllText(Path.Combine(root!.FullName, "data", "quest-corrections.json")), mode);
        Assert.Null(result.Problem);
        return new()
        {
            Mode = mode, Language = "en", Maps = new Dictionary<string, ApiMap>(), Tasks = result.Tasks, Traders = new Dictionary<string, ApiTrader>(),
            ItemNames = result.ItemNames, MapDefinitions = [], CheckedAt = DateTimeOffset.Now, QuestCorrections = result,
        };
    }

    // The chapter's parts as the app numbers them, part 1 first.
    internal static IReadOnlyList<string> Parts(GameData data) => GameSession.StoryCandidates(data).Single(c => c.Id == Ticket.Chapter).Parts.Select(p => p.Id).ToList();

    internal static IEnumerable<ApiObjective> Lines(GameData data, string part) => data.Tasks[part].Objectives!.Where(o => o.WordHashes is { Count: > 0 });

    private static Dictionary<string, StoryRecord> Record(IReadOnlyDictionary<string, StoryPartState> parts, IEnumerable<string> read) =>
        new() { [Ticket.Chapter] = new StoryRecord(DateTime.UtcNow, parts) { ObjectiveWords = read.ToDictionary(o => o, _ => "a line read") } };

    private static string Open(GameData data, params (int Part, StoryPartState State)[] seen)
    {
        var parts = Parts(data);
        return Open(data, Record(seen.ToDictionary(s => parts[s.Part - 1], s => s.State), seen.SelectMany(s => Lines(data, parts[s.Part - 1])).Select(o => o.Id)));
    }

    private static string Open(GameData data, IReadOnlyDictionary<string, StoryRecord> records, params (string Quest, QuestState State)[] log)
    {
        var story = data.QuestCorrections!.StoryEndings.Single();
        var known = Known(data, records, log);
        return string.Join(' ', story.Endings.Select(e => e.Id).Where(known.Open.Contains));
    }

    private static StoryKnown Known(GameData data, IReadOnlyDictionary<string, StoryRecord> records, params (string Quest, QuestState State)[] log) =>
        StoryWays.Known(data, data.QuestCorrections!.StoryEndings.Single(), records, Log(log));

    private static Dictionary<string, QuestStatus> Log((string Quest, QuestState State)[] log) =>
        log.ToDictionary(l => l.Quest, l => new QuestStatus(l.Quest, l.State, ObservationSource.Log, new DateTime(2026, 1, 1)));

    // The desk's question (§19): a chapter not read closes nothing and answers nothing, whatever the other one says.
    [Fact]
    public void What_is_closed_never_comes_from_a_chapter_not_read()
    {
        Dictionary<string, StoryRecord> Records(string steps) => StoryPathTests.Reading(Pve, steps).Chapters.ToDictionary(c => c.Key, c => c.Value.Record!);
        var none = new Dictionary<string, QuestStatus>();
        foreach (var falling in new[] { "FS13A", "FS13F FS14", "FS13" })
            Assert.Empty(StoryWays.Closed(Pve, Records(falling), none));
        foreach (var ticket in new[] { "1A", "1 31A", "1 32A", "1 5 6A", "1 5 6 2 3 4 7A", "1 5 6 2 3 4 7 9A", "1 5 6 2 3 4 7F 26A", "7 16A", "7 16F 53A", "17 42 18A" })
        {
            Assert.False(Known(Pve, Records(ticket)).Answers.ContainsKey("armoredCase"), ticket);
            var alone = StoryWays.Closed(Pve, Records(ticket), none).Keys.Order();
            foreach (var falling in new[] { "FS13A ", "FS13F FS14 ", "FS13 " })
                Assert.Equal(alone, StoryWays.Closed(Pve, Records(falling + ticket), none).Keys.Order());
        }
    }

    internal const string Btr = "6744af0969a58fceba101fed", Skier = "67460662d0fbbc74ca0f7229";

    // Of the fork between the two trader quests the log is certain (owner, 2026-12-22).
    [Fact]
    public void Skiers_quest_done_in_the_log_closes_its_ending_and_the_other_traders_none()
    {
        var none = new Dictionary<string, StoryRecord>();
        Assert.Equal("debtor survivor fallen", Open(Pve, none, (Skier, QuestState.Completed)));
        Assert.Equal(All, Open(Pve, none, (Skier, QuestState.Active)));
        Assert.Equal(All, Open(Pve, none, (Btr, QuestState.Completed)));
        Assert.Equal("btr", Known(Pve, none, (Btr, QuestState.Completed)).Answers["btrOrSkier"]);
        Assert.Equal("skier", Known(Pve, none, (Skier, QuestState.Completed)).Answers["btrOrSkier"]);
        // With the screenshots it closes one more; what is left alone then was never decided.
        var parts = Parts(Pve);
        var evidence = Record(new Dictionary<string, StoryPartState> { [parts[15]] = StoryPartState.Done }, Lines(Pve, parts[15]).Select(o => o.Id));
        Assert.Equal("debtor", Open(Pve, evidence, (Skier, QuestState.Completed)));
        Assert.DoesNotContain("goOn", Known(Pve, evidence, (Skier, QuestState.Completed)).Answers.Keys);
        // Where they leave that ending alone, nobody knows what is still open: nothing closes.
        var rest = Record(new Dictionary<string, StoryPartState> { [parts[18]] = StoryPartState.Active }, Lines(Pve, parts[18]).Select(o => o.Id));
        Assert.Equal((All, StoryConflict.Log), (Open(Pve, rest, (Skier, QuestState.Completed)), Known(Pve, rest, (Skier, QuestState.Completed)).Conflict));
        // And the desk keeps nothing for what the log closed, without a screenshot.
        var closed = StoryWays.Closed(Pve, none, Log([(Skier, QuestState.Completed)]));
        Assert.Equal([18, 19, 20, 21, 22, 23, 24, 25, 29, 30], closed.Keys.Select(p => parts.ToList().IndexOf(p) + 1).Order());
    }

    // Which decisions a reading shows as made, by the part read (docs/QUESTVIEW.md §21).
    [Theory]
    [InlineData(5, StoryPartState.Active, "")]
    [InlineData(31, StoryPartState.Active, "")]
    [InlineData(33, StoryPartState.Active, "armoredCase=given")]
    [InlineData(17, StoryPartState.Active, "kermanOffer=yes evidence=yes")]
    [InlineData(19, StoryPartState.Active, "kermanOffer=yes evidence=yes goOn=yes")]
    [InlineData(46, StoryPartState.Active, "kermanOffer=yes evidence=yes goOn=no")]
    [InlineData(24, StoryPartState.Done, "btrOrSkier=btr")]
    [InlineData(27, StoryPartState.Active, "armoredCase=given kermanOffer=no")]
    [InlineData(50, StoryPartState.Active, "armoredCase=kept kermanOffer=no")]
    [InlineData(50, StoryPartState.Failed, "armoredCase=kept kermanOffer=no praporTasks=late")]
    [InlineData(54, StoryPartState.Active, "armoredCase=kept kermanOffer=yes evidence=no")]
    public void A_part_read_shows_the_decisions_before_it(int part, StoryPartState state, string answers)
    {
        var id = Parts(Pve)[part - 1];
        var known = Known(Pve, Record(new Dictionary<string, StoryPartState> { [id] = state }, Lines(Pve, id).Select(o => o.Id)));
        Assert.Equal(answers, string.Join(' ', known.Answers.Select(a => a.Key + "=" + a.Value)));
    }

    // One part on the screen, not done: what it alone proves. The Terminal parts share their lines but for one each; the two
    // keycard tries, the talks with Kerman and Mechanic, the two "ask the traders" and "report to Prapor" say the same words on two ways, and the BTR Driver's
    // standing, the Solar Power and what goes with asking the traders can be shown on another.
    [Fact]
    public void Each_part_on_the_screen_leaves_open_the_endings_it_can_lie_on()
    {
        Dictionary<string, int[]> expected = new()
        {
            [All] = [.. Enumerable.Range(1, 7), 11, 15, 24, 26, 29, 30, .. Enumerable.Range(31, 11), 43, 48, 52, 53, 58],
            ["savior debtor fallen"] = [8, 9, 10, 12, 13, 14, 16],
            ["savior debtor"] = [17, 42],
            ["savior"] = [18, 19, 20, 21, 22, 23, 25, 60, 61],
            ["debtor"] = [44, 45, 46, 47],
            ["survivor"] = [27, 28, 49, 50, 51],
            ["fallen"] = [54, 55, 56, 57, 59],
        };
        var parts = Parts(Pvp);
        Assert.Equal(61, parts.Count);
        // The PMC tasks lie on the PvE way alone, the two exits on the PvP one.
        var pvp = Enumerable.Range(1, 61).Where(n => n is not (22 or 23)).GroupBy(n => Open(Pvp, (n, StoryPartState.Active))).ToDictionary(g => g.Key, g => g.ToArray());
        var pve = Enumerable.Range(1, 59).GroupBy(n => Open(Pve, (n, StoryPartState.Active))).ToDictionary(g => g.Key, g => g.ToArray());
        foreach (var (open, numbers) in expected)
        {
            Assert.Equal((open, string.Join(' ', numbers.Where(n => n is not (22 or 23)))), (open, string.Join(' ', pvp.GetValueOrDefault(open) ?? [])));
            Assert.Equal((open, string.Join(' ', numbers.Where(n => n < 60))), (open, string.Join(' ', pve.GetValueOrDefault(open) ?? [])));
        }
    }

    [Theory]
    [InlineData(7, StoryPartState.Done, "savior debtor fallen")]
    [InlineData(7, StoryPartState.Failed, "survivor")]
    [InlineData(16, StoryPartState.Done, "savior debtor")]
    [InlineData(16, StoryPartState.Failed, "fallen")]
    [InlineData(17, StoryPartState.Done, "savior")]
    [InlineData(42, StoryPartState.Done, "savior")]
    [InlineData(42, StoryPartState.Failed, "debtor")]
    // Worked out by the reader, not read; and the scripted failure is no choice.
    [InlineData(18, StoryPartState.ProbablyStarted, All)]
    [InlineData(10, StoryPartState.Failed, All)]
    public void A_choice_read_closes_the_other_endings(int part, StoryPartState state, string open) => Assert.Equal(open, Open(Pve, (part, state)));

    [Fact]
    public void States_without_a_line_read_and_readings_that_contradict_close_nothing()
    {
        Assert.Equal(All, Open(Pve, new Dictionary<string, StoryRecord>()));
        Assert.Equal(All, Open(Pve, Record(Parts(Pve).ToDictionary(p => p, _ => StoryPartState.Done), [])));
        Assert.Equal(All, Open(Pve, (7, StoryPartState.Failed), (44, StoryPartState.Active)));
        // A shared line of a choice's part isn't the choice: "Talk to Mr. Kerman" stands in six parts.
        var evidence = Parts(Pve)[15];
        var talk = Lines(Pve, evidence).First().Id;
        Assert.Equal(All, Open(Pve, Record(new Dictionary<string, StoryPartState> { [evidence] = StoryPartState.Failed }, [talk])));
    }

    [Fact]
    public void The_desk_drops_what_only_closed_endings_need()
    {
        var parts = Parts(Pve);
        string Item(int part, string type, int at = 0) => Pve.Tasks[parts[part - 1]].Objectives!.Where(o => o.Type == type).ElementAt(at).Items![0];
        var (card, coins, writer, amulet, blank, folders) = (Item(9, "findItem"), Item(13, "giveItem"), Item(14, "findItem"), Item(46, "plantItem"), Item(8, "findItem"), Item(38, "giveItem"));
        List<string> Kept(GameData data, params (int Part, StoryPartState State)[] seen)
        {
            var keep = DeskData.Keep(data, new Dictionary<string, QuestStatus>(), null,
                Record(seen.ToDictionary(s => parts[s.Part - 1], s => s.State), seen.SelectMany(s => Lines(data, parts[s.Part - 1])).Select(o => o.Id)));
            return new[] { card, coins, writer, amulet, blank, folders }.Where(i => keep.NeedsOf(i).Count > 0).ToList();
        }
        string[] all = [card, coins, writer, amulet, blank, folders];
        Assert.Equal(all, Kept(Pve));
        Assert.Equal(all, Kept(Pve, (7, StoryPartState.Done)));
        Assert.Equal(all, Kept(Pve, (16, StoryPartState.Done)));
        Assert.Equal(all.Except([amulet]), Kept(Pve, (42, StoryPartState.Done)));
        Assert.Equal(all.Except([amulet]), Kept(Pve, (16, StoryPartState.Failed)));
        // Survivor: the wiki contradicts itself on the keycard, so what it is made of stays; the Bitcoins go.
        Assert.Equal(all.Except([coins, amulet]), Kept(Pve, (7, StoryPartState.Failed)));
        // Another quest's need of the same item stays as it was.
        var trader = Pve.Tasks[parts[45]] with { Id = "q-other", Story = null, TaskRequirements = [] };
        Assert.Contains(amulet, Kept(Published(GameMode.Pve, trader), (7, StoryPartState.Failed)));
    }

    [Fact]
    public void The_way_to_each_ending_and_its_forks_are_whole()
    {
        foreach (var data in new[] { Pve, Pvp })
        {
            var story = data.QuestCorrections!.StoryEndings.Single();
            var parts = Parts(data);
            Assert.All(story.Parts, p => Assert.Contains(p.Part, parts));
            // The game's data gives the PMC tasks no mode; the wiki has them in PvE alone.
            Assert.Equal(data == Pvp ? [22, 23] : [], parts.Except(story.Parts.Select(p => p.Part)).Select(p => parts.ToList().IndexOf(p) + 1));
            var place = story.Parts.Select((p, i) => (p.Part, i)).ToDictionary(x => x.Part, x => x.i);
            foreach (var ending in story.Endings)
            {
                var way = story.Parts.Where(p => p.Endings.Contains(ending.Id) && !p.Aside).ToList();
                Assert.Equal(ending.Last, way[^1].Part);
                // Each step but the first follows an earlier one of the way, by its own needs or by the wiki's order.
                Assert.All(way.Skip(1).Where(p => !p.Unsure), p => Assert.Contains(data.Tasks[p.Part].TaskRequirements!.Select(r => r.Task).Concat(p.After),
                    n => way.Any(w => w.Part == n) && place[n] < place[p.Part]));
            }
            Assert.All(story.Forks.SelectMany(f => f.Sides).SelectMany(s => s.When).Where(w => story.Forks.Single(f => f.Id == "btrOrSkier").At.Contains(w.Quest) is false),
                w => Assert.Contains(w.Quest, data.Tasks.Keys));
            Assert.Equal(["armoredCase", "kermanOffer", "evidence", "goOn", "praporTasks", "btrOrSkier"], story.Forks.Select(f => f.Id));
        }
    }
}
