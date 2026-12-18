using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Shturmap.Cli.WikiMaps;

/// <summary>A marker of the wiki's interactive map that may be a control point: its category, normalised name, pixel on
/// the base (rows downwards) and the marker's id.</summary>
internal sealed record WikiControl(string Category, string Name, double Px, double Py, string Id);

/// <summary>A tarkov.dev position that may be a control point: one object, never averaged with its name twins.</summary>
internal sealed record GameControl(string Category, string Name, double X, double Z, double Y, string Id);

/// <summary>A wiki marker matched to a game position.</summary>
internal sealed record PanelPoint(string Category, string Name, double Px, double Py, string WikiId, double X, double Z, double Y, string GameId)
{
    public ControlPoint Control => new(Category, Name, Px, Py, X, Z);

    public static PanelPoint Join(WikiControl w, GameControl g) => new(w.Category, w.Name, w.Px, w.Py, w.Id, g.X, g.Z, g.Y, g.Id);
}

/// <summary>A panel's fit: the model, its transform and the leave-one-out errors in metres.</summary>
internal sealed record PanelFit(string Model, PlaneTransform Transform, IReadOnlyList<double> Loo)
{
    public double Median => MapCalibrator.Percentile(Loo, 50);
    public double P90 => MapCalibrator.Percentile(Loo, 90);
    public double Max => Loo.Max();
}

/// <summary>The height of a panel's controls where they lie within <see cref="MapPanels.HeightSpreadM"/>: an estimate
/// of the drawn objects' height, not proof of an objective's floor.</summary>
internal sealed record HeightBand(double Low, double High, double Median);

/// <summary>One drawing of a base calibrated on its own: the main map or a floor or building plan beside it. Skipped
/// says why a validated panel is still not used.</summary>
internal sealed record MapPanel(string Id, string Source, double[] Box, IReadOnlyList<PanelPoint> Points, PanelFit Fit, double YLow, double YHigh,
    HeightBand? Height, int? Floor)
{
    public string? Skipped { get; init; }
    public bool Used => Skipped is null;
}

/// <summary>An added control category on a map: how many of its controls the main panel matched, the original anchors'
/// leave-one-out median without and with them, and whether it is used.</summary>
internal sealed record CategoryCheck(string Category, int Controls, double? Without, double? With, bool Used);

/// <summary>A base's panels, the named controls no panel validated (their groups), and the added categories' checks.</summary>
internal sealed record PanelCalibration(double Width, double Height, IReadOnlyList<MapPanel> Panels,
    IReadOnlyList<IReadOnlyList<PanelPoint>> Unsupported, IReadOnlyList<CategoryCheck> Categories)
{
    public bool Used => Panels.Any(p => p.Used);
}

/// <summary>
/// The study's stage 3 (wiki-mapcrops stage3.py), ported as measured: control points of more categories (extracts,
/// transits, locks, containers, loose keys, player spawns, stationary weapons, switches) matched by category and name,
/// each object on its own; the base split into panels at empty margins, each fitted and validated on its own; marks
/// used only inside a validated panel's controls. An added category is used on a map only where it lowers the
/// leave-one-out median of the map's original controls (extracts, transits and locks, held fixed).
/// </summary>
internal static partial class MapPanels
{
    public const int MinControls = 4, MinSeedControls = 3, MaxPanels = 30, MaxPairHypotheses = 1500, MinHeightPoints = 4;

    /// <summary>A category match is kept within this distance of the first fit, mutual nearest, in one pass.</summary>
    public const double MatchGateM = 12.0;

    /// <summary>A panel's consensus keeps controls within this; seeds of a new panel within <see cref="SeedOutlierM"/>.</summary>
    public const double OutlierM = 15.0, SeedOutlierM = 3.0;

    /// <summary>Two controls closer than this (metres and pixels) do not seed a consensus.</summary>
    public const double MinBaselineM = 2.0;

    /// <summary>Every panel: rejected above these leave-one-out median and p90.</summary>
    public const double MaxLooMedianM = 15.0, MaxLooP90M = 25.0;

    /// <summary>A panel beside the main map: its leave-one-out median and p90 at most these.</summary>
    public const double MaxSecondaryLooMedianM = 5.0, MaxSecondaryLooP90M = 10.0;

    /// <summary>A panel beside the main map spans at most this share of either base dimension, and at most this share
    /// of its controls lie in the main panel's hull.</summary>
    public const double MaxPanelDimensionShare = 0.5, MaxMainOverlapShare = 0.5;

    /// <summary>The affine is chosen only when its median is at least this share lower than the similarity's and its
    /// p90 lower too.</summary>
    public const double AffineImprovement = 0.10;

    /// <summary>Panels are split at empty margins at least this share of the base dimension.</summary>
    public const double EmptyMarginShare = 0.025;

