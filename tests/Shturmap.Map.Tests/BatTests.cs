using Shturmap.Core;
using SkiaSharp;
using static Shturmap.Map.Tests.TestView;

namespace Shturmap.Map.Tests;

// Halloween's bats (owner, 2026-10-31: "change the animation to be one with cool bats flying"; from a panel, the same day;
// docs/DESIGN.md, "Halloween", *The bats*): the shape, the colony out of the big cue, and the bats that carry the roll call's
// icons, seen as shturmap-cli frames draws them.
public class BatTests
{
    private static readonly DateTime T0 = new(2026, 1, 1, 12, 0, 0, DateTimeKind.Local);

    // ---- the shape ----

    [Theory]
    [InlineData(0f)]
    [InlineData(1f)]
    [InlineData(-1f)]
    public void The_bat_is_straight_lines_and_quadratic_curves_and_even_on_both_sides(float raise)
    {
        using var path = new SKPath();
        Bat.Outline(path, raise, 32);
        using var iterator = path.CreateRawIterator();
        var points = new SKPoint[4];
        var verbs = new List<SKPathVerb>();
        for (var verb = iterator.Next(points); verb != SKPathVerb.Done; verb = iterator.Next(points))
            verbs.Add(verb);
        Assert.All(verbs, v => Assert.Contains(v, new[] { SKPathVerb.Move, SKPathVerb.Line, SKPathVerb.Quad, SKPathVerb.Close }));
        Assert.Contains(SKPathVerb.Quad, verbs);
        Assert.Equal(-path.Bounds.Left, path.Bounds.Right, 2);
    }

    [Fact]
    public void Half_its_span_is_as_given_with_the_wings_level_and_narrower_at_the_beats_ends()
    {
        using var path = new SKPath();
        Bat.Outline(path, 0, 32);
        Assert.Equal(32 * Bat.Reach, path.GetTightBounds(out var level) ? level.Right : 0, 1);
        Bat.Outline(path, 1, 32);
        Assert.True(path.GetTightBounds(out var up) && up.Right < level.Right, $"{up.Right} up, {level.Right} level");
    }

    [Fact]
    public void The_wings_beat_between_down_and_up_as_the_panel_drew_them()
    {
        var raises = Enumerable.Range(0, 360).Select(d => Bat.Raise(d * Math.PI / 180)).ToList();
        Assert.InRange(raises.Max(), 0.8f, 0.83f);
        Assert.InRange(raises.Min(), -1.05f, -1.0f);
    }

    [Fact]
    public void The_moonlit_edge_shows_it_on_the_dark_ground_and_on_a_light_map()
    {
        foreach (var ground in new[] { Palette.Sk(Palette.Ground), SKColors.White })
        {
            using var bitmap = new SKBitmap(200, 200);
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(ground);
            Bat.Draw(canvas, new SKPoint(100, 100), 40, 0, 0, 1, 1);
            canvas.Flush();
            Assert.True(Changed(bitmap, ground) > 500, $"{Changed(bitmap, ground)} pixels changed on {ground}");
        }
    }

    private static int Changed(SKBitmap bitmap, SKColor ground)
    {
        var changed = 0;
        for (var y = 0; y < bitmap.Height; y++)
        {
            for (var x = 0; x < bitmap.Width; x++)
            {
                var c = bitmap.GetPixel(x, y);
                if (Math.Abs(c.Red - ground.Red) + Math.Abs(c.Green - ground.Green) + Math.Abs(c.Blue - ground.Blue) > 12)
                    changed++;
            }
        }
        return changed;
    }

    // ---- the colony ----

    // The smallest window's map, the panel's, the default window's, and a very large one.
    public static TheoryData<int, int> Panels => new() { { 500, 481 }, { 1200, 821 }, { 2176, 1352 }, { 3640, 2000 } };

    [Fact]
    public void The_same_seed_flies_the_same_colony_and_another_another()
    {
        var a = new BatColony(11, 1200, 821);
        var b = new BatColony(11, 1200, 821);
        var other = new BatColony(12, 1200, 821);
        for (var t = 0.0; t < 3; t += 0.1)
        {
            Assert.Equal(a.At(t), b.At(t));
            Assert.Equal(a.At(t), a.At(t));
        }
        Assert.NotEqual(a.At(1), other.At(1));
    }

