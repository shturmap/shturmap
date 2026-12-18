using System.Text.Json.Nodes;
using Shturmap.Cli.WikiMaps;

namespace Shturmap.Data.Tests;

// The check run's panels of a wiki map base (tools\Shturmap.Cli\WikiMaps\MapPanels.cs) on made-up markers and
// positions: a main map drawn at 2 px a metre and plans drawn beside it. No wiki page or picture is used.
public sealed class WikiPanelsTests
{
    private const double Width = 3200, Height = 2000;

    private static (double, double) MainPx(double x, double z) => (1000 + 2 * x, 1000 - 2 * z);

    private static readonly (string Name, double X, double Z, double Y)[] Exits =
    [
        ("gate a", -300, 200, -10), ("gate b", 300, 180, 20), ("gate c", -280, -190, 5), ("gate d", 260, -210, -4), ("gate e", 0, 150, 12),
        ("gate f", 40, -120, 0), ("gate g", -150, 30, 8), ("gate h", 150, -40, 15),
    ];

    // A building's floor plan drawn at 10 px a metre beside the main map, its five rooms' locks at one height.
    private static readonly (string Name, double X, double Z, double Y)[] Rooms =
    [
        ("dorm room 201 key", 100, 40, 3.0), ("dorm room 202 key", 112, 41, 3.2), ("dorm room 203 key", 101, 52, 3.4),
        ("dorm room 204 key", 111, 51, 3.1), ("dorm room 205 key", 106, 46, 3.6),
    ];

    private static (double, double) InsetPx(double x, double z) => (2400 + 10 * (x - 100), 1600 - 10 * (z - 40));

    private sealed record World(List<WikiControl> Wiki, List<GameControl> Game, List<ControlPoint> Original)
    {
        public List<(double X, double Y)> Markers => [.. Wiki.Select(w => (w.Px, w.Py))];

        public PlaneTransform Baseline => MapCalibrator.Calibrate("map-test", "Testmap", Original).Transform!;

        public PanelCalibration Calibrate(string title = "Testmap") =>
            MapPanels.Calibrate("map-test", title, Wiki, Game, Markers, Width, Height, Baseline, Original);

        public void Add(string category, string name, (double Px, double Py) px, double x, double z, double y)
        {
            Wiki.Add(new WikiControl(category, name, px.Px, px.Py, $"w{Wiki.Count}"));
            Game.Add(new GameControl(category, name, x, z, y, $"g{Game.Count}"));
        }
    }

    private static World MainMap()
    {
        var world = new World([], [], []);
        foreach (var (name, x, z, y) in Exits)
        {
            world.Add("extract", name, MainPx(x, z), x, z, y);
            world.Original.Add(new ControlPoint("extract", name, MainPx(x, z).Item1, MainPx(x, z).Item2, x, z));
        }
        return world;
    }

    [Fact]
    public void A_plan_drawn_beside_the_main_map_is_its_own_panel_with_a_height_band_and_its_rooms_floor()
    {
        var world = MainMap();
        foreach (var (name, x, z, y) in Rooms)
            world.Add("lock", name, InsetPx(x, z), x, z, y);
        var groups = MapPanels.MarginGroups(world.Markers, Width, Height);
        // The plan is one group; the sparse main map may split further, but never with the plan.
        Assert.Equal([.. Enumerable.Range(Exits.Length, Rooms.Length)], groups.Single(g => g.Contains(Exits.Length)));
        Assert.All(groups.Where(g => !g.Contains(Exits.Length)), g => Assert.All(g, i => Assert.True(i < Exits.Length)));

        var c = world.Calibrate();
        Assert.Equal(2, c.Panels.Count);
        var (main, plan) = (c.Panels[0], c.Panels[1]);
        Assert.Equal((MapPanels.Baseline, Exits.Length, true), (main.Source, main.Points.Count, main.Used));
        Assert.Null(main.Height);
        Assert.Equal((MapPanels.SpatialNames, Rooms.Length, "similarity", true), (plan.Source, plan.Points.Count, plan.Fit.Model, plan.Used));
        Assert.InRange(plan.Fit.Max, 0, 1e-6);
        Assert.Equal(3.2, plan.Height!.Median);
        Assert.Equal(2, plan.Floor);

        var (px, py) = InsetPx(107, 44);
        var (panel, reason) = MapPanels.Assign(px, py, c);
        Assert.Null(reason);
        Assert.Same(plan, panel);
        var (gx, gz) = panel!.Fit.Transform.Back(px, py);
        Assert.InRange(Math.Abs(gx - 107) + Math.Abs(gz - 44), 0, 1e-6);
        Assert.Same(main, MapPanels.Assign(MainPx(10, 10).Item1, MainPx(10, 10).Item2, c).Panel);

        // A mark in empty base, near neither panel's controls, is unsupported.
        Assert.Equal((null, "outside validated control support"), MapPanels.Assign(2900, 200, c));

        // A base whose main drawing is a render: its main panel is not used, the plan beside it is.
        var render = world.Calibrate("Interchange");
        Assert.Equal(MapCalibrator.NotFlatArtReason, render.Panels[0].Skipped);
        Assert.True(render.Panels[1].Used);
        Assert.True(render.Used);
    }