    /// <summary>Unsupported controls group by single link at this share of the base.</summary>
    public const double PanelLinkShare = 0.065;

    /// <summary>A panel's box is its controls' extent padded by this share of the base.</summary>
    public const double PanelPaddingShare = 0.012;

    /// <summary>A height band needs at least <see cref="MinHeightPoints"/> controls within this height range.</summary>
    public const double HeightSpreadM = 2.5;

    /// <summary>Game positions within this of a seed's height band are matched in its panel.</summary>
    public const double HeightToleranceM = 1.5;

    /// <summary>A mark is supported within this share of the base from a panel's control hull.</summary>
    public const double SupportMarginShare = 0.025;

    /// <summary>A mark nearer than this share of the base to unvalidated named controls (and nearer them than its
    /// panel's) is not supported.</summary>
    public const double UnsupportedMarginShare = 0.02;

    /// <summary>Two panels whose controls are within this share of the base of each other's distance to a mark must
    /// agree on its place within <see cref="MatchGateM"/>.</summary>
    public const double AmbiguousShare = 0.005;

    public const string Baseline = "baseline", SpatialNames = "spatial names";

    /// <summary>The original categories, always used; the others only where they validate.</summary>
    public static readonly IReadOnlySet<string> Original = new HashSet<string>(StringComparer.Ordinal) { "extract", "transit", "lock" };

    private static readonly IReadOnlySet<string> WikiContainers = new HashSet<string>(StringComparer.Ordinal)
    {
        "Cache", "Weapon Box", "Sports Bag", "Jacket", "Wooden Crate", "Supply Crate", "Computer", "Dead Body", "Dead Scav", "Drawer",
        "Toolbox", "Medcase", "Ammo Box", "Safe", "Cash Register", "Grenade Box", "Medbag", "Suitcase",
    };

    private static readonly Dictionary<string, string> Aliases = new(StringComparer.Ordinal)
    {
        ["sports bag"] = "duffle bag", ["pc"] = "pc block", ["computer"] = "pc block", ["ammo box"] = "wooden ammo box",
        ["barrel cache"] = "buried barrel cache", ["dead body"] = "dead scav", ["suitcase"] = "plastic suitcase",
        ["nsv utyos heavy machine gun"] = "nsv", ["ags 30 automatic grenade launcher"] = "ags",
    };

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotWord();

    [GeneratedRegex(@"\[\[([^\]|]+)")]
    private static partial Regex Link();

    [GeneratedRegex(@"\broom (\d)\d\d\b")]
    private static partial Regex Room();

    public static string Canonical(string? s) => NotWord().Replace((s ?? "").ToLowerInvariant(), " ").Trim();

    public static string ContainerName(string? s)
    {
        var text = Canonical(s);
        // tarkov.dev's names carry no weapon box sizes.
        if (text.StartsWith("weapon box", StringComparison.Ordinal))
            return "weapon box";
        if (text.StartsWith("safe", StringComparison.Ordinal))
            return "safe";
        return Aliases.GetValueOrDefault(text, text);
    }

