using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The quest view's answers and goal graph (docs/QUESTVIEW.md §6; owner, 2026-12-18): what a quest still needs, what it
// opens, Kappa by the game's 1.0 rule, the steps and their groups, the gates on rows, the needs the logs can't show, the
// routes of which a player takes one, the longest remaining chain, the done quests folded and the graph's layout. Every
// name and id is made up.
public class QuestAnswersTests
{
    private const string Ferry = "t-ferry", Mill = "t-mill";
    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0);

    private static ApiTask Quest(string id, string name, int level = 0, string trader = Ferry, string? reward = null,
        List<ApiTraderRequirement>? gates = null, params ApiTaskRequirement[] needs) =>
        new(id, name, null, trader, null, level, false, false, null, null, null, false, needs.ToList(), [], null,
            TraderRequirements: gates, FinishRewards: reward is null ? null : new ApiTaskRewards([new ApiRewardItem(reward, 1)]));

    private static ApiTaskRequirement Need(string id, params string[] statuses) => new(id, statuses.Length == 0 ? ["complete"] : statuses.ToList());

    private static GameData Data(params ApiTask[] tasks) => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = new Dictionary<string, ApiMap>(),
        Tasks = tasks.ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Ferry] = new(Ferry, "Ferry", null, null), [Mill] = new(Mill, "Mill", null, null) },
        ItemNames = new Dictionary<string, string>(),
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
    };

    private static QuestStatus State(string id, QuestState state) => new(id, state, ObservationSource.Log, Day);

    private static Dictionary<string, QuestStatus> States(params QuestStatus[] states) => states.ToDictionary(s => s.QuestId);

    // A line First Light (done) → Second Bell (level 10) → Third Watch (level 12) → Fourth Gate, which also needs Mill's Side
    // Road, active.
    private static GameData Line() => Data(
        Quest("a1", "First Light"),
        Quest("a2", "Second Bell", 10, needs: Need("a1")),
        Quest("a3", "Third Watch", 12, needs: Need("a2")),
        Quest("a4", "Fourth Gate", needs: [Need("a3"), Need("a5")]),
        Quest("a5", "Side Road", trader: Mill));

    private static Dictionary<string, QuestStatus> LineStates() => States(State("a1", QuestState.Completed), State("a5", QuestState.Active));

    private static string Groups(QuestAnswer answer) =>
        string.Join(" | ", answer.Groups.Select(g => $"{g.Id}: {string.Join(" ", g.Rows.Select(r => r.QuestId))}"));

    private static QuestAnswerRow RowOf(QuestAnswer answer, string id) => answer.Groups.SelectMany(g => g.Rows).Single(r => r.QuestId == id);

    [Theory]
    [InlineData(1)]
    [InlineData(18)]
    [InlineData(53)]
    public void Goal_tiles_fit_even_a_viewport_narrower_than_the_normal_insets(double width)
    {
        var graph = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a4"))!.Graph;
        var layout = QuestAnswers.Lay(graph, width);
        Assert.True(layout.Width <= width);
        Assert.All(layout.Tiles, t => Assert.True(t.X >= 0 && t.X + layout.TileWidth <= width));
        Assert.All(layout.Lines.Where(l => l.Via is not null), l => Assert.InRange(l.Via!.Value, 0, width));
    }

    [Fact]
    public void What_a_quest_still_needs_walks_back_through_unmet_conditions_in_steps_the_goal_last()
    {
        var answer = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a4"))!;

        // First Light is done: the walk ends there. Active first within a step.
        Assert.Equal("answer:now: a5 a2 | answer:after: a3 | answer:goal: a4", Groups(answer));
        Assert.Equal("Before Fourth Gate", answer.Title);
        Assert.Equal("3 quests with unmet conditions", answer.Count);
        Assert.False(answer.Nothing);
        Assert.Equal(["a2", "a3", "a4", "a5"], answer.Quests.Order());
        Assert.Equal(["Your level isn't known, so level gates are listed without a verdict."], answer.Notes);
    }

    [Fact]
    public void A_row_says_its_state_and_its_gates_once()
    {
        var answer = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a4"))!;

        Assert.Equal("Ferry · 10 · Could start", RowOf(answer, "a2").Meta);
        Assert.Equal("Could start · needs level 10", RowOf(answer, "a2").Gates);
        Assert.Equal("Ferry · 12 · Not seen yet", RowOf(answer, "a3").Meta);
        Assert.Equal("Needs Second Bell done, level 12", RowOf(answer, "a3").Gates);
        Assert.Equal("Already active", RowOf(answer, "a5").Gates);
        Assert.Equal("Mill · No level · Active", RowOf(answer, "a5").Meta);
        Assert.Equal("Needs Third Watch done, Side Road done", RowOf(answer, "a4").Gates);
    }

    [Fact]
    public void The_longest_remaining_chain_counts_quests_not_done_the_goal_included()
    {
        var answer = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a4"))!;

        Assert.Equal(["a2", "a3", "a4"], answer.Chain.Order());
        Assert.True(RowOf(answer, "a3").OnChain);
        Assert.False(RowOf(answer, "a5").OnChain);
        Assert.Equal(3, answer.Graph.Chain);
    }

    [Fact]
    public void An_answer_that_joins_has_a_graph_and_a_straight_line_has_none()
    {
        var joins = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a4"))!.Graph;
        Assert.False(joins.Straight);
        Assert.Equal("The way to your goal", joins.Title);
        Assert.Equal("a4", joins.Goal);
        Assert.Equal(["a5 0", "a2 0", "a3 1", "a4 2"], joins.Tiles.Select(t => $"{t.QuestId} {t.Step}"));
        Assert.Equal(["a2>a3:True", "a3>a4:True", "a5>a4:False"], joins.Edges.Select(e => $"{e.From}>{e.To}:{e.OnChain}").Order());

        var straight = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a3"))!;
        Assert.True(straight.Graph.Straight);
        Assert.Equal(2, straight.Graph.Count);
        Assert.Equal("1 quest with unmet conditions", straight.Count);
    }

    [Fact]
    public void Nothing_left_says_so_and_draws_no_graph()
    {
        var answer = QuestAnswers.Build(Line(), LineStates(), QuestAsk.Needs("a2"))!;

        Assert.True(answer.Nothing);
        Assert.Equal("0 quests with unmet conditions", answer.Count);
        Assert.True(answer.Graph.Straight);
        Assert.Equal("answer:goal: a2", Groups(answer));
    }

    [Fact]
    public void A_need_the_logs_cant_show_keeps_its_quest_and_marks_both_rows()
    {
        var data = Data(Quest("b1", "Old Debt"), Quest("b2", "New Debt", needs: Need("b1", "active")));
        var answer = QuestAnswers.Build(data, States(State("b1", QuestState.Completed)), QuestAsk.Needs("b2"))!;
        // The chain marks what remains: not the done quest at its start.
        Assert.Equal(["b2"], answer.Chain);

        // Old Debt is done, but New Debt needs it active: it stays, under Needs another state.
        Assert.Equal("answer:state: b1 | answer:goal: b2", Groups(answer));
        Assert.Equal(["Needs Old Debt active · your log shows it done"], RowOf(answer, "b2").StateNeeds);
        Assert.Equal(["New Debt needs it active · your log shows it done"], RowOf(answer, "b1").StateNeeds);
        Assert.Equal("Done", RowOf(answer, "b1").Gates);
        // The state need leaves the gates line.
        Assert.Null(RowOf(answer, "b2").Gates);
        // In the graph the done quest stays drawn, its line dashed.
        Assert.True(answer.Graph.StateNeeds);
        Assert.Equal(0, answer.Graph.DoneHidden);
        Assert.Equal("Done · state need", answer.Graph.Tiles.Single(t => t.QuestId == "b1").State);
        Assert.True(answer.Graph.Edges.Single().Dashed);

        var unseen = QuestAnswers.Build(data, States(), QuestAsk.Needs("b2"))!;
        Assert.Equal(["Needs Old Debt active · your log hasn't seen it yet"], RowOf(unseen, "b2").StateNeeds);
    }

    // Fork, then Left Path (Fork done) → Left Far, or Right Path (Fork failed); Join needs Left Far and Right Path.
    private static GameData Fork() => Data(
        Quest("c1", "Fork"),
        Quest("c2", "Left Path", needs: Need("c1")),
        Quest("c3", "Right Path", needs: Need("c1", "failed")),
        Quest("c4", "Left Far", needs: Need("c2")),
        Quest("c5", "Join", needs: [Need("c4"), Need("c3")]));

    [Fact]
    public void Needs_that_exclude_each_other_are_routes_and_the_shorter_counts()
    {
        var answer = QuestAnswers.Build(Fork(), States(), QuestAsk.Needs("c5"))!;

        Assert.Equal("answer:now: c1 | answer:routes:  | answer:route:a: c2 c4 | answer:route:b: c3 | answer:goal: c5", Groups(answer));
        Assert.Equal(["One of these", "If Fork is done", "If Fork failed"], answer.Groups.Skip(1).Take(3).Select(g => g.Head));
        Assert.True(answer.Groups[2].Sub);
        Assert.Equal("2 quests with unmet conditions · or 3 by the other route", answer.Count);
        // The chain on the shorter route.
        Assert.Equal(["c1", "c3", "c5"], answer.Chain.Order());
        // Every route drawn, its tiles carrying their condition, the lines into the join dashed.
        Assert.Equal("Not seen yet · state need · If Fork failed", answer.Graph.Tiles.Single(t => t.QuestId == "c3").State);
        Assert.Equal(["c3>c5", "c4>c5"], answer.Graph.Edges.Where(e => e.Dashed && e.To == "c5").Select(e => $"{e.From}>{e.To}").Order());
    }

    [Fact]
    public void A_route_the_log_has_closed_leaves_the_answer()
    {
        var answer = QuestAnswers.Build(Fork(), States(State("c1", QuestState.Completed)), QuestAsk.Needs("c5"))!;

        Assert.Equal("answer:now: c2 | answer:after: c4 | answer:goal: c5", Groups(answer));
        Assert.Equal("2 quests with unmet conditions", answer.Count);
    }

    [Fact]
    public void What_a_quest_opens_puts_its_direct_follow_ups_first_and_folds_the_later()
    {
        var answer = QuestAnswers.Build(Fork(), States(), QuestAsk.Opens("c1"))!;

        Assert.Equal("What Fork opens", answer.Title);
        Assert.Equal("4 follow-ups · 2 direct, 2 later", answer.Count);
        Assert.Equal("answer:direct: c2 c3", Groups(answer));
        Assert.Equal(2, answer.Later);
        Assert.Equal("Could start after this", RowOf(answer, "c2").Gates);
        Assert.Equal(["Needs Fork failed · your log hasn't seen it yet"], RowOf(answer, "c3").StateNeeds);
        Assert.Equal("Direct and later follow-ups", answer.Graph.Title);
        Assert.Equal("c1", answer.Graph.Goal);
        // The chosen quest is the graph's first step, each follow-up after what it needs.
        Assert.Equal(["c1 0", "c2 1", "c3 1", "c4 2", "c5 3"], answer.Graph.Tiles.Select(t => $"{t.QuestId} {t.Step}"));

        var shown = QuestAnswers.Build(Fork(), States(), QuestAsk.Opens("c1"), laterShown: true)!;
        Assert.Equal("answer:direct: c2 c3 | answer:later: c4 c5", Groups(shown));
    }

    [Fact]
    public void The_graph_folds_the_answers_done_quests_and_draws_them_when_shown()
    {
        var data = Data(Quest("d1", "Root"), Quest("d2", "Done Child", needs: Need("d1")), Quest("d3", "Next", needs: Need("d2")));
        var states = States(State("d1", QuestState.Completed), State("d2", QuestState.Completed));

        var folded = QuestAnswers.Build(data, states, QuestAsk.Opens("d1"))!.Graph;
        Assert.Equal(1, folded.DoneHidden);
        Assert.Equal(["d1", "d3"], folded.Tiles.Select(t => t.QuestId));
        // Neither needs the other: no quest needs or leads to more than one, so no graph.
        Assert.True(folded.Straight);

        var shown = QuestAnswers.Build(data, states, QuestAsk.Opens("d1"), doneShown: true)!.Graph;
        Assert.Equal(0, shown.DoneHidden);
        Assert.Equal(1, shown.DoneCount);
        Assert.Equal(["d1", "d2", "d3"], shown.Tiles.Select(t => t.QuestId));
        Assert.True(shown.Straight);
    }

    [Fact]
    public void Kappa_is_the_part_of_its_set_not_done_with_its_gates_on_the_goals_row()
    {
        var data = Data(
            Quest("k1", "Big Prize", 42, trader: Mill, reward: QuestList.KappaContainer,
                gates: [new(Ferry, "level", ">=", 2), new(Mill, "reputation", ">=", 0.2)], needs: [Need("k2"), Need("k3", "active", "complete")]),
            Quest("k2", "Small Step"),
            Quest("k3", "Long Haul"),
            Quest("k4", "Elsewhere"));
        var answer = QuestAnswers.Build(data, States(State("k2", QuestState.Completed), State("k3", QuestState.Active)), QuestAsk.Kappa("k1"))!;

        // Long Haul is active, which Big Prize accepts: the walk doesn't reach it, but it isn't done.
        Assert.Equal("answer:now: k3 | answer:goal: k1", Groups(answer));
        Assert.Equal("To Kappa", answer.Title);
        Assert.Equal("2 quests left", answer.Count);
        Assert.Equal("Could start · needs level 42, Ferry loyalty 2, Mill standing at least 0.2", RowOf(answer, "k1").Gates);
        Assert.Equal(["Your level isn't known, so level gates are listed without a verdict.", "Shturmap can't see loyalty or standing: check them with the trader."],
            answer.Notes);
    }

    [Fact]
    public void An_unlocks_answer_is_what_its_quest_still_needs()
    {
        var unlock = new QuestUnlock("i-rifle", "Long Rifle", false, Ferry, "Ferry", 2, "a3", "Third Watch");
        var answer = QuestAnswers.Build(Line(), LineStates(), QuestAsk.For(unlock))!;

        Assert.Equal("To unlock Long Rifle", answer.Title);
        Assert.Equal("To unlock Long Rifle", answer.Graph.Title);
        Assert.Equal("answer:now: a2 | answer:goal: a3", Groups(answer));
    }

    [Fact]
    public void A_cycle_of_needs_ends()
    {
        var data = Data(Quest("r1", "Round", needs: Need("r2")), Quest("r2", "About", needs: Need("r1")));

        var answer = QuestAnswers.Build(data, States(), QuestAsk.Needs("r1"))!;
        Assert.Equal(["r1", "r2"], answer.Quests.Order());
        Assert.NotNull(QuestAnswers.Build(data, States(), QuestAsk.Opens("r1")));
        Assert.Null(QuestAnswers.Build(data, States(), QuestAsk.Needs("gone")));
    }

    [Fact]
    public void The_graph_lays_out_top_to_bottom_in_rows_that_fit_the_width()
    {
        var data = Data(
            Quest("g0", "Goal", needs: [Need("g1"), Need("g2"), Need("g3"), Need("g4"), Need("g5")]),
            Quest("g1", "One"), Quest("g2", "Two"), Quest("g3", "Three"), Quest("g4", "Four"), Quest("g5", "Five"));
        var graph = QuestAnswers.Build(data, States(), QuestAsk.Needs("g0"))!.Graph;

        // aw = 774 − 54 = 720: ⌊740 / 200⌋ = 3 a row, each min(260, ⌊(720 − 40) / 3⌋) = 226 wide.
        var layout = QuestAnswers.Lay(graph, 774, 92);
        Assert.Equal(3, layout.PerRow);
        Assert.Equal(226, layout.TileWidth);
        Assert.Equal(92, layout.TileHeight);
        Assert.Equal([12.0, 12 + 28 + 92 + 14 + 92 + 36], layout.Heads.Select(h => h.Y));
        var first = layout.Tiles[0];
        var fourth = layout.Tiles[3];
        Assert.Equal((18.0, 40.0), (first.X, first.Y));
        Assert.Equal((18.0, 40 + 92 + 14.0), (fourth.X, fourth.Y));
        Assert.Equal(18 + 226 + 20, layout.Tiles[1].X);
        Assert.True(layout.Width <= 774);
        // A line from the needed tile's foot centre to the needing one's top centre.
        var goal = layout.Tiles.Single(t => t.QuestId == "g0");
        var line = layout.Lines.Single(l => l.From == "g1");
        Assert.Equal((first.X + 113, first.Y + 92, goal.X + 113, goal.Y), (line.X1, line.Y1, line.X2, line.Y2));

        // Narrow: one a row, never wider than the place.
        var narrow = QuestAnswers.Lay(graph, 300, 56);
        Assert.Equal(1, narrow.PerRow);
        Assert.Equal(246, narrow.TileWidth);
        Assert.True(narrow.Width <= 300);
    }

    [Fact]
    public void A_line_past_a_step_runs_in_a_gap_between_columns_never_behind_a_tile()
    {
        // Goal needs First and Third; Third needs Second, Second needs First: First's line to the goal passes steps 1 and 2.
        var data = Data(
            Quest("s3", "Goal", needs: [Need("s0"), Need("s2")]),
            Quest("s2", "Third", needs: Need("s1")), Quest("s1", "Second", needs: Need("s0")), Quest("s0", "First"));
        var layout = QuestAnswers.Lay(QuestAnswers.Build(data, States(), QuestAsk.Needs("s3"))!.Graph, 774, 56);

        // Lines between neighbouring steps bend halfway as before.
        Assert.Null(layout.Lines.Single(l => l.From == "s0" && l.To == "s1").Via);
        // The long one turns under its tile into the gap at the tiles' left, 9 DIP in, clear of every tile, and back above
        // the goal.
        var past = layout.Lines.Single(l => l.From == "s0" && l.To == "s3");
        Assert.Equal(QuestAnswers.InsetLeft / 2, past.Via);
        Assert.All(layout.Tiles, t => Assert.False(t.X < past.Via && past.Via < t.X + layout.TileWidth));
    }
    [Fact]
    public void A_route_the_log_has_closed_is_no_unmet_need_of_the_join()
    {
        var answer = QuestAnswers.Build(Fork(), States(State("c1", QuestState.Failed)), QuestAsk.Needs("c5"))!;

        Assert.Equal("answer:now: c3 | answer:goal: c5", Groups(answer));
        // Left Far, on the closed route, is no longer named on the join's row.
        Assert.Equal("Needs Right Path done", RowOf(answer, "c5").Gates);
    }

    [Fact]
    public void A_quest_a_later_one_shows_done_counts_as_done_labelled_so()
    {
        var data = Data(Quest("e1", "Old Road"), Quest("e2", "New Road", needs: Need("e1")), Quest("e3", "Side Lane", needs: Need("e1")),
            Quest("f1", "Watch Post"), Quest("f2", "Relief", needs: Need("f1", "active")));
        // The log shows Old Road active though New Road, which needs it completed, is done; Watch Post active, Relief
        // done, which needs it only active.
        var states = States(State("e1", QuestState.Active), State("e2", QuestState.Completed), State("f1", QuestState.Active), State("f2", QuestState.Completed));

        var answer = QuestAnswers.Build(data, states, QuestAsk.Opens("e1"), laterShown: true)!;
        Assert.Equal("Done (a later quest shows it)", answer.Graph.Tiles.Single(t => t.QuestId == "e1").State);
        // Side Lane's need is met: it could start.
        Assert.Equal("Could start", RowOf(answer, "e3").Gates);
        Assert.Equal(["e1"], QuestList.DoneByLater(data, states));

        // The trader's head counts it done; Watch Post, needed only active, stays active.
        var list = QuestList.Build(data, null, states, QuestFilter.None);
        Assert.Equal("Ferry · 3 of 5 done", list.Groups.Single(g => g.Id == "trader:t-ferry").Head);
    }
}
