using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The stable quest web (docs/QUESTVIEW.md §5): membership, downward steps, wrapped rows and selection.
// Every name is made up.
public class QuestWebTests
{
    private const string Bosun = "t-bosun";
    private static readonly DateTime Day = new(2026, 1, 1, 12, 0, 0);

    private static ApiTask Quest(string id, int level, params ApiTaskRequirement[] needs) =>
        new(id, "Quest " + id, null, Bosun, null, level, false, false, null, null, null, false, needs.ToList(), [], null);

    private static ApiTaskRequirement Needs(string id, params string[] statuses) => new(id, statuses.Length == 0 ? ["complete"] : statuses.ToList());

    // A line a → b → c → d → e → f → g → h, e also needing c directly; e is the usual centre.
    private static GameData Data(params ApiTask[] more) => new()
    {
        Mode = GameMode.Pve,
        Language = "en",
        Maps = new Dictionary<string, ApiMap>(),
        Tasks = new[]
        {
            Quest("a", 1),
            Quest("b", 2, Needs("a")),
            Quest("c", 3, Needs("b")),
            Quest("d", 4, Needs("c")),
            Quest("e", 5, Needs("d"), Needs("c")),
            Quest("f", 6, Needs("e")),
            Quest("g", 7, Needs("f")),
            Quest("h", 8, Needs("g")),
        }.Concat(more).ToDictionary(t => t.Id),
        Traders = new Dictionary<string, ApiTrader> { [Bosun] = new(Bosun, "Bosun", null, null) },
        ItemNames = new Dictionary<string, string>(),
        MapDefinitions = [],
        CheckedAt = DateTimeOffset.Now,
    };

    private static readonly Dictionary<string, QuestStatus> NoStates = [];

    private static QuestWebGraph Web(GameData data, string chosen, IReadOnlyDictionary<string, QuestStatus>? states = null) =>
        QuestWeb.Build(data, states ?? NoStates, chosen)!;

    private static string Columns(QuestWebGraph web) =>
        string.Join(" | ", web.Columns.Select(c => $"{c.Depth}: {string.Join(" ", c.Tiles.Select(t => t.QuestId))}"));

    [Fact]
    public void Gathering_reaches_three_needs_back_and_two_opens_on_then_orders_every_need_above_its_needer()
    {
        // c is reached directly, a three needs back; the layout also respects the longer path through d.
        Assert.Equal("-4: a | -3: b | -2: c | -1: d | 0: e | 1: f | 2: g", Columns(Web(Data(), "e")));
        // d's line reaches a four steps back from e: it stops at three.
        Assert.Equal("-3: b | -2: c | -1: d | 0: e2", Columns(Web(Data(Quest("e2", 5, Needs("d"))), "e2")));
        Assert.Equal("-3: a | -2: b | -1: c | 0: d | 1: e | 2: f", Columns(Web(Data(), "d")));
    }

    [Fact]
    public void Empty_depths_have_no_column()
    {
        Assert.Equal("0: a | 1: b | 2: c", Columns(Web(Data(), "a")));
        Assert.Equal("-3: e | -2: f | -1: g | 0: h", Columns(Web(Data(), "h")));
    }

    [Fact]
    public void A_column_is_in_level_order_then_the_catalogues()
    {
        // Three quests that need a: levels 9, 2 and 2; the tie keeps the catalogue's order.
        var data = Data(Quest("x", 9, Needs("a")), Quest("y", 2, Needs("a")), Quest("z", 2, Needs("a")));
        Assert.Equal("b y z x", string.Join(" ", Web(data, "a").Columns.Single(c => c.Depth == 1).Tiles.Select(t => t.QuestId)));
    }

    [Fact]
    public void A_cycle_and_repeated_references_end_without_a_second_tile()
    {
        var data = Data(Quest("p", 3, Needs("q"), Needs("q")), Quest("q", 4, Needs("p")));
        var web = Web(data, "p");
        Assert.Equal(["p", "q"], web.Columns.SelectMany(c => c.Tiles).Select(t => t.QuestId).Order());
    }

    [Fact]
    public void A_missing_reference_is_a_named_need_without_a_tile_and_a_need_keeps_the_states_it_accepts()
    {
        var data = Data(Quest("m", 3, Needs("gone"), Needs("b", "active", "complete")));
        var web = Web(data, "m");
        Assert.Equal("-2: a | -1: b | 0: m", Columns(web));
        var needs = web.Columns.Single(c => c.Depth == 0).Tiles[0].Needs;
        Assert.Equal(["gone", "b"], needs.Select(n => n.QuestId));
        Assert.False(needs[0].Known);
        Assert.Equal("gone", needs[0].Text);
        Assert.Equal("Quest b: Started or Completed", needs[1].Text);
    }