    /// <summary>A base's controls on both sides and every marker's pixel: the interactive map's JSON, tarkov.dev's map
    /// record, its definitions (the maps data's lootContainers and stationaryWeapons), and the English names of
    /// extracts, transits (maps_en) and items (items_en).</summary>
    public static (List<WikiControl> Wiki, List<GameControl> Game, List<(double X, double Y)> Markers) Records(JsonNode interactive, JsonObject map,
        JsonNode? definitions, IReadOnlyDictionary<string, string> mapTexts, IReadOnlyDictionary<string, string> itemTexts)
    {
        var game = new List<GameControl>();
        void Add(string category, string name, JsonNode? position, string id)
        {
            if (position is JsonObject p && p["x"] is JsonValue x && p["z"] is JsonValue z)
                game.Add(new GameControl(category, name, MapCalibrator.Num(x), MapCalibrator.Num(z), p["y"] is JsonValue y ? MapCalibrator.Num(y) : double.NaN, id));
        }
        string Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
        JsonArray List(string field) => map[field] as JsonArray ?? [];
        foreach (var (e, i) in List("extracts").Select((e, i) => (e, i)))
            Add("extract", MapCalibrator.Norm(mapTexts.GetValueOrDefault(Str(e?["name"]), Str(e?["name"]))), e?["position"], $"extract:{i}");
        foreach (var (e, i) in List("transits").Select((e, i) => (e, i)))
            if (mapTexts.TryGetValue(Str(e?["description"]), out var text) && text.Length > 0)
                Add("transit", MapCalibrator.Norm(text), e?["position"], $"transit:{i}");
        foreach (var (e, i) in List("locks").Select((e, i) => (e, i)))
            if (itemTexts.TryGetValue(Str(e?["key"]) + " Name", out var name))
                Add("lock", Canonical(name), e?["position"], $"lock:{i}");
        foreach (var (e, i) in List("lootContainers").Select((e, i) => (e, i)))
            Add("container", ContainerName(Str(definitions?["lootContainers"]?[Str(e?["lootContainer"])]?["normalizedName"])), e?["position"], $"container:{i}");
        foreach (var (e, i) in List("stationaryWeapons").Select((e, i) => (e, i)))
            Add("weapon", Str(definitions?["stationaryWeapons"]?[Str(e?["stationaryWeapon"])]?["normalizedName"]).StartsWith("ags", StringComparison.Ordinal) ? "ags" : "nsv",
                e?["position"], $"weapon:{i}");
        foreach (var (e, i) in List("switches").Select((e, i) => (e, i)))
            Add("switch", "switch", e?["position"], $"switch:{i}");
        // Player spawns only: the generic bot areas are no single positions.
        foreach (var (e, i) in List("spawns").Select((e, i) => (e, i)))
            if ((e?["categories"] as JsonArray ?? []).Any(c => Str(c) == "player"))
                foreach (var side in (e?["sides"] as JsonArray ?? []).Select(Str).Where(s => s is "pmc" or "scav"))
                    Add("spawn", side, e?["position"], $"spawn:{i}");
        foreach (var (e, i) in List("lootLoose").Select((e, i) => (e, i)))
            foreach (var item in (e?["items"] as JsonArray ?? []).Select(Str))
                if (itemTexts.TryGetValue(item + " Name", out var name))
                    Add("key", Canonical(name), e?["position"], $"loose:{i}");
        game = game.DistinctBy(g => (g.Category, g.Name, g.X, g.Z, g.Y)).ToList();

        var height = MapCalibrator.Num(interactive["mapBounds"]![1]![1]);
        var categories = (interactive["categories"] as JsonArray ?? []).OfType<JsonObject>()
            .GroupBy(c => Str(c["id"])).ToDictionary(g => g.Key, g => Str(g.First()["name"]));
        var wiki = new List<WikiControl>();
        var markers = new List<(double, double)>();
        foreach (var (m, n) in (interactive["markers"] as JsonArray ?? []).OfType<JsonObject>().Select((m, n) => (m, n)))
        {
            if (m["position"] is not JsonArray { Count: 2 } position)
                continue;
            var (px, py) = (MapCalibrator.Num(position[0]), height - MapCalibrator.Num(position[1]));
            markers.Add((px, py));
            var category = categories.GetValueOrDefault(Str(m["categoryId"]), "");
            var title = Str(m["popup"]?["title"]);
            var links = Link().Matches(Str(m["popup"]?["description"])).Select(x => x.Groups[1].Value)
                .Where(x => !x.StartsWith("File:", StringComparison.Ordinal)).ToList();
            (string, string)? record =
                category == "Transit" || title.Trim().StartsWith("Transit to ", StringComparison.Ordinal) ? ("transit", MapCalibrator.Norm(title))
                : category is "PMC" or "Scav" && !title.Contains("spawn", StringComparison.OrdinalIgnoreCase) ? ("extract", MapCalibrator.Norm(title))
                : category.StartsWith("Locked", StringComparison.Ordinal) ? links.Count == 1 ? ("lock", Canonical(links[0])) : null
                : WikiContainers.Contains(category) ? ("container", ContainerName(title))
                : category == "Gun Emplacement" && (title.Contains("NSV", StringComparison.Ordinal) || title.Contains("AGS", StringComparison.Ordinal))
                    ? ("weapon", title.Contains("AGS", StringComparison.Ordinal) ? "ags" : "nsv")
                : category is "Lever" or "Button" or "Lever/Button" ? ("switch", "switch")
                : title is "PMC Spawn" or "Scav Spawn" ? ("spawn", title.Split(' ')[0].ToLowerInvariant())
                : category is "Key Spawn" or "Keycard Spawn" or "Key/Gas Torch/Handwheel" ? links.Count > 0 ? ("key", Canonical(links[0])) : null
                : null;
            if (record is { } r)
                wiki.Add(new WikiControl(r.Item1, r.Item2, px, py, m["id"] is JsonValue id ? Str(id) : $"marker:{n}"));
        }
        return (wiki, game, markers);
    }