    // The panel's script on its own panel (mulberry32, seed 11), worked out apart from this code: its 22 half-spans in the
    // order it draws them, and three of its bats at a moment.
    [Fact]
    public void Its_seed_flies_the_colony_the_owner_approved()
    {
        var colony = new BatColony(BatColony.ApprovedSeed, 1200, 821);
        double[] spans = [13.098, 13.108, 13.132, 14.118, 14.570, 15.158, 17.933, 20.312, 20.408, 26.799, 27.480, 27.973, 28.532, 29.553, 29.682, 32.651, 35.641, 36.056, 36.317, 36.663, 43.324, 52.688];
        var all = AllBats(colony);
        for (var i = 0; i < spans.Length; i++)
            Assert.Equal(spans[i], all[i].Largest, 0.002);
        void Pose(int bat, double t, double x, double y, double span, double tilt)
        {
            var pose = colony.At(t).Single(p => p.Bat == bat);
            Assert.Equal(x, pose.X, 0.01);
            // The script's middle is its 410; 821 DIP's is half a DIP lower.
            Assert.Equal(y + 0.5, pose.Y, 0.01);
            Assert.Equal(span, pose.HalfSpan, 0.002);
            Assert.Equal(tilt, pose.Tilt, 0.001);
        }
        Pose(0, 1.0, 233.923, 183.496, 11.402, -0.2937);
        Pose(21, 0.8, 1040.971, 144.866, 52.688, 0.4229);
        Pose(10, 1.2, 65.866, 267.652, 27.480, -0.5211);
    }

    [Theory]
    [MemberData(nameof(Panels))]
    public void It_has_22_bats_of_half_a_span_of_13_to_55_at_the_panels_scale_small_ones_behind_big_ones(int width, int height)
    {
        var colony = new BatColony(BatColony.ApprovedSeed, width, height);
        var all = AllBats(colony);
        var scale = (float)BatColony.SizeScale(width, height);
        Assert.Equal(22, all.Count);
        Assert.All(all.Values, b => Assert.InRange(b.Largest, 13 * scale, 55.01f * scale));
        // Bat 0 is drawn first, and so behind: each is no larger than the next.
        var ordered = all.OrderBy(b => b.Key).Select(b => b.Value.Largest).ToList();
        Assert.Equal(ordered.Order(), ordered);
    }

    [Theory]
    [InlineData(500, 481, 1)] // the smallest window: as it was
    [InlineData(1200, 821, 1)] // the prototype's
    [InlineData(1200, 400, 1)] // never below 1
    [InlineData(2176, 1352, 1.7)] // the owner's usual window: the most, just
    [InlineData(1500, 1026.25, 1.25)]
    [InlineData(3640, 2000, 1.7)]
    public void The_bats_grow_with_the_panels_area_from_1_up_to_1_7_times(float width, float height, double scale) =>
        Assert.Equal(scale, BatColony.SizeScale(width, height), 0.001);

    // Each bat is its approved size times the scale, the same bats: the sizes come from the seed alone.
    [Fact]
    public void A_large_panel_flies_the_same_bats_larger()
    {
        var approved = AllBats(new BatColony(BatColony.ApprovedSeed, 1200, 821));
        var large = AllBats(new BatColony(BatColony.ApprovedSeed, 2176, 1352));
        var small = AllBats(new BatColony(BatColony.ApprovedSeed, 500, 481));
        foreach (var (bat, seen) in approved)
        {
            Assert.Equal(seen.Largest * 1.7, large[bat].Largest, 0.05);
            Assert.Equal(seen.Largest, small[bat].Largest, 0.01);
        }
        // The largest span back to about the prototype's share of the panel's width (53 × 2 of 1200 is 9 %).
        Assert.InRange(large.Values.Max(b => b.Largest) * 2 / 2176, 0.08, 0.09);
    }