    [Fact]
    public void A_panel_fit_recovers_its_drawing_and_too_large_errors_or_collinear_controls_do_not_validate()
    {
        static PanelPoint Point(double x, double z, double px, double py) => new("lock", $"{x},{z}", px, py, $"w{x},{z}", x, z, 3, $"g{x},{z}");
        var exact = new[] { (0.0, 0.0), (10, 0), (0, 10), (10, 10), (5, 3) }.Select(p => Point(p.Item1, p.Item2, 2 * p.Item1 + 600, -2 * p.Item2 + 800)).ToList();
        var fit = MapPanels.FitPanel(exact)!;
        Assert.InRange(fit.Max, 0, 1e-8);
        var (x, z) = fit.Transform.Back(610, 790);
        Assert.InRange(Math.Abs(x - 5) + Math.Abs(z - 5), 0, 1e-8);

        // 20 m of noise on a drawing 40 m wide: above the 15 m median limit.
        var noisy = new[] { (0.0, 0.0, 20.0), (40, 0, -20), (0, 40, -20), (40, 40, 20), (20, 10, 20), (10, 30, -20) }
            .Select(p => Point(p.Item1, p.Item2, 2 * (p.Item1 + p.Item3) + 600, -2 * p.Item2 + 800)).ToList();
        Assert.Null(MapPanels.FitPanel(noisy));
        Assert.Null(MapPanels.FitPanel([.. Enumerable.Range(0, 5).Select(i => Point(i, 0, i, 0))]));
        Assert.Null(MapPanels.FitPanel(exact.Take(3).ToList()));
    }

    [Fact]
    public void A_plan_inside_the_main_drawing_does_not_validate_and_a_mark_near_its_controls_is_dropped()
    {
        var world = MainMap();
        // Five rooms drawn at 10 px a metre over the main map's own art: their controls lie inside the main panel.
        foreach (var (i, (x, z)) in new[] { (-200.0, -150.0), (-190, -149), (-199, -140), (-191, -141), (-195, -145) }.Select((p, i) => (i, p)))
            world.Add("lock", $"office {i + 1} key", (800 + 10 * (x + 200), 900 - 10 * (z + 150)), x, z, 5 + 0.1 * i);
        var c = world.Calibrate();
        Assert.Single(c.Panels);
        Assert.Equal(5, Assert.Single(c.Unsupported).Count);
        Assert.Equal((null, "near unvalidated named controls"), MapPanels.Assign(845, 855, c));
        // The main map away from them is still supported.
        Assert.Null(MapPanels.Assign(MainPx(100, -100).Item1, MainPx(100, -100).Item2, c).Reason);
    }

    [Fact]
    public void Matches_are_one_to_one_mutual_nearest_within_the_gate_and_never_across_categories_or_names()
    {
        var identity = new PlaneTransform(1, 0, 0, 1, 0, 0);
        var wiki = new[] { (0.0, 0.0), (1, 0), (100, 0) }.Select((p, i) => new WikiControl("container", "safe", p.Item1, p.Item2, $"w{i}")).ToList();
        var game = new[] { (0.0, 0.0), (200, 0) }.Select((p, i) => new GameControl("container", "safe", p.Item1, p.Item2, 0, $"g{i}")).ToList();
        Assert.Equal([(0, 0)], MapPanels.MutualNearest(wiki, game, identity));
        // 11 m off is matched, 13 m off is not.
        Assert.Single(MapPanels.MutualNearest([new WikiControl("lock", "a", 11, 0, "w")], [new GameControl("lock", "a", 0, 0, 0, "g")], identity));
        Assert.Empty(MapPanels.MutualNearest([new WikiControl("lock", "a", 13, 0, "w")], [new GameControl("lock", "a", 0, 0, 0, "g")], identity));
        Assert.Empty(MapPanels.MutualNearest([new WikiControl("container", "safe", 0, 0, "w")],
            [new GameControl("key", "safe", 0, 0, 0, "g1"), new GameControl("container", "jacket", 0, 0, 0, "g2")], identity));
    }

    [Fact]
    public void The_height_band_needs_four_controls_within_its_spread()
    {
        Assert.Null(MapPanels.HeightRule([0, 0, 0, 12]));
        Assert.Null(MapPanels.HeightRule([3, 3.2, 3.1]));
        Assert.Equal(new HeightBand(3, 3.2, 3.05), MapPanels.HeightRule([3, 3.2, 3.1, 3]));
        Assert.Equal(new HeightBand(0, 2.5, 1.25), MapPanels.HeightRule([0, 2.5, 1, 1.5]));
        Assert.Equal(1, MapPanels.FloorOf([new PanelPoint("lock", "dorm room 104 key", 0, 0, "w", 0, 0, 0, "g")]));
        Assert.Null(MapPanels.FloorOf([new PanelPoint("lock", "dorm room 104 key", 0, 0, "w", 0, 0, 0, "g"),
            new PanelPoint("lock", "dorm room 214 key", 0, 0, "w2", 0, 0, 0, "g2")]));
    }