    [Fact]
    public void Tiles_keep_the_states_the_logs_gave_and_name_what_they_need_and_lead_to()
    {
        var states = new Dictionary<string, QuestStatus>
        {
            ["d"] = new("d", QuestState.Active, ObservationSource.Log, Day),
            ["c"] = new("c", QuestState.Completed, null, null, "Quest d"),
        };
        var web = Web(Data(), "e", states);
        var tiles = web.Columns.SelectMany(c => c.Tiles).ToDictionary(t => t.QuestId);
        Assert.Equal(QuestMark.Active, tiles["d"].Row.Mark);
        Assert.Equal(QuestMark.Done, tiles["c"].Row.Mark);
        Assert.Equal(QuestMark.NotSeen, tiles["b"].Row.Mark);
        Assert.Equal(["d", "e"], tiles["c"].LeadsTo.Select(l => l.QuestId));
        Assert.Equal(["d", "c"], tiles["e"].Needs.Select(l => l.QuestId));
        // The web never writes a state.
        Assert.Equal(2, states.Count);
    }

    [Fact]
    public void No_web_for_a_quest_the_data_lacks() => Assert.Null(QuestWeb.Build(Data(), NoStates, "gone"));

    [Fact]
    public void Choosing_a_drawn_quest_keeps_membership_depths_and_positions_and_moves_its_paths()
    {
        var original = Web(Data(), "e");
        var chosen = QuestWeb.Select(original, Web(Data(), "c"));
        Assert.Equal("c", chosen.Chosen);
        Assert.Equal(Columns(original), Columns(chosen));
        var before = QuestWeb.Lay(original, 516, 150);
        var after = QuestWeb.Lay(chosen, 516, 150);
        Assert.Equal(before.Tiles.Select(t => (t.QuestId, t.X, t.Y)), after.Tiles.Select(t => (t.QuestId, t.X, t.Y)));
        Assert.Equal(before.Lines.Select(l => (l.From, l.To, l.X1, l.Y1, l.X2, l.Y2, l.Via)),
            after.Lines.Select(l => (l.From, l.To, l.X1, l.Y1, l.X2, l.Y2, l.Via)));
        // g stays even though a freshly gathered c web stops at e.
        Assert.Contains(after.Tiles, t => t.QuestId == "g");
    }

    [Fact]
    public void Choosing_outside_the_drawn_graph_replaces_it()
    {
        var original = Web(Data(), "a");
        var incoming = Web(Data(), "h");
        Assert.Same(incoming, QuestWeb.Select(original, incoming));
    }

    [Fact]
    public void Selecting_keeps_old_tiles_and_refreshes_the_states_available_in_the_incoming_graph()
    {
        var original = Web(Data(), "e");
        var states = new Dictionary<string, QuestStatus> { ["c"] = new("c", QuestState.Completed, null, null) };
        var chosen = QuestWeb.Select(original, Web(Data(), "c", states));
        Assert.Equal(QuestMark.Done, chosen.Columns.SelectMany(c => c.Tiles).Single(t => t.QuestId == "c").Row.Mark);
        Assert.Contains(chosen.Columns.SelectMany(c => c.Tiles), t => t.QuestId == "g");
    }

    [Fact]
    public void Retained_membership_refreshes_even_tiles_outside_the_new_choices_gathering_distance()
    {
        var original = Web(Data(), "e");
        var states = new Dictionary<string, QuestStatus> { ["g"] = new("g", QuestState.Completed, null, null) };
        var updated = QuestWeb.Build(Data(), states, "c", drawn: original)!;
        Assert.Equal(Columns(original), Columns(updated));
        Assert.Equal(QuestMark.Done, updated.Columns.SelectMany(c => c.Tiles).Single(t => t.QuestId == "g").Row.Mark);
    }