    [Theory]
    [MemberData(nameof(Panels))]
    public void Every_bat_has_gone_within_3_s_over_an_edge_never_vanishing_in_view(int width, int height)
    {
        foreach (var seed in new[] { 11, 1, 2, 3, 12345, -7 })
        {
            var colony = new BatColony(seed, width, height);
            Assert.Empty(colony.At(BatColony.Length.TotalSeconds));
            Assert.Empty(colony.At(4));
            foreach (var (bat, seen) in AllBats(colony))
            {
                var reach = seen.Last.HalfSpan * Bat.Reach;
                var off = seen.Last.X < -reach || seen.Last.X > width + reach || seen.Last.Y < -reach || seen.Last.Y > height + reach;
                Assert.True(off, $"Seed {seed}, bat {bat} last at {seen.Last.X:0}, {seen.Last.Y:0} of half a span {seen.Last.HalfSpan:0} in {width} x {height}");
            }
        }
    }

    [Fact]
    public void They_burst_from_the_bands_middle_a_moment_after_it_opens()
    {
        var colony = new BatColony(BatColony.ApprovedSeed, 1200, 821);
        Assert.Empty(colony.At(0));
        var first = AllBats(colony).Values.Select(b => b.First).ToList();
        Assert.All(first, b => Assert.InRange(b.Y, 410 - 45, 410 + 45));
        Assert.All(first, b => Assert.InRange(b.X, 300 - 40, 900 + 40));
        // Both sides, both ways.
        Assert.Contains(first, b => b.X < 600);
        Assert.Contains(first, b => b.X > 600);
    }

    // What the frames make of a colony: each bat's first pose, its last, and its largest half-span.
    private static Dictionary<int, (BatPose First, BatPose Last, float Largest)> AllBats(BatColony colony)
    {
        var all = new Dictionary<int, (BatPose First, BatPose Last, float Largest)>();
        for (var t = 0.0; t < BatColony.Length.TotalSeconds; t += 0.002)
        {
            foreach (var pose in colony.At(t))
                all[pose.Bat] = all.TryGetValue(pose.Bat, out var seen) ? (seen.First, pose, Math.Max(seen.Largest, pose.HalfSpan)) : (pose, pose, pose.HalfSpan);
        }
        return all;
    }

    // ---- the roll call's carriers ----

    private static MapMarker Exit(string id, double x, double z) => new(id, MarkerKind.ExtractPmc, new WorldPoint(x, 0, z), id);

    private static readonly DateTime Landing = T0 + MapScene.CallOutLiftOff + MapScene.FlightLength;

    private static (Camera Camera, MapScene Scene) Raid(bool bats)
    {
        var (camera, scene) = Of([Exit("extract:near", 60, 0), Exit("extract:far", 300, -250), Exit("extract:unsure", -150, 100), Exit("extract:closed", -300, -200)]);
        scene.ExitsListed = new HashSet<string> { "extract:near", "extract:far" };
        scene.ExitsUnsure = new HashSet<string> { "extract:unsure" };
        scene.ExitsNotListed = new HashSet<string> { "extract:closed" };
        scene.BatsCarry = bats;
        return (camera, scene);
    }

    private static List<ExitCall> Calls(MapScene scene) =>
        scene.ExitsToCall().Select((m, i) => new ExitCall(m.Id, 330 + i * 170, 838, i)).ToList();

    private static SKBitmap Picture(MapScene scene, Camera camera, DateTime at, List<SymbolTrace>? trace = null)
    {
        var bitmap = new SKBitmap(1000, 1000);
        using var canvas = new SKCanvas(bitmap);
        MapRenderer.Render(canvas, camera, scene, 1, null, at, trace);
        canvas.Flush();
        return bitmap;
    }

