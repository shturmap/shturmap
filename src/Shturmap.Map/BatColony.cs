using SkiaSharp;

namespace Shturmap.Map;

/// <summary>Where one bat of a colony is at a moment (<see cref="BatColony.At"/>), in the panel's DIPs.</summary>
/// <param name="Bat">Which of the colony's bats, smallest first.</param>
/// <param name="HalfSpan">Half its span now: it grows as it comes at you.</param>
/// <param name="Tilt">Its lean, in radians, clockwise.</param>
/// <param name="Raise">Its wings' raise (<see cref="Map.Bat.Raise"/>).</param>
public readonly record struct BatPose(int Bat, float X, float Y, float HalfSpan, float Tilt, float Raise, float Alpha);

/// <summary>
/// The colony that bursts out of the big cue as it springs open, while the season is on (owner, 2026-10-31: "change the
/// animation to be one with cool bats flying"; docs/DESIGN.md, "Halloween", *The bats*): 22 bats from the band's middle,
/// scattering off the panel's edges, all gone within <see cref="Length"/>. Sizes go by depth, half-span 13 to 55 DIP on the
/// prototype's panel and larger on a larger one (<see cref="SizeScale"/>), most of them small, and the small ones fly behind
/// the big ones. Geometry only: a seed and a panel's size give the same flight
/// every time, so it can be tested and drawn headless (<c>shturmap-cli frames --scene colony</c>); the window draws it on a
/// canvas of its own (MainWindow.HalloweenBats). When it flies is Rules.ColonyRule's.
/// </summary>
public sealed class BatColony
{
    /// <summary>The bats in a colony, as the panel drew it.</summary>
    public const int Count = 22;

    /// <summary>By this long after it starts, every bat has left the panel.</summary>
    public static readonly TimeSpan Length = TimeSpan.FromSeconds(3);

    /// <summary>The seed of the colony the owner approved: the panel's.</summary>
    public const int ApprovedSeed = 11;

    // The panel the prototype was drawn on: the distances a bat flies scale with the panel it flies across.
    private const float PanelWidth = 1200;
    private const float PanelHeight = 821;

    /// <summary>The most a large panel makes of the bats' sizes.</summary>
    public const double MostSizeScale = 1.7;

    /// <summary>
    /// How much larger the bats are on a panel of this size than on the prototype's: with the panel's area, so their share of it
    /// stays about what the owner approved (UI QA pass of 2026-10-31: at a panel of 2176 × 1352 the largest span was about 5 % of
    /// the width against the prototype's 9 %, and the bats a third of their share of the area), up to
    /// <see cref="MostSizeScale"/>; never below 1, so a small window's stay as they are.
    /// </summary>
    public static double SizeScale(float width, float height) =>
        Math.Clamp(Math.Sqrt((double)width * height / ((double)PanelWidth * PanelHeight)), 1, MostSizeScale);

    private readonly record struct Flier(float X, float Y, double Angle, double Start, double Duration, double Distance, float Span, double Beats,
        double Wobble, double Phase, double Curl);

    private readonly Flier[] _bats;

    /// <param name="seed">The flight: the same seed and panel give the same one.</param>
    /// <param name="width">The panel's width, in DIPs.</param>
    /// <param name="height">The panel's height, in DIPs.</param>
    public BatColony(int seed, float width, float height)
    {
        var random = new Mulberry32((uint)seed);
        var bats = new Flier[Count];
        var scale = Math.Max(width / PanelWidth, height / PanelHeight);
        var size = SizeScale(width, height);
        for (var i = 0; i < Count; i++)
        {
            var side = i % 2 == 1 ? 1 : -1;
            var up = random.Next() < 0.68;
            var angle = up ? -Math.PI / 2 + side * (0.25 + random.Next() * 1.05) : Math.PI / 2 - side * (0.35 + random.Next() * 0.9);
            var depth = random.Next();
            var x = (float)(width / 2 + side * random.Next() * width / 4);
            var y = (float)(height / 2 + (random.Next() - 0.5) * 70);
            var start = 0.08 + random.Next() * 0.5;
            var duration = 1.5 + (1 - depth) * 0.8;
            var distance = (760 + random.Next() * 420) * scale;
            var span = (float)((13 + depth * depth * 42) * size);
            var wobble = 18 + random.Next() * 46;
            var phase = random.Next() * 6;
            var curl = (random.Next() - 0.5) * 0.7;
            var bat = new Flier(x, y, angle, start, duration, distance, span, 8.4 - depth * 2.8, wobble, phase, curl);
            // Off the panel by its last moment, on any panel: it leaves over an edge, it never vanishes in view.
            while (Inside(Place(bat, 1), span, width, height))
                bat = bat with { Distance = bat.Distance * 1.1 };
            bats[i] = bat;
        }
        // Stable, so a tie keeps its order: the small ones first, behind the big ones.
        _bats = [.. bats.OrderBy(b => b.Span)];
    }

    private static bool Inside(SKPoint at, float span, float width, float height)
    {
        var reach = span * Bat.Reach;
        return at.X > -reach && at.X < width + reach && at.Y > -reach && at.Y < height + reach;
    }

    private static SKPoint Place(in Flier b, double p)
    {
        var eased = 1 - Math.Pow(1 - p, 1.25);
        var heading = b.Angle + b.Curl * p;
        return new SKPoint(
            (float)(b.X + Math.Cos(heading) * b.Distance * eased + Math.Sin(p * 9 + b.Phase) * b.Wobble * p),
            (float)(b.Y + Math.Sin(heading) * b.Distance * eased + Math.Cos(p * 7 + b.Phase) * b.Wobble * 0.5 * p));
    }

    /// <summary>The bats in the air at a moment, drawn in this order: the small ones first. None before they start, none from
    /// <see cref="Length"/> on.</summary>
    /// <param name="seconds">Since the colony started.</param>
    public IReadOnlyList<BatPose> At(double seconds)
    {
        var poses = new List<BatPose>(Count);
        for (var i = 0; i < _bats.Length; i++)
        {
            ref readonly var b = ref _bats[i];
            var p = (seconds - b.Start) / b.Duration;
            if (p is <= 0 or >= 1)
                continue;
            var at = Place(b, p);
            var span = b.Span * (float)(0.45 + 0.55 * Math.Clamp(p * 3.2, 0, 1));
            var tilt = (float)Math.Clamp(Math.Cos(b.Angle + b.Curl * p) * 0.55, -0.55, 0.55);
            var raise = Bat.Raise(2 * Math.PI * b.Beats * (seconds + b.Phase));
            poses.Add(new BatPose(i, at.X, at.Y, span, tilt, raise, (float)Math.Clamp(p * 9, 0, 1)));
        }
        return poses;
    }

    /// <summary>The colony at a moment, onto a canvas in pixels at <paramref name="ui"/> pixels per DIP.</summary>
    public void Draw(SKCanvas canvas, double seconds, float ui = 1)
    {
        foreach (var bat in At(seconds))
            Bat.Draw(canvas, new SKPoint(bat.X * ui, bat.Y * ui), bat.HalfSpan, bat.Raise, bat.Tilt, bat.Alpha, ui);
    }

    // mulberry32, as the panel's script draws its colony: the same seed gives the colony the owner approved.
    private sealed class Mulberry32(uint state)
    {
        public double Next()
        {
            state += 0x6D2B79F5;
            var t = (state ^ (state >> 15)) * (1 | state);
            t = (t + ((t ^ (t >> 7)) * (61 | t))) ^ t;
            return (t ^ (t >> 14)) / 4294967296.0;
        }
    }
}
