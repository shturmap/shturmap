using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Shturmap.Cli.WikiMaps;

/// <summary>A plane transform game (x, z) → base picture pixel, p = M·g + t, in the base's own pixels (its map bounds).</summary>
internal sealed record PlaneTransform(double A, double B, double C, double D, double Tx, double Ty)
{
    public (double X, double Y) Apply(double x, double z) => (A * x + B * z + Tx, C * x + D * z + Ty);

    /// <summary>The game position of a base pixel.</summary>
    public (double X, double Z) Back(double px, double py)
    {
        var det = A * D - B * C;
        var (u, v) = (px - Tx, py - Ty);
        return ((D * u - B * v) / det, (-C * u + A * v) / det);
    }

    public double Det => A * D - B * C;
}

/// <summary>A control point: a marker of the wiki's interactive map (pixel on its base) matched by name to a tarkov.dev
/// position (x, z).</summary>
internal sealed record ControlPoint(string Kind, string Name, double Px, double Py, double X, double Z);

/// <summary>A map's calibration: the model chosen, its transform, the points kept and found, the leave-one-out errors
/// in metres, and why the map is not used, if it is not.</summary>
internal sealed record MapCalibration(string Map, string Title, string? Model, PlaneTransform? Transform, int Found, int Kept,
    double? LooMedian, double? LooP90, double? LooMax, string? Skipped)
{
    public bool Used => Skipped is null;
}

/// <summary>
/// The wiki's interactive-map bases calibrated to game positions, as the study measured it
/// (wiki-mapcrops calibrate.py, stage 2): the bases' extract, transit and locked-door markers matched by name to
/// tarkov.dev's extracts, transits and locks; a similarity (reflection allowed) and an affine fit, each after rejecting
/// points further than <see cref="OutlierM"/> from a two-point similarity consensus; leave-one-out errors; the model
/// with the smaller median. This first fit starts the panels (<see cref="MapPanels"/>); its rules of use (at least
/// <see cref="MinPoints"/> points kept, a median of at most <see cref="MaxLooMedianM"/>, a base drawn as flat art) are
/// the main panel's.
/// </summary>
internal static partial class MapCalibrator
{
    /// <summary>A control point further than this from the fit is a name mismatch.</summary>
    public const double OutlierM = 25.0;

    /// <summary>Two points closer than this in the game do not seed the consensus.</summary>
    public const double SeedMinM = 50.0;

    /// <summary>Marker names whose markers spread wider than this on the base, or their positions wider than
    /// <see cref="GameSpreadM"/> in the game, are ambiguous and skipped.</summary>
    public const double WikiSpreadPx = 60.0, GameSpreadM = 15.0;

    /// <summary>A map is used only when its leave-one-out median is at most this (owner, 2026-12-18).</summary>
    public const double MaxLooMedianM = 12.0;

    /// <summary>A map is used only with this many control points kept after rejection.</summary>
    public const int MinPoints = 5;

    /// <summary>Wiki maps whose base's main drawing is not flat art (a 3D render): its main panel is out by the owner's
    /// rule of 2026-12-18 whatever the fit; plans drawn beside it are judged as panels of their own. Interchange's main
    /// drawing is its rendered exterior (study stage 2).</summary>
    public static readonly IReadOnlySet<string> NotFlatArt = new HashSet<string>(StringComparer.Ordinal) { "Interchange" };

    public const string NotFlatArtReason = "base is not flat art";

    [GeneratedRegex(@"\(.*?\)")]
    private static partial Regex Bracketed();

    [GeneratedRegex(@"[^a-z0-9]+")]
    private static partial Regex NotWord();

    [GeneratedRegex(@"\[\[([^\]|]+)")]
    private static partial Regex Link();

    public static string Norm(string? s) => NotWord().Replace(Bracketed().Replace(s ?? "", "").ToLowerInvariant(), " ").Trim();