    [Fact]
    public void A_story_part_or_chapter_draws_all_parts_and_branches_without_trader_quests()
    {
        var parts = Enumerable.Range(1, 15).Select(i => "s" + i).ToList();
        var chapter = Quest("chapter", 0) with { Story = new ApiStory(null, parts) };
        var tasks = parts.Select((id, i) => Quest(id, 0, i == 0 ? [] : [Needs(parts[i - 1])])
            with { Story = new ApiStory("chapter", null) }).ToArray();
        // A second path off the first part, joining the tenth. It must remain visible from part 13 too.
        tasks[9] = tasks[9] with { TaskRequirements = [Needs("s9"), Needs("branch")] };
        parts.Add("branch");
        parts.Add("island");
        var data = Data([chapter, .. tasks,
            Quest("branch", 0, Needs("s1")) with { Story = new ApiStory("chapter", null) },
            Quest("island", 0) with { Story = new ApiStory("chapter", null) },
            Quest("trader", 1, Needs("s13"))]);
        Assert.True(QuestShown.HasLinks(data, "chapter"));
        Assert.True(QuestShown.HasLinks(data, "island"));
        var expected = parts.Append("chapter").Order().ToArray();
        foreach (var id in new[] { "chapter", "s10", "s13" })
        {
            var graph = Web(data, id);
            Assert.Equal(expected, graph.Columns.SelectMany(c => c.Tiles).Select(t => t.QuestId).Order());
            var layout = QuestWeb.Lay(graph, 400, 200);
            Assert.Equal(expected.Length, layout.Tiles.Count());
            Assert.Contains(layout.Lines, l => l.From == "branch" && l.To == "s10");
            Assert.All(layout.Lines, l => Assert.True(l.Y1 < l.Y2));
        }
        var ten = Web(data, "s10");
        var thirteen = QuestWeb.Select(ten, Web(data, "s13"));
        Assert.Equal(Columns(ten), Columns(thirteen));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(18)]
    [InlineData(53)]
    [InlineData(120)]
    [InlineData(400)]
    [InlineData(516)]
    [InlineData(775)]
    public void Every_tile_fits_the_width_and_all_needs_stand_above_their_needers(double width)
    {
        var graph = Web(Data(), "e");
        var layout = QuestWeb.Lay(graph, width, 150);
        Assert.Equal(graph.Columns.Sum(c => c.Tiles.Count), layout.Tiles.Count());
        Assert.Equal(width, layout.Width);
        Assert.All(layout.Tiles, t => { Assert.True(t.X >= 0); Assert.True(t.X + layout.TileWidth <= width); });
        Assert.All(layout.Columns, c => Assert.Equal(0, c.More));
        Assert.All(layout.Lines, l => Assert.True(l.Y1 < l.Y2));
        Assert.True(layout.Height > 150);
    }

    [Fact]
    public void Wide_steps_wrap_into_rows_without_hiding_tiles()
    {
        var data = Data(Enumerable.Range(1, 8).Select(i => Quest("k" + i, 10 + i, Needs("a"))).ToArray());
        var layout = QuestWeb.Lay(Web(data, "a"), 516, 200);
        var step = layout.Columns.Single(c => c.Depth == 1);
        Assert.Equal(9, step.Tiles.Count);
        Assert.Equal(0, step.More);
        Assert.Equal(step.Tiles[0].Y, step.Tiles[1].Y);
        Assert.True(step.Tiles[2].Y > step.Tiles[1].Y);
        Assert.Equal(56, layout.TileHeight);
        Assert.Equal(104, QuestWeb.Lay(Web(data, "a"), 516, 200, 104).TileHeight);
    }

    [Fact]
    public void Selection_lights_the_full_needs_and_opens_paths_and_dims_a_sibling_branch()
    {
        var data = Data(Quest("sibling", 2, Needs("a")));
        var graph = QuestWeb.Select(Web(data, "a"), Web(data, "c"));
        var lit = QuestWeb.Paths(graph);
        Assert.Contains("a", lit);
        Assert.Contains("b", lit);
        Assert.Contains("c", lit);
        Assert.DoesNotContain("sibling", lit);
        var layout = QuestWeb.Lay(graph, 516, 200);
        Assert.True(layout.Lines.Single(l => l.From == "a" && l.To == "b").Chosen);
        Assert.False(layout.Lines.Single(l => l.To == "sibling").Chosen);
    }

    [Fact]
    public void Lines_run_from_the_foot_centre_to_the_top_centre_and_route_past_intervening_tiles()
    {
        var layout = QuestWeb.Lay(Web(Data(), "e"), 516, 150);
        var tiles = layout.Tiles.ToDictionary(t => t.QuestId);
        Assert.All(layout.Lines, line =>
        {
            var from = tiles[line.From];
            var to = tiles[line.To];
            Assert.Equal((from.X + layout.TileWidth / 2, from.Y + layout.TileHeight, to.X + layout.TileWidth / 2, to.Y),
                (line.X1, line.Y1, line.X2, line.Y2));
        });
        Assert.NotNull(layout.Lines.Single(l => l.From == "c" && l.To == "e").Via);
        Assert.Equal(0, QuestWeb.Centre(layout, "e", 516, 150).X);
    }
}