    private static double Dist(double ax, double ay, double bx, double by) => Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));

    /// <summary>Category and name matches, mutual nearest under the first fit and within <see cref="MatchGateM"/>, in
    /// one pass (no rematching, so no drift).</summary>
    public static List<(int Wiki, int Game)> MutualNearest(IReadOnlyList<WikiControl> wiki, IReadOnlyList<GameControl> game, PlaneTransform fit)
    {
        var pairs = new List<(int, int)>();
        foreach (var key in wiki.Select(w => (w.Category, w.Name)).Distinct()
            .OrderBy(k => k.Category, StringComparer.Ordinal).ThenBy(k => k.Name, StringComparer.Ordinal))
        {
            var wi = Enumerable.Range(0, wiki.Count).Where(i => (wiki[i].Category, wiki[i].Name) == key).ToList();
            var gi = Enumerable.Range(0, game.Count).Where(i => (game[i].Category, game[i].Name) == key).ToList();
            if (gi.Count == 0)
                continue;
            var d = new double[wi.Count, gi.Count];
            for (var a = 0; a < wi.Count; a++)
            {
                var (x, z) = fit.Back(wiki[wi[a]].Px, wiki[wi[a]].Py);
                for (var b = 0; b < gi.Count; b++)
                    d[a, b] = Dist(x, z, game[gi[b]].X, game[gi[b]].Z);
            }
            for (var a = 0; a < wi.Count; a++)
            {
                var b = ArgMin(Enumerable.Range(0, gi.Count).Select(j => d[a, j]));
                if (d[a, b] <= MatchGateM && ArgMin(Enumerable.Range(0, wi.Count).Select(i => d[i, b])) == a)
                    pairs.Add((wi[a], gi[b]));
            }
        }
        return pairs;
    }

    private static int ArgMin(IEnumerable<double> values)
    {
        var (best, at, i) = (double.PositiveInfinity, 0, 0);
        foreach (var v in values)
        {
            if (v < best)
                (best, at) = (v, i);
            i++;
        }
        return at;
    }

    /// <summary>Recursive cuts at empty margins of at least <see cref="EmptyMarginShare"/> of the base on either axis,
    /// the widest first, each side keeping at least <see cref="MinSeedControls"/> points.</summary>
    public static List<List<int>> MarginGroups(IReadOnlyList<(double X, double Y)> points, double width, double height)
    {
        var groups = new List<List<int>>();
        if (points.Count == 0)
            return groups;
        double At(int i, int axis) => axis == 0 ? points[i].X / width : points[i].Y / height;
        var todo = new Stack<List<int>>();
        todo.Push([.. Enumerable.Range(0, points.Count)]);
        while (todo.Count > 0)
        {
            var ix = todo.Pop();
            (double Gap, List<int> A, List<int> B)? best = null;
            for (var axis = 0; axis < 2; axis++)
            {
                var order = ix.OrderBy(i => At(i, axis)).ToList();
                for (var k = MinSeedControls; k <= order.Count - MinSeedControls; k++)
                {
                    var gap = At(order[k], axis) - At(order[k - 1], axis);
                    if (gap >= EmptyMarginShare && (best is null || gap > best.Value.Gap))
                        best = (gap, order[..k], order[k..]);
                }
            }
            if (best is { } cut)
            {
                todo.Push(cut.A);
                todo.Push(cut.B);
            }
            else
                groups.Add([.. ix.Order()]);
        }
        return groups;
    }

    /// <summary>Single-link groups at <see cref="PanelLinkShare"/> of the base.</summary>
    public static List<List<int>> SpatialGroups(IReadOnlyList<(double X, double Y)> points, double width, double height)
    {
        var left = new SortedSet<int>(Enumerable.Range(0, points.Count));
        var groups = new List<List<int>>();
        while (left.Count > 0)
        {
            var todo = new Stack<int>([left.Min]);
            left.Remove(left.Min);
            var group = new List<int>();
            while (todo.Count > 0)
            {
                var i = todo.Pop();
                group.Add(i);
                foreach (var j in left.Where(j => Dist(points[i].X / width, points[i].Y / height, points[j].X / width, points[j].Y / height) <= PanelLinkShare).ToList())
                {
                    left.Remove(j);
                    todo.Push(j);
                }
            }
            groups.Add([.. group.Order()]);
        }
        return groups;
    }

    /// <summary>Deterministic two-point consensus: the similarities of each pair of controls, the largest set within
    /// <paramref name="threshold"/> with each marker and game object once, ties to the smaller median.</summary>
    public static List<int> Consensus(IReadOnlyList<PanelPoint> points, double threshold = OutlierM)
    {
        if (points.Count < MinSeedControls)
            return [];
        var pairs = new List<(int, int)>();
        for (var i = 0; i < points.Count; i++)
            for (var j = i + 1; j < points.Count; j++)
                if (Dist(points[i].X, points[i].Z, points[j].X, points[j].Z) >= MinBaselineM && Dist(points[i].Px, points[i].Py, points[j].Px, points[j].Py) >= MinBaselineM)
                    pairs.Add((i, j));
        if (pairs.Count > MaxPairHypotheses)
        {
            var step = (pairs.Count - 1) / (double)(MaxPairHypotheses - 1);
            pairs = [.. Enumerable.Range(0, MaxPairHypotheses).Select(k => pairs[k == MaxPairHypotheses - 1 ? pairs.Count - 1 : (int)(k * step)])];
        }
        var controls = points.Select(p => p.Control).ToList();
        List<int> best = [];
        var error = double.PositiveInfinity;
        // Two points fit either handedness exactly, so each pair is tried with both.
        foreach (var (i, j, flip) in pairs.SelectMany(p => new[] { (p.Item1, p.Item2, 1.0), (p.Item1, p.Item2, -1.0) }))
        {
            var t = MapCalibrator.FitSimilarity([controls[i], controls[j]], flip);
            if (Math.Abs(t.Det) < 1e-8)
                continue;
            var r = controls.Select(c => MapCalibrator.ResidualM(t, c)).ToList();
            var (seenWiki, seenGame, unique) = (new HashSet<string>(StringComparer.Ordinal), new HashSet<string>(StringComparer.Ordinal), new List<int>());
            foreach (var k in Enumerable.Range(0, r.Count).Where(k => r[k] <= threshold).OrderBy(k => r[k]))
                if (!seenWiki.Contains(points[k].WikiId) && !seenGame.Contains(points[k].GameId))
                {
                    seenWiki.Add(points[k].WikiId);
                    seenGame.Add(points[k].GameId);
                    unique.Add(k);
                }
            if (unique.Count > best.Count || unique.Count == best.Count && unique.Count > 0 && MapCalibrator.Percentile([.. unique.Select(k => r[k])], 50) < error)
                (best, error) = (unique, MapCalibrator.Percentile([.. unique.Select(k => r[k])], 50));
        }
        return [.. best.Order()];
    }

    /// <summary>Whether points span a plane (numpy's matrix rank of the centred points is 2).</summary>
    public static bool Spans(IReadOnlyList<(double A, double B)> points)
    {
        if (points.Count < 2)
            return false;
        var (ma, mb) = (points.Average(p => p.A), points.Average(p => p.B));
        double saa = 0, sab = 0, sbb = 0;
        foreach (var (a, b) in points)
        {
            saa += (a - ma) * (a - ma);
            sab += (a - ma) * (b - mb);
            sbb += (b - mb) * (b - mb);
        }
        var (half, root) = ((saa + sbb) / 2, Math.Sqrt((saa - sbb) * (saa - sbb) / 4 + sab * sab));
        var (high, low) = (Math.Sqrt(Math.Max(0, half + root)), Math.Sqrt(Math.Max(0, half - root)));
        return low > high * Math.Max(points.Count, 2) * 2.220446049250313e-16;
    }

    private static bool Spans(IReadOnlyList<PanelPoint> points) =>
        Spans(points.Select(p => (p.X, p.Z)).ToList()) && Spans(points.Select(p => (p.Px, p.Py)).ToList());

    private static PanelFit? RawFit(IReadOnlyList<PanelPoint> points, string model)
    {
        Func<IReadOnlyList<ControlPoint>, PlaneTransform> fitter = model == "affine" ? MapCalibrator.FitAffine : MapCalibrator.FitSimilarity;
        if (points.Count < MinControls || !Spans(points))
            return null;
        try
        {
            var controls = points.Select(p => p.Control).ToList();
            var loo = new List<double>();
            for (var i = 0; i < controls.Count; i++)
            {
                var others = points.Where((_, n) => n != i).ToList();
                if (!Spans(others.Select(p => (p.X, p.Z)).ToList()))
                    return null;
                loo.Add(MapCalibrator.ResidualM(fitter([.. others.Select(p => p.Control)]), controls[i]));
            }
            return loo.All(double.IsFinite) ? new PanelFit(model, fitter(controls), loo) : null;
        }
        catch (ArithmeticException)
        {
            return null;
        }
    }

    /// <summary>A panel's fit: the similarity, or the affine where it validates clearly better; null with fewer than
    /// <see cref="MinControls"/> non-collinear controls or above <see cref="MaxLooMedianM"/> / <see cref="MaxLooP90M"/>.</summary>
    public static PanelFit? FitPanel(IReadOnlyList<PanelPoint> points)
    {
        var similarity = RawFit(points, "similarity");
        var affine = RawFit(points, "affine");
        var best = similarity ?? affine;
        if (similarity is not null && affine is not null && affine.Median < similarity.Median * (1 - AffineImprovement) && affine.P90 < similarity.P90)
            best = affine;
        return best is null || best.Median > MaxLooMedianM || best.P90 > MaxLooP90M ? null : best;
    }

    private static PlaneTransform? SeedFit(IReadOnlyList<PanelPoint> points)
    {
        if (points.Count < MinSeedControls)
            return null;
        if (points.Count >= MinControls)
            return FitPanel(points)?.Transform;
        if (!Spans(points))
            return null;
        var t = MapCalibrator.FitSimilarity([.. points.Select(p => p.Control)]);
        return points.Max(p => MapCalibrator.ResidualM(t, p.Control)) > SeedOutlierM ? null : t;
    }

    /// <summary>The height band: the median height of at least <see cref="MinHeightPoints"/> controls within
    /// <see cref="HeightSpreadM"/> of each other; none otherwise.</summary>
    public static HeightBand? HeightRule(IReadOnlyList<double> heights)
    {
        var ys = heights.Where(double.IsFinite).ToList();
        if (ys.Count < MinHeightPoints || ys.Max() - ys.Min() > HeightSpreadM)
            return null;
        return new HeightBand(ys.Min(), ys.Max(), Math.Round(MapCalibrator.Percentile(ys, 50), 2));
    }

    /// <summary>A numbered floor, only from room evidence: the panel's lock keys name rooms of one floor ("room 2xx").</summary>
    public static int? FloorOf(IReadOnlyList<PanelPoint> points)
    {
        var floors = points.Where(p => p.Category == "lock").SelectMany(p => Room().Matches(p.Name)).Select(m => m.Groups[1].Value[0] - '0').Distinct().ToList();
        return floors.Count == 1 ? floors[0] : null;
    }

    private static double[] Bounds(IEnumerable<(double X, double Y)> points, double width, double height)
    {
        var list = points.ToList();
        var (padX, padY) = (width * PanelPaddingShare, height * PanelPaddingShare);
        return [Math.Max(0, list.Min(p => p.X) - padX), Math.Max(0, list.Min(p => p.Y) - padY),
            Math.Min(width, list.Max(p => p.X) + padX), Math.Min(height, list.Max(p => p.Y) + padY)];
    }

    private static bool InBox((double X, double Y) p, double[] box) => box[0] <= p.X && p.X <= box[2] && box[1] <= p.Y && p.Y <= box[3];

    /// <summary>Controls whose name names one game object of a category with names (not containers, spawns or
    /// switches): seeds of panels the first fit does not reach.</summary>
    private static List<PanelPoint> NameSeeds(IReadOnlyList<WikiControl> wiki, IReadOnlyList<GameControl> game)
    {
        var by = game.Where(g => g.Category is not ("container" or "spawn" or "switch")).ToLookup(g => (g.Category, g.Name));
        return [.. wiki.Where(w => by[(w.Category, w.Name)].Count() == 1).Select(w => PanelPoint.Join(w, by[(w.Category, w.Name)].First()))];
    }

    private sealed record Built(List<MapPanel> Panels, List<IReadOnlyList<PanelPoint>> Unsupported);

    private static Built Build(string map, IReadOnlyList<WikiControl> wiki, IReadOnlyList<GameControl> game, IReadOnlyList<(double X, double Y)> markers,
        double width, double height, PlaneTransform? baseline)
    {
        var panels = new List<MapPanel>();
        var used = new HashSet<string>(StringComparer.Ordinal);
        var seeds = NameSeeds(wiki, game);
        var pending = new Queue<(string Source, PlaneTransform Fit, double[]? Region, (double Low, double High)? Band)>();
        if (baseline is not null)
            pending.Enqueue((Baseline, baseline, null, null));
        var allGroups = MarginGroups(markers, width, height);
        var regions = allGroups.Select(ix => Bounds(ix.Select(i => markers[i]), width, height)).ToList();
        while (panels.Count < MaxPanels)
        {
            if (pending.TryDequeue(out var next))
            {
                var ws = wiki.Where(w => !used.Contains(w.Id) && (next.Region is null || InBox((w.Px, w.Py), next.Region))).ToList();
                var gs = game.Where(g => next.Band is not { } b || b.Low - HeightToleranceM <= g.Y && g.Y <= b.High + HeightToleranceM).ToList();
                var pts = MutualNearest(ws, gs, next.Fit).Select(p => PanelPoint.Join(ws[p.Wiki], gs[p.Game])).ToList();
                pts = [.. Consensus(pts).Select(i => pts[i])];
                var fit = FitPanel(pts);
                if (fit is not null && next.Source != Baseline && panels.Count > 0)
                {
                    var extent = Math.Max((pts.Max(p => p.Px) - pts.Min(p => p.Px)) / width, (pts.Max(p => p.Py) - pts.Min(p => p.Py)) / height);
                    var hull = MapCalibrator.Hull(panels[0].Points.Select(p => (p.Px, p.Py)));
                    if (extent > MaxPanelDimensionShare || fit.Median > MaxSecondaryLooMedianM || fit.P90 > MaxSecondaryLooP90M
                        || pts.Count(p => MapCalibrator.Inside((p.Px, p.Py), hull)) / (double)pts.Count > MaxMainOverlapShare)
                        fit = null;
                }
                if (fit is not null)
                {
                    var ys = pts.Select(p => p.Y).Where(double.IsFinite).ToList();
                    var band = HeightRule(ys);
                    panels.Add(new MapPanel($"{map}:{panels.Count}", next.Source, Bounds(pts.Select(p => (p.Px, p.Py)), width, height), pts, fit,
                        ys.Count > 0 ? ys.Min() : double.NaN, ys.Count > 0 ? ys.Max() : double.NaN, band, band is null ? null : FloorOf(pts)));
                    used.UnionWith(pts.Select(p => p.WikiId));
                    continue;
                }
            }
            var remaining = seeds.Where(p => !used.Contains(p.WikiId)).ToList();
            var groups = regions.Select(box => Enumerable.Range(0, remaining.Count).Where(i => InBox((remaining[i].Px, remaining[i].Py), box)).ToList()).ToList();
            // Controls of one region at different heights are different floor drawings.
            foreach (var ix in groups.ToList())
            {
                var bands = new List<List<int>> { new() };
                foreach (var i in ix.OrderBy(i => remaining[i].Y))
                {
                    if (bands[^1].Count > 0 && remaining[i].Y - remaining[bands[^1][0]].Y > HeightSpreadM)
                        bands.Add([]);
                    bands[^1].Add(i);
                }
                if (bands.Count > 1)
                {
                    groups.RemoveAt(groups.FindIndex(g => g.SequenceEqual(ix)));
                    groups.AddRange(bands);
                }
            }
            // Sparse drawings: height-coherent named controls cut at their own empty margins, in overlapping windows.
            var ordered = Enumerable.Range(0, remaining.Count).OrderBy(i => remaining[i].Y).ToList();
            var windows = ordered.Select(start => ordered.Where(i => remaining[start].Y <= remaining[i].Y && remaining[i].Y <= remaining[start].Y + HeightSpreadM).ToList())
                .DistinctBy(w => string.Join(",", w)).ToList();
            windows.Sort(Lexicographic);
            foreach (var w in windows.Where(w => w.Count >= MinSeedControls))
            {
                foreach (var sub in MarginGroups([.. w.Select(i => (remaining[i].Px, remaining[i].Py))], width, height))
                    groups.Add([.. sub.Select(i => w[i])]);
                if (w.Count >= MinControls)
                    groups.Add(w);
            }
            if (panels.Count == 0 && baseline is null)
                groups.Add([.. Enumerable.Range(0, remaining.Count)]);
            (List<PanelPoint> Keep, PlaneTransform Fit, double[] Region)? chosen = null;
            foreach (var ix in groups)
            {
                var pp = ix.Select(i => remaining[i]).ToList();
                var keep = Consensus(pp, SeedOutlierM).Select(i => pp[i]).ToList();
                if (SeedFit(keep) is not { } f)
                    continue;
                // A copy of a fitted panel (its remaining name twins) proposes nothing.
                if (panels.Any(panel => MapCalibrator.Percentile([.. keep.Select(p => MapCalibrator.ResidualM(panel.Fit.Transform, p.Control))], 50) <= MatchGateM))
                    continue;
                if (chosen is null || keep.Count > chosen.Value.Keep.Count)
                    chosen = (keep, f, Bounds(keep.Select(p => (p.Px, p.Py)), width, height));
            }
            if (chosen is not { } c)
                break;
            var (low, high) = (c.Keep.Min(p => p.Y), c.Keep.Max(p => p.Y));
            pending.Enqueue((SpatialNames, c.Fit, c.Region, high - low <= HeightSpreadM ? (low, high) : null));
            if (panels.Any(p => p.Source == SpatialNames && p.Box.SequenceEqual(c.Region)))
                break;
            // Seeds are used up whether their panel validates or not.
            var spent = c.Keep.Select(p => p.WikiId).ToHashSet(StringComparer.Ordinal);
            seeds = [.. seeds.Where(p => !spent.Contains(p.WikiId))];
        }
        var left = NameSeeds(wiki, game).Where(p => !used.Contains(p.WikiId)).ToList();
        var unsupported = SpatialGroups([.. left.Select(p => (p.Px, p.Py))], width, height)
            .Select(ix => (IReadOnlyList<PanelPoint>)ix.Select(i => left[i]).ToList()).ToList();
        return new Built(panels, unsupported);
    }

    private static int Lexicographic(List<int> a, List<int> b)
    {
        for (var i = 0; i < Math.Min(a.Count, b.Count); i++)
            if (a[i] != b[i])
                return a[i].CompareTo(b[i]);
        return a.Count.CompareTo(b.Count);
    }

    /// <summary>The original anchors' leave-one-out errors with fixed added controls, under the main panel's model;
    /// null with fewer than <see cref="MinControls"/> anchors. Conditional on the first matching, not an independent
    /// accuracy estimate.</summary>
    public static double? AnchorLoo(IReadOnlyList<ControlPoint> anchors, IReadOnlyList<ControlPoint> added, string model)
    {
        if (anchors.Count < MinControls)
            return null;
        Func<IReadOnlyList<ControlPoint>, PlaneTransform> fitter = model == "affine" ? MapCalibrator.FitAffine : MapCalibrator.FitSimilarity;
        try
        {
            var errors = anchors.Select((held, i) => MapCalibrator.ResidualM(fitter([.. anchors.Where((_, n) => n != i), .. added]), held)).ToList();
            return errors.All(double.IsFinite) ? MapCalibrator.Percentile(errors, 50) : null;
        }
        catch (ArithmeticException)
        {
            return null;
        }
    }

    /// <summary>A base's panels: built once with every category, each added category checked against the original
    /// anchors (the first fit's points within its outlier distance), then built again with the original categories and
    /// those that lowered the anchors' median. The main panel keeps the first fit's rules of use (flat art, at least
    /// <see cref="MapCalibrator.MinPoints"/> points, a median of at most <see cref="MapCalibrator.MaxLooMedianM"/>).</summary>
    public static PanelCalibration Calibrate(string map, string title, IReadOnlyList<WikiControl> wiki, IReadOnlyList<GameControl> game,
        IReadOnlyList<(double X, double Y)> markers, double width, double height, PlaneTransform? baseline, IReadOnlyList<ControlPoint> original)
    {
        var first = Build(map, wiki, game, markers, width, height, baseline);
        var checks = new List<CategoryCheck>();
        if (first.Panels.Count > 0)
        {
            var main = first.Panels[0];
            var anchors = baseline is null ? [] : original.Where(p => MapCalibrator.ResidualM(baseline, p) <= MapCalibrator.OutlierM).ToList();
            var without = AnchorLoo(anchors, [], main.Fit.Model);
            foreach (var category in first.Panels.SelectMany(p => p.Points).Select(p => p.Category).Distinct().Where(c => !Original.Contains(c)).Order(StringComparer.Ordinal))
            {
                var added = main.Points.Where(p => p.Category == category).Select(p => p.Control).ToList();
                var with = added.Count > 0 ? AnchorLoo(anchors, added, main.Fit.Model) : null;
                checks.Add(new CategoryCheck(category, added.Count, Round(without), Round(with), with is { } w && without is { } wo && added.Count > 0 && w < wo));
            }
        }
        var enabled = checks.Where(c => c.Used).Select(c => c.Category).Concat(Original).ToHashSet(StringComparer.Ordinal);
        var built = Build(map, [.. wiki.Where(w => enabled.Contains(w.Category))], [.. game.Where(g => enabled.Contains(g.Category))], markers, width, height, baseline);
        var panels = built.Panels.Select((p, i) => p with
        {
            Skipped = p.Source == Baseline && MapCalibrator.NotFlatArt.Contains(title) ? MapCalibrator.NotFlatArtReason
                : i > 0 ? null
                : p.Points.Count < MapCalibrator.MinPoints ? $"{p.Points.Count} control points kept, fewer than {MapCalibrator.MinPoints}"
                : p.Fit.Median > MapCalibrator.MaxLooMedianM ? $"leave-one-out median {p.Fit.Median:0.0} m above {MapCalibrator.MaxLooMedianM:0} m" : null,
        }).ToList();
        return new PanelCalibration(width, height, panels, built.Unsupported, checks);
    }

    private static double? Round(double? v) => v is { } d ? Math.Round(d, 2) : null;

    /// <summary>The panel a mark at a base pixel belongs to: within <see cref="SupportMarginShare"/> of its control
    /// hull, nearest controls first; or why it is unsupported.</summary>
    public static (MapPanel? Panel, string? Reason) Assign(double px, double py, PanelCalibration c)
    {
        var (u, v) = (px / c.Width, py / c.Height);
        var candidates = new List<(double Nearest, MapPanel Panel)>();
        foreach (var panel in c.Panels)
        {
            var pts = panel.Points.Select(p => (p.Px / c.Width, p.Py / c.Height)).ToList();
            if (MapCalibrator.Distance((u, v), MapCalibrator.Hull(pts)) <= SupportMarginShare)
                candidates.Add((pts.Min(p => Dist(u, v, p.Item1, p.Item2)), panel));
        }
        if (candidates.Count == 0)
            return (null, "outside validated control support");
        candidates = [.. candidates.OrderBy(x => x.Nearest)];
        var (d, chosen) = candidates[0];
        foreach (var group in c.Unsupported)
        {
            var nearest = group.Min(p => Dist(u, v, p.Px / c.Width, p.Py / c.Height));
            if (nearest < UnsupportedMarginShare && nearest < d)
                return (null, "near unvalidated named controls");
        }
        if (candidates.Count > 1 && candidates[1].Nearest - d < AmbiguousShare)
        {
            var (ax, az) = chosen.Fit.Transform.Back(px, py);
            var (bx, bz) = candidates[1].Panel.Fit.Transform.Back(px, py);
            if (Dist(ax, az, bx, bz) > MatchGateM)
                return (null, "overlapping panels disagree");
        }
        return (chosen, null);
    }
}