    /// <summary>The control points of one map: the interactive map's JSON, tarkov.dev's map record (positions), and the
    /// English names of its extracts and transits (maps_en) and of the lock keys (items_en).</summary>
    public static List<ControlPoint> Points(JsonNode interactive, JsonObject map, IReadOnlyDictionary<string, string> mapTexts,
        IReadOnlyDictionary<string, string> itemTexts)
    {
        var height = Num(interactive["mapBounds"]![1]![1]);
        var categories = (interactive["categories"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(c => Text(c["id"]), c => Text(c["name"]));
        var wikiExtracts = new Dictionary<string, List<(double, double)>>(StringComparer.Ordinal);
        var wikiLocks = new Dictionary<string, List<(double, double)>>(StringComparer.Ordinal);
        foreach (var m in (interactive["markers"] as JsonArray ?? []).OfType<JsonObject>())
        {
            var position = m["position"] as JsonArray;
            if (position is not { Count: 2 })
                continue;
            // The base's origin is bottom left; picture rows run downwards.
            var px = (Num(position[0]), height - Num(position[1]));
            var category = Text(m["categoryId"]);
            var title = m["popup"]?["title"] is JsonValue t ? Text(t) : "";
            if (category is "1" or "2" or "3")
                Add(wikiExtracts, Norm(title), px);
            else if (categories.GetValueOrDefault(category) == "Locked")
            {
                var keys = Link().Matches(m["popup"]?["description"] is JsonValue d ? Text(d) : "");
                if (keys.Count == 1)
                    Add(wikiLocks, Norm(keys[0].Groups[1].Value), px);
            }
        }
        var gameExtracts = new Dictionary<string, List<(double, double)>>(StringComparer.Ordinal);
        foreach (var e in (map["extracts"] as JsonArray ?? []).OfType<JsonObject>())
            if (Position(e) is { } p)
                Add(gameExtracts, Norm(Translate(Text(e["name"]), mapTexts)), p);
        foreach (var e in (map["transits"] as JsonArray ?? []).OfType<JsonObject>())
            if (Position(e) is { } p && mapTexts.TryGetValue(Text(e["description"]), out var name))
                Add(gameExtracts, Norm(name), p);
        var gameLocks = new Dictionary<string, List<(double, double)>>(StringComparer.Ordinal);
        foreach (var l in (map["locks"] as JsonArray ?? []).OfType<JsonObject>())
            if (Position(l) is { } p && itemTexts.TryGetValue(Text(l["key"]) + " Name", out var name))
                Add(gameLocks, Norm(name), p);
        var points = new List<ControlPoint>();
        foreach (var (kind, wiki, game) in new[] { ("extract", wikiExtracts, gameExtracts), ("lock", wikiLocks, gameLocks) })
            foreach (var key in wiki.Keys.Intersect(game.Keys).Order(StringComparer.Ordinal))
            {
                // Names whose markers sit together on each side (PMC and Scav twins); ambiguous ones are skipped.
                if (Spread(wiki[key]) > WikiSpreadPx || Spread(game[key]) > GameSpreadM)
                    continue;
                var (px, py) = Mean(wiki[key]);
                var (x, z) = Mean(game[key]);
                points.Add(new ControlPoint(kind, key, px, py, x, z));
            }
        return points;

        static void Add(Dictionary<string, List<(double, double)>> to, string key, (double, double) p)
        {
            if (!to.TryGetValue(key, out var list))
                to[key] = list = [];
            list.Add(p);
        }

        static (double, double)? Position(JsonObject o) => o["position"] is JsonObject p && p["x"] is JsonValue x && p["z"] is JsonValue z
            ? (Num(x), Num(z)) : null;

        static string Translate(string key, IReadOnlyDictionary<string, string> texts) => texts.GetValueOrDefault(key, key);
    }

    /// <summary>A JSON number, whichever .NET type a node holds it in.</summary>
    public static double Num(JsonNode? node) => double.Parse(node!.ToJsonString(), System.Globalization.CultureInfo.InvariantCulture);

    private static string Text(JsonNode? node) => node is JsonValue v ? v.TryGetValue<string>(out var s) ? s : v.ToJsonString() : "";

    private static (double, double) Mean(List<(double A, double B)> list) => (list.Average(p => p.A), list.Average(p => p.B));

    private static double Spread(List<(double A, double B)> list)
    {
        if (list.Count < 2)
            return 0;
        var (ma, mb) = Mean(list);
        return list.Max(p => Math.Sqrt((p.A - ma) * (p.A - ma) + (p.B - mb) * (p.B - mb)));
    }

    /// <summary>Least squares similarity g → p (rotation, uniform scale, translation; reflection allowed), the one of
    /// the two handednesses with the smaller mean pixel residual, or of the one given (1 or -1).</summary>
    public static PlaneTransform FitSimilarity(IReadOnlyList<ControlPoint> pts) => FitSimilarity(pts, null);

    public static PlaneTransform FitSimilarity(IReadOnlyList<ControlPoint> pts, double? handedness)
    {
        PlaneTransform? best = null;
        var bestResidual = double.MaxValue;
        foreach (var flip in handedness is { } h ? [h] : new[] { 1.0, -1.0 })
        {
            var (gx, gz) = (pts.Average(p => p.X), pts.Average(p => p.Z * flip));
            var (mx, my) = (pts.Average(p => p.Px), pts.Average(p => p.Py));
            // s = conj(a)·b / conj(a)·a with a = g' - mean, b = p - mean, as complex numbers.
            double re = 0, im = 0, norm = 0;
            foreach (var p in pts)
            {
                var (ax, ay) = (p.X - gx, p.Z * flip - gz);
                var (bx, by) = (p.Px - mx, p.Py - my);
                re += ax * bx + ay * by;
                im += ax * by - ay * bx;
                norm += ax * ax + ay * ay;
            }
            var (sr, si) = (re / norm, im / norm);
            // M = [[sr, -si], [si, sr]] · diag(1, flip)
            var (a, b, c, d) = (sr, -si * flip, si, sr * flip);
            var (cx, cz) = (pts.Average(p => p.X), pts.Average(p => p.Z));
            var t = new PlaneTransform(a, b, c, d, mx - (a * cx + b * cz), my - (c * cx + d * cz));
            var residual = pts.Average(p =>
            {
                var (x, y) = t.Apply(p.X, p.Z);
                return Math.Sqrt((x - p.Px) * (x - p.Px) + (y - p.Py) * (y - p.Py));
            });
            if (best is null || residual < bestResidual)
                (best, bestResidual) = (t, residual);
        }
        return best!;
    }

    /// <summary>Least squares affine g → p.</summary>
    public static PlaneTransform FitAffine(IReadOnlyList<ControlPoint> pts)
    {
        // Normal equations of [x z 1]·S = [px py], S 3×2.
        var n = new double[3, 3];
        var r = new double[3, 2];
        foreach (var p in pts)
        {
            double[] row = [p.X, p.Z, 1];
            for (var i = 0; i < 3; i++)
            {
                for (var j = 0; j < 3; j++)
                    n[i, j] += row[i] * row[j];
                r[i, 0] += row[i] * p.Px;
                r[i, 1] += row[i] * p.Py;
            }
        }
        var s0 = Solve3(n, [r[0, 0], r[1, 0], r[2, 0]]);
        var s1 = Solve3(n, [r[0, 1], r[1, 1], r[2, 1]]);
        return new PlaneTransform(s0[0], s0[1], s1[0], s1[1], s0[2], s1[2]);
    }

    private static double[] Solve3(double[,] m, double[] b)
    {
        var a = (double[,])m.Clone();
        var x = (double[])b.Clone();
        for (var col = 0; col < 3; col++)
        {
            var pivot = Enumerable.Range(col, 3 - col).MaxBy(i => Math.Abs(a[i, col]));
            if (Math.Abs(a[pivot, col]) < 1e-12)
                throw new ArithmeticException("singular fit");
            for (var j = 0; j < 3; j++)
                (a[col, j], a[pivot, j]) = (a[pivot, j], a[col, j]);
            (x[col], x[pivot]) = (x[pivot], x[col]);
            for (var i = col + 1; i < 3; i++)
            {
                var f = a[i, col] / a[col, col];
                for (var j = col; j < 3; j++)
                    a[i, j] -= f * a[col, j];
                x[i] -= f * x[col];
            }
        }
        var result = new double[3];
        for (var i = 2; i >= 0; i--)
        {
            var sum = x[i];
            for (var j = i + 1; j < 3; j++)
                sum -= a[i, j] * result[j];
            result[i] = sum / a[i, i];
        }
        return result;
    }

    /// <summary>The error in metres of a control point under a transform: its pixel taken back to the game.</summary>
    public static double ResidualM(PlaneTransform t, ControlPoint p)
    {
        var (x, z) = t.Back(p.Px, p.Py);
        return Math.Sqrt((x - p.X) * (x - p.X) + (z - p.Z) * (z - p.Z));
    }

    /// <summary>The consensus of two-point similarities, refitted with <paramref name="fit"/> five times, then
    /// leave-one-out over the points kept. Null with fewer than four points kept.</summary>
    public static (PlaneTransform Transform, List<int> Kept, List<double> Loo)? Fit(IReadOnlyList<ControlPoint> pts,
        Func<IReadOnlyList<ControlPoint>, PlaneTransform> fit)
    {
        if (pts.Count < 4)
            return null;
        var best = new List<int>();
        for (var i = 0; i < pts.Count; i++)
            for (var j = i + 1; j < pts.Count; j++)
            {
                if (Math.Sqrt(Math.Pow(pts[i].X - pts[j].X, 2) + Math.Pow(pts[i].Z - pts[j].Z, 2)) < SeedMinM)
                    continue;
                var seed = FitSimilarity([pts[i], pts[j]]);
                if (Math.Abs(seed.Det) < 1e-6)
                    continue;
                var inliers = Inliers(seed);
                if (inliers.Count > best.Count)
                    best = inliers;
            }
        if (best.Count < 4)
            return null;
        var keep = best;
        try
        {
            for (var round = 0; round < 5; round++)
            {
                keep = Inliers(fit(keep.Select(k => pts[k]).ToList()));
                if (keep.Count < 4)
                    return null;
            }
            var transform = fit(keep.Select(k => pts[k]).ToList());
            var loo = new List<double>();
            for (var i = 0; i < keep.Count; i++)
            {
                var others = keep.Where((_, n) => n != i).Select(k => pts[k]).ToList();
                loo.Add(ResidualM(fit(others), pts[keep[i]]));
            }
            return loo.All(double.IsFinite) ? (transform, keep, loo) : null;
        }
        catch (ArithmeticException)
        {
            return null;
        }

        List<int> Inliers(PlaneTransform t) => Enumerable.Range(0, pts.Count).Where(k => ResidualM(t, pts[k]) <= OutlierM).ToList();
    }

    /// <summary>numpy's default percentile (linear between closest ranks).</summary>
    public static double Percentile(IReadOnlyList<double> values, double q)
    {
        var sorted = values.Order().ToList();
        var rank = q / 100 * (sorted.Count - 1);
        var low = (int)Math.Floor(rank);
        var high = Math.Min(low + 1, sorted.Count - 1);
        return sorted[low] + (sorted[high] - sorted[low]) * (rank - low);
    }

    /// <summary>A map's calibration from its control points, both models tried, the smaller median kept, and the
    /// rules of use applied.</summary>
    public static MapCalibration Calibrate(string map, string title, IReadOnlyList<ControlPoint> pts)
    {
        var fits = new[] { ("similarity", (Func<IReadOnlyList<ControlPoint>, PlaneTransform>)FitSimilarity), ("affine", FitAffine) }
            .Select(f => (Name: f.Item1, Result: Fit(pts, f.Item2))).Where(f => f.Result is not null)
            .Select(f => (f.Name, Result: f.Result!.Value, Median: Percentile(f.Result!.Value.Loo, 50))).ToList();
        if (fits.Count == 0)
            return new MapCalibration(map, title, null, null, pts.Count, 0, null, null, null,
                $"calibration failed: {pts.Count} control points matched, fewer than four kept");
        var (name, (transform, kept, loo), median) = fits.MinBy(f => f.Median);
        var skipped = kept.Count < MinPoints ? $"{kept.Count} control points kept, fewer than {MinPoints}"
            : median > MaxLooMedianM ? $"leave-one-out median {median:0.0} m above {MaxLooMedianM:0} m" : null;
        return new MapCalibration(map, title, name, transform, pts.Count, kept.Count, median, Percentile(loo, 90), loo.Max(), skipped);
    }

    // ---- the area a map's positions cover ----

    /// <summary>The convex hull (Andrew's monotone chain), counter-clockwise.</summary>
    public static List<(double X, double Z)> Hull(IEnumerable<(double X, double Z)> points)
    {
        var pts = points.Distinct().OrderBy(p => p.X).ThenBy(p => p.Z).ToList();
        if (pts.Count < 3)
            return pts;
        static double Cross((double X, double Z) o, (double X, double Z) a, (double X, double Z) b) =>
            (a.X - o.X) * (b.Z - o.Z) - (a.Z - o.Z) * (b.X - o.X);
        var lower = new List<(double, double)>();
        foreach (var p in pts)
        {
            while (lower.Count >= 2 && Cross(lower[^2], lower[^1], p) <= 0)
                lower.RemoveAt(lower.Count - 1);
            lower.Add(p);
        }
        var upper = new List<(double, double)>();
        foreach (var p in Enumerable.Reverse(pts))
        {
            while (upper.Count >= 2 && Cross(upper[^2], upper[^1], p) <= 0)
                upper.RemoveAt(upper.Count - 1);
            upper.Add(p);
        }
        return [.. lower.Take(lower.Count - 1), .. upper.Take(upper.Count - 1)];
    }

    public static bool Inside((double X, double Z) p, IReadOnlyList<(double X, double Z)> poly)
    {
        var inside = false;
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            if (a.Z > p.Z != b.Z > p.Z && p.X < (b.X - a.X) * (p.Z - a.Z) / (b.Z - a.Z + 1e-12) + a.X)
                inside = !inside;
        }
        return inside;
    }

    /// <summary>The distance from a point to a polygon: 0 inside.</summary>
    public static double Distance((double X, double Z) p, IReadOnlyList<(double X, double Z)> poly)
    {
        if (poly.Count == 0)
            return double.MaxValue;
        if (Inside(p, poly))
            return 0;
        var best = double.MaxValue;
        for (var i = 0; i < poly.Count; i++)
        {
            var (a, b) = (poly[i], poly[(i + 1) % poly.Count]);
            var (dx, dz) = (b.X - a.X, b.Z - a.Z);
            var t = Math.Clamp(((p.X - a.X) * dx + (p.Z - a.Z) * dz) / (dx * dx + dz * dz + 1e-12), 0, 1);
            var (qx, qz) = (a.X + t * dx - p.X, a.Z + t * dz - p.Z);
            best = Math.Min(best, Math.Sqrt(qx * qx + qz * qz));
        }
        return best;
    }
}