    private static int Differ(SKBitmap a, SKBitmap b)
    {
        var differ = 0;
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                if (a.GetPixel(x, y) != b.GetPixel(x, y))
                    differ++;
            }
        }
        return differ;
    }

    private static int DifferAt(MapScene with, Camera withCamera, MapScene plain, Camera plainCamera, DateTime at)
    {
        using var a = Picture(with, withCamera, at);
        using var b = Picture(plain, plainCamera, at);
        return Differ(a, b);
    }

    private static (Camera, MapScene, Camera, MapScene) CalledOut()
    {
        var (bc, bats) = Raid(true);
        var (pc, plain) = Raid(false);
        bats.CallOutExits(Calls(bats), T0);
        plain.CallOutExits(Calls(plain), T0);
        return (bc, bats, pc, plain);
    }

    [Fact]
    public void Without_the_flag_nothing_is_drawn_for_them_and_nothing_flies_after_the_landing()
    {
        // The flag's default: a scene the season never touched.
        var (_, never) = Of([Exit("extract:near", 60, 0)]);
        Assert.False(never.BatsCarry);
        var (_, scene) = Raid(false);
        scene.CallOutExits(Calls(scene), T0);
        Assert.False(scene.BatsLeavingAt(Landing + TimeSpan.FromSeconds(0.5)));
        // The same scene with the flag taken away again draws the same pixels at every moment: nothing of it stays.
        var (bc, bats, pc, plain) = CalledOut();
        bats.BatsCarry = false;
        foreach (var ms in new[] { 0, 1700, 2500, 3200, 3600, 4400, 5000, 8000 })
            Assert.Equal(0, DifferAt(bats, bc, plain, pc, T0 + TimeSpan.FromMilliseconds(ms)));
    }

    [Fact]
    public void A_bat_carries_each_icon_from_lift_off_to_landing_without_moving_its_flight()
    {
        var (bc, bats, pc, plain) = CalledOut();
        // Before the first lift-off, nothing.
        Assert.Equal(0, DifferAt(bats, bc, plain, pc, T0 + MapScene.CallOutLiftOff - TimeSpan.FromMilliseconds(100)));
        // In the air, a bat's worth of pixels.
        Assert.True(DifferAt(bats, bc, plain, pc, T0 + TimeSpan.FromMilliseconds(2100)) > 800);
        // The flights' times, and the icon's place on its arc, are the same.
        Assert.Equal(plain.ExitFlights, bats.ExitFlights);
        Assert.Equal(plain.ExitsRinging, bats.ExitsRinging);
        var mid = T0 + TimeSpan.FromMilliseconds(2350);
        var (a, b) = (new List<SymbolTrace>(), new List<SymbolTrace>());
        using (Picture(bats, bc, mid, a))
        using (Picture(plain, pc, mid, b))
        {
            var flying = a.Single(t => t.Id == "extract:near").Flying;
            Assert.NotNull(flying);
            Assert.Equal(b.Single(t => t.Id == "extract:near").Flying, flying);
        }
    }

    [Fact]
    public void The_bat_holds_the_icon_above_it()
    {
        var (bc, bats, pc, plain) = CalledOut();
        var at = T0 + MapScene.CallOutLiftOff + MapScene.FlightLength / 2;
        var trace = new List<SymbolTrace>();
        using var a = Picture(bats, bc, at, trace);
        using var b = Picture(plain, pc, at);
        var icon = trace.Single(t => t.Id == "extract:near").Flying!.Value;
        // What the bat changed lies around a place 20 px above the icon, half a span and its glow to each side.
        var (sumX, sumY, count) = (0L, 0L, 0);
        for (var y = 0; y < a.Height; y++)
        {
            for (var x = 0; x < a.Width; x++)
            {
                if (a.GetPixel(x, y) != b.GetPixel(x, y) && SKPoint.Distance(new SKPoint(x, y), icon) < 70)
                {
                    sumX += x;
                    sumY += y;
                    count++;
                }
            }
        }
        Assert.True(count > 400, $"{count} pixels");
        Assert.InRange(sumX / (float)count, icon.X - 12, icon.X + 12);
        Assert.InRange(sumY / (float)count, icon.Y - 32, icon.Y - 8);
    }

    [Fact]
    public void As_the_icon_lands_the_bat_leaves_and_has_gone_in_1_2_s()
    {
        Assert.Equal(TimeSpan.FromSeconds(1.2), MapScene.BatLeaves);
        var (bc, bats, pc, plain) = CalledOut();
        // The first has landed and its bat is on its way, with nothing else in the air by then but the later ones.
        Assert.True(bats.BatsLeavingAt(Landing));
        Assert.True(bats.BatsLeavingAt(Landing + MapScene.BatLeaves - TimeSpan.FromMilliseconds(1)));
        Assert.False(bats.BatsLeavingAt(Landing - TimeSpan.FromMilliseconds(1)));
        // When every bat has left, the picture is the plain one's to the pixel.
        var last = bats.ExitFlights.Values.Max(f => f.Landing);
        Assert.True(bats.BatsLeavingAt(last + MapScene.BatLeaves - TimeSpan.FromMilliseconds(1)));
        Assert.False(bats.BatsLeavingAt(last + MapScene.BatLeaves));
        Assert.True(DifferAt(bats, bc, plain, pc, last + TimeSpan.FromMilliseconds(300)) > 200);
        Assert.Equal(0, DifferAt(bats, bc, plain, pc, last + MapScene.BatLeaves));
    }

    // A "??:??:??" extract's one echo is over at 1.1 s: its bat has 0.1 s more to go, and the map view has to keep drawing it.
    [Fact]
    public void A_bat_outlasts_the_ring_of_a_marked_extract()
    {
        var (_, bats, _, _) = CalledOut();
        var unsure = bats.ExitFlights["extract:unsure"];
        var justOver = unsure.Landing + MapRenderer.RingLength(listed: false) + TimeSpan.FromMilliseconds(50);
        Assert.True(bats.BatsLeavingAt(justOver));
    }

    [Fact]
    public void A_list_that_joins_a_running_cue_flies_on_bats_too()
    {
        var (bc, bats, pc, plain) = CalledOut();
        // The list marks one more while the icons fly.
        var joined = T0 + TimeSpan.FromMilliseconds(2000);
        foreach (var scene in new[] { bats, plain })
        {
            scene.ExitsNotListed = new HashSet<string>();
            scene.ExitsUnsure = new HashSet<string> { "extract:unsure", "extract:closed" };
        }
        var call = new ExitCall("extract:closed", 500, 838, 3);
        Assert.Single(bats.CallOutExits([call], joined));
        Assert.Single(plain.CallOutExits([call], joined));
        var flight = bats.ExitFlights["extract:closed"];
        // After every earlier bat has gone, that one is still up.
        var later = bats.ExitFlights.Values.Where(f => f.MarkerId != "extract:closed").Max(f => f.Landing) + MapScene.BatLeaves;
        Assert.True(flight.Landing + MapScene.BatLeaves > later);
        Assert.True(DifferAt(bats, bc, plain, pc, flight.Landing - TimeSpan.FromMilliseconds(100)) > 400);
    }

    [Fact]
    public void A_list_after_the_cue_only_rings_with_no_bats()
    {
        var (bc, bats) = Raid(true);
        var (pc, plain) = Raid(false);
        var called = new Dictionary<string, bool>();
        bats.RingExits(T0, called);
        plain.RingExits(T0, called);
        Assert.Empty(bats.ExitFlights);
        foreach (var ms in new[] { 0, 200, 600, 1500 })
            Assert.Equal(0, DifferAt(bats, bc, plain, pc, T0 + TimeSpan.FromMilliseconds(ms)));
    }

    [Fact]
    public void With_animation_effects_off_nothing_flies()
    {
        var (bc, bats) = Raid(true);
        var (pc, plain) = Raid(false);
        bats.Pulse = false;
        plain.Pulse = false;
        Assert.Empty(bats.CallOutExits(Calls(bats), T0));
        plain.CallOutExits(Calls(plain), T0);
        Assert.False(bats.BatsLeavingAt(Landing));
        foreach (var ms in new[] { 2000, 3400, 4000 })
            Assert.Equal(0, DifferAt(bats, bc, plain, pc, T0 + TimeSpan.FromMilliseconds(ms)));
    }
}