    // ---- categories: the interactive map's JSON and tarkov.dev's map record ----

    private static readonly (double X, double Z)[] Noise = [(3, 0), (0, 3), (-3, 0), (0, -3), (2.1, 2.1), (-2.1, 2.1), (2.1, -2.1), (-2.1, -2.1)];

    [Fact]
    public void An_added_category_is_used_only_where_it_lowers_the_original_controls_leave_one_out_median()
    {
        (double, double)[] exits = [(-320, 200), (320, 200), (-320, -200), (320, -200), (0, 220), (0, -220), (-340, 0), (340, 0)];
        var bags = (from x in new[] { -250.0, -150, -50, 50, 150, 250 } from z in new[] { -150.0, 0, 150 } select (x, z)).ToList();
        var spawns = (from x in new[] { -200.0, -100, 0, 100, 200 } from z in new[] { -75.0, 75 } select (x, z)).ToList();
        var markers = new JsonArray();
        void Marker(string category, string title, (double Px, double Py) px, string? description = null) => markers.Add(new JsonObject
        {
            ["id"] = $"{markers.Count}", ["categoryId"] = category, ["position"] = new JsonArray(px.Px, Height - px.Py),
            ["popup"] = new JsonObject { ["title"] = title, ["description"] = description ?? "" },
        });
        foreach (var (i, (x, z)) in exits.Select((e, i) => (i, e)))
            Marker("1", $"Gate {i}", MainPx(x + Noise[i].X, z + Noise[i].Z));
        foreach (var (x, z) in bags)
            Marker("20", "Sports Bag", MainPx(x, z));
        // The wiki draws the spawns 8 m east of the game's.
        foreach (var (x, z) in spawns)
            Marker("4", "PMC Spawn", MainPx(x + 8, z));
        var interactive = new JsonObject
        {
            ["mapBounds"] = new JsonArray(new JsonArray(0, 0), new JsonArray(Width, Height)),
            ["categories"] = new JsonArray(new JsonObject { ["id"] = "1", ["name"] = "PMC" }, new JsonObject { ["id"] = "4", ["name"] = "PMC" },
                new JsonObject { ["id"] = "20", ["name"] = "Sports Bag" }),
            ["markers"] = markers,
        };
        static JsonObject Position(double x, double z) => new() { ["x"] = x, ["y"] = 0, ["z"] = z };
        var map = new JsonObject
        {
            ["extracts"] = new JsonArray([.. exits.Select((e, i) => (JsonNode)new JsonObject { ["name"] = $"Gate {i}", ["position"] = Position(e.Item1, e.Item2) })]),
            ["lootContainers"] = new JsonArray([.. bags.Select(b => (JsonNode)new JsonObject { ["lootContainer"] = "bag-test", ["position"] = Position(b.x, b.z) })]),
            ["spawns"] = new JsonArray([.. spawns.Select(s => (JsonNode)new JsonObject
            {
                ["position"] = Position(s.x, s.z), ["sides"] = new JsonArray("pmc"), ["categories"] = new JsonArray("player"),
            })]),
        };
        var definitions = JsonNode.Parse("""{"lootContainers":{"bag-test":{"normalizedName":"duffle-bag"}},"stationaryWeapons":{}}""");
        var (wiki, game, all) = MapPanels.Records(interactive, map, definitions, new Dictionary<string, string>(), new Dictionary<string, string>());
        Assert.Equal(bags.Count, wiki.Count(w => w is { Category: "container", Name: "duffle bag" }));
        Assert.Equal(bags.Count, game.Count(g => g is { Category: "container", Name: "duffle bag" }));
        Assert.Equal(spawns.Count, wiki.Count(w => w is { Category: "spawn", Name: "pmc" }));
        Assert.Equal(exits.Length, wiki.Count(w => w.Category == "extract"));

        var original = MapCalibrator.Points(interactive, map, new Dictionary<string, string>(), new Dictionary<string, string>());
        Assert.Equal(exits.Length, original.Count);
        var baseline = MapCalibrator.Calibrate("map-test", "Testmap", original).Transform;
        var c = MapPanels.Calibrate("map-test", "Testmap", wiki, game, all, Width, Height, baseline, original);
        var container = Assert.Single(c.Categories, k => k.Category == "container");
        var spawn = Assert.Single(c.Categories, k => k.Category == "spawn");
        Assert.Equal((bags.Count, true), (container.Controls, container.Used));
        Assert.True(container.With < container.Without, $"{container.With} {container.Without}");
        Assert.Equal((spawns.Count, false), (spawn.Controls, spawn.Used));
        Assert.True(spawn.With > spawn.Without, $"{spawn.With} {spawn.Without}");
        var main = c.Panels[0];
        Assert.Equal(bags.Count, main.Points.Count(p => p.Category == "container"));
        Assert.DoesNotContain(main.Points, p => p.Category == "spawn");
    }
}
