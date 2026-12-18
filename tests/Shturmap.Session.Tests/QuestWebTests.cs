using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session.Tests;

// The web around one quest (docs/QUESTVIEW.md §5): which quests stand in which column, what fits a viewport, the
// columns' and tiles' sizes, the capacity and its "+ n more", the lines and where the viewport scrolls. Every name is
// made up.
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
    public void Each_quest_stands_once_at_its_shortest_distance_up_to_three_back_and_two_on()
    {
        // c is needed by e directly and through d: it stands at −1, not −2, and a at −3; h is three steps on.
        Assert.Equal("-3: a | -2: b | -1: c d | 0: e | 1: f | 2: g", Columns(Web(Data(), "e")));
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
        Assert.Equal("-1: q | 0: p", Columns(web));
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

    [Theory]
    // Budget ⌊(width − 20) / 200⌋, at least three where three fit at 150 DIP, else as many as fit at 150 (owner,
    // 2026-12-18); the farther end goes first, the left at an equal distance.
    [InlineData(640, "-1 0 1")]
    [InlineData(1020, "-2 -1 0 1 2")]
    [InlineData(1220, "-3 -2 -1 0 1 2")]
    [InlineData(470, "-1 0 1")]
    [InlineData(469, "0 1")]
    [InlineData(300, "0")]
    public void Only_the_columns_that_fit_stand_the_farthest_going_first(double width, string kept)
    {
        var web = Web(Data(), "d");
        Assert.Equal(kept, string.Join(" ", QuestWeb.Kept(web, width).Select(c => c.Depth)));
    }

    [Fact]
    public void With_one_end_dropping_takes_the_far_side()
    {
        // h has three columns back and none on: the farthest go first.
        Assert.Equal("-2 -1 0", string.Join(" ", QuestWeb.Kept(Web(Data(), "h"), 500).Select(c => c.Depth)));
    }

    [Fact]
    public void Columns_are_clamped_between_150_and_240_and_centred_tiles_30_narrower_and_never_wider_than_the_place()
    {
        var web = Web(Data(), "e");
        var wide = QuestWeb.Lay(web, 775, 700);
        // ⌊755 / 200⌋ = 3 columns, each min(240, 251.7); centred: (775 − 720) / 2.
        Assert.Equal(["-1", "0", "1"], wide.Columns.Select(c => c.Depth.ToString()));
        Assert.Equal(240, wide.ColumnWidth);
        Assert.Equal(210, wide.TileWidth);
        Assert.Equal(27.5, wide.Columns[0].X);
        Assert.Equal(27.5 + 15, wide.Columns[0].Tiles[0].X);
        Assert.Equal(775, wide.Width);

        // Too narrow for three at 200: three narrower columns, (516 − 20) / 3 each, and nothing scrolls sideways.
        var narrow = QuestWeb.Lay(web, 516, 300);
        Assert.Equal(496.0 / 3, narrow.ColumnWidth);
        Assert.Equal(516, narrow.Width);
        Assert.Equal(10, narrow.Columns[0].X);
        Assert.Equal(3, narrow.Columns.Count);
    }

    [Fact]
    public void A_column_is_centred_in_height_its_top_at_least_32_down()
    {
        var web = Web(Data(), "e");
        var layout = QuestWeb.Lay(web, 775, 700);
        // Needs: two tiles, 56 + 8 + 56 = 120 high, centred in 700.
        var needs = layout.Columns.Single(c => c.Depth == -1);
        Assert.Equal(290, needs.Tiles[0].Y);
        Assert.Equal(354, needs.Tiles[1].Y);
        Assert.Equal(322, layout.Columns.Single(c => c.Depth == 0).Tiles[0].Y);
        Assert.Equal(700, layout.Height);

        // Low: the top stays 32 down and the content grows below.
        var low = QuestWeb.Lay(web, 775, 100);
        Assert.Equal(32, low.Columns.Single(c => c.Depth == -1).Tiles[0].Y);
        Assert.Equal(32 + 120 + QuestWeb.Foot, low.Height);
    }

    [Fact]
    public void A_column_over_its_capacity_shows_one_tile_less_and_a_summary_for_the_rest()
    {
        var data = Data(Enumerable.Range(1, 6).Select(i => Quest("k" + i, 10 + i, Needs("a"))).ToArray());
        var web = Web(data, "a");
        // max(3, ⌊(200 − 40) / 64⌋) = 3 slots: two tiles and "+ 5 more" (k2 … k6).
        Assert.Equal(3, QuestWeb.Capacity(200, 56));
        var column = QuestWeb.Lay(web, 775, 200).Columns.Single(c => c.Depth == 1);
        Assert.Equal(["b", "k1"], column.Tiles.Select(t => t.QuestId));
        Assert.Equal(5, column.More);
        Assert.Equal(column.Tiles[1].Y + 56 + 8, column.MoreY);

        // A taller viewport holds them all: ⌊(600 − 40) / 64⌋ = 8 slots.
        var tall = QuestWeb.Lay(web, 775, 600).Columns.Single(c => c.Depth == 1);
        Assert.Equal(7, tall.Tiles.Count);
        Assert.Equal(0, tall.More);
    }

    [Fact]
    public void Taller_tiles_take_fewer_slots()
    {
        Assert.Equal(8, QuestWeb.Capacity(600, 56));
        Assert.Equal(5, QuestWeb.Capacity(600, 104));
        // A tile is never less than 56 high.
        Assert.Equal(56, QuestWeb.Lay(Web(Data(), "e"), 775, 600, tileHeight: 40).TileHeight);
    }

    [Fact]
    public void Lines_run_between_tiles_shown_from_the_right_middle_to_the_left_middle()
    {
        var layout = QuestWeb.Lay(Web(Data(), "e"), 775, 700);
        Assert.Equal(["d>e", "c>e", "e>f"], layout.Lines.Select(l => $"{l.From}>{l.To}"));
        // c and d stand in one column: their line isn't drawn. b and g aren't shown: none to them.
        var cd = layout.Lines.Single(l => l.From == "c" && l.To == "e");
        var c = layout.Tiles.Single(t => t.QuestId == "c");
        var e = layout.Tiles.Single(t => t.QuestId == "e");
        Assert.Equal((c.X + 210, c.Y + 28, e.X, e.Y + 28), (cd.X1, cd.Y1, cd.X2, cd.Y2));
        Assert.True(cd.Chosen);
        var (c1, c2) = QuestWeb.Bends(cd);
        Assert.Equal((cd.X1 + cd.X2) / 2, c1);
        Assert.Equal(c1, c2);
    }

    [Fact]
    public void A_line_bends_at_least_12_out()
    {
        var (c1, c2) = QuestWeb.Bends(new QuestWebLine("a", "b", 100, 0, 110, 50, false));
        Assert.Equal(112, c1);
        Assert.Equal(98, c2);
    }

    [Fact]
    public void The_chosen_quest_is_never_scrolled_sideways()
    {
        var web = Web(Data(), "e");
        var layout = QuestWeb.Lay(web, 516, 150);
        var (x, y) = QuestWeb.Centre(layout, "e", 516, 150);
        Assert.Equal(0, x);
        Assert.Equal(0, y);

        // Wide enough: no scroll.
        Assert.Equal((0.0, 0.0), QuestWeb.Centre(QuestWeb.Lay(web, 775, 700), "e", 775, 700));
    }
}
