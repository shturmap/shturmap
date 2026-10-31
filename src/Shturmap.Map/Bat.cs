using System.Collections.Concurrent;
using SkiaSharp;

namespace Shturmap.Map;

/// <summary>
/// Halloween's bat, the one the owner approved on the panel of 2026-10-31 (docs/DESIGN.md, "Halloween", *The bats*): one
/// shape of straight lines and quadratic curves, a raise of the wings bending each wing about its shoulder, the outer the
/// point the more of the beat it takes. Black against the map, with a soft warm glow and a thin edge in the same colour,
/// the moonlit edge, so it reads on the map's artwork and on the sheet's dark ground alike.
/// </summary>
public static class Bat
{
    // The glow and the edge: AmberHi at 50 %. The fingers: Muted at 38 %. The body: the ground, the darkest of the palette.
    private static readonly SKColor Moonlight = Palette.Sk(Palette.AmberHi);
    private static readonly SKColor Fingers = Palette.Sk(Palette.Muted);
    private static readonly SKColor Body = Palette.Sk(Palette.Ground);
    private static readonly SKColor Eyes = Palette.Sk(Palette.Pumpkin);

    private const float MoonlightAlpha = 0.5f;
    private const float FingersAlpha = 0.38f;

    // A bat smaller than this, in DIPs of half its span, has no fingers and no eyes to speak of.
    private const float DetailFrom = 14;

    /// <summary>The farthest a wing's tip reaches from the bat's middle, in half-spans: its raise narrows it, never widens it.</summary>
    public const float Reach = 1.06f;

    /// <summary>
    /// The wings' raise at a point of the beat (radians; a full turn is one beat): from about -1, down, to about 0.8, up. The
    /// down stroke is quicker than the up stroke, as a bat's is.
    /// </summary>
    public static float Raise(double beat) => (float)(0.86 * Math.Sin(beat) + 0.2 * Math.Sin(2 * beat + 0.7));

    // A half-wing around the shoulder.
    private readonly record struct Wing(SKPoint Shoulder, SKPoint WristC, SKPoint Wrist, SKPoint Claw, SKPoint TipC, SKPoint Tip, SKPoint S1C, SKPoint F1,
        SKPoint S2C, SKPoint F2, SKPoint S3C, SKPoint Hip);

    private const float ShoulderX = 0.10f;
    private const float ShoulderY = -0.14f;

    private static Wing WingOf(float raise, float s, float side)
    {
        var phi = raise * 0.66f;
        var narrow = 1 - 0.16f * Math.Abs(raise);
        SKPoint P(float x, float y, float w)
        {
            var (dx, dy) = ((x - ShoulderX) * narrow, y - ShoulderY);
            var (c, n) = (MathF.Cos(phi * w), MathF.Sin(phi * w));
            return new SKPoint(side * (ShoulderX + dx * c + dy * n) * s, (ShoulderY - dx * n + dy * c) * s);
        }
        return new Wing(P(0.10f, -0.14f, 0), P(0.22f, -0.46f, 0.45f), P(0.44f, -0.40f, 0.75f), P(0.40f, -0.52f, 0.75f), P(0.74f, -0.27f, 1),
            P(1.06f, 0.06f, 1.25f), P(0.84f, 0.12f, 1.1f), P(0.72f, 0.36f, 1.05f), P(0.58f, 0.15f, 0.9f), P(0.42f, 0.42f, 0.75f), P(0.28f, 0.20f, 0.5f), P(0.075f, 0.30f, 0.2f));
    }

    /// <summary>
    /// The bat's outline around its middle, into <paramref name="path"/> (rewound first): the ears, a wing round to its tip and
    /// along its scallops to the hip, the feet, and the other wing back.
    /// </summary>
    /// <param name="raise">The wings' raise, -1 down to 1 up (<see cref="Raise"/>).</param>
    /// <param name="s">Half the span.</param>
    public static void Outline(SKPath path, float raise, float s) => Outline(path, raise, s, out _, out _);

    private static void Outline(SKPath path, float raise, float s, out Wing r, out Wing l)
    {
        r = WingOf(raise, s, 1);
        l = WingOf(raise, s, -1);
        path.Rewind();
        path.MoveTo(0, -0.30f * s);
        path.LineTo(0.04f * s, -0.31f * s);
        path.LineTo(0.095f * s, -0.50f * s);
        path.LineTo(0.115f * s, -0.25f * s);
        path.LineTo(r.Shoulder);
        path.QuadTo(r.WristC, r.Wrist);
        path.LineTo(r.Claw);
        path.LineTo(r.Wrist.X + 0.035f * s, r.Wrist.Y - 0.01f * s);
        path.QuadTo(r.TipC, r.Tip);
        path.QuadTo(r.S1C, r.F1);
        path.QuadTo(r.S2C, r.F2);
        path.QuadTo(r.S3C, r.Hip);
        path.LineTo(0.03f * s, 0.46f * s);
        path.LineTo(0, 0.40f * s);
        path.LineTo(-0.03f * s, 0.46f * s);
        path.LineTo(l.Hip);
        path.QuadTo(l.S3C, l.F2);
        path.QuadTo(l.S2C, l.F1);
        path.QuadTo(l.S1C, l.Tip);
        path.QuadTo(l.TipC, new SKPoint(l.Wrist.X - 0.035f * s, l.Wrist.Y - 0.01f * s));
        path.LineTo(l.Claw);
        path.LineTo(l.Wrist);
        path.QuadTo(l.WristC, l.Shoulder);
        path.LineTo(-0.115f * s, -0.25f * s);
        path.LineTo(-0.095f * s, -0.50f * s);
        path.LineTo(-0.04f * s, -0.31f * s);
        path.Close();
    }

    /// <summary>
    /// One bat. A frame draws a handful (the roll call's carriers) to some twenty (the colony), up to some 60 times a second,
    /// in a raid too, so its one costly part, the glow's blur, is cached by size (<see cref="GlowOf"/>).
    /// </summary>
    /// <param name="canvas">The frame, in pixels.</param>
    /// <param name="at">The bat's middle, in pixels.</param>
    /// <param name="halfSpan">Half its span, in DIPs.</param>
    /// <param name="raise">The wings' raise (<see cref="Raise"/>).</param>
    /// <param name="tilt">Its lean, in radians, clockwise.</param>
    /// <param name="alpha">0 to 1.</param>
    /// <param name="ui">Pixels per DIP.</param>
    public static void Draw(SKCanvas canvas, SKPoint at, float halfSpan, float raise, float tilt, float alpha, float ui)
    {
        if (alpha <= 0 || halfSpan <= 0)
            return;
        using var path = new SKPath();
        Outline(path, raise, halfSpan, out var r, out var l);
        canvas.Save();
        canvas.Translate(at);
        canvas.RotateRadians(tilt);
        canvas.Scale(ui);
        using (var glow = new SKPaint { Color = Faded(Moonlight, MoonlightAlpha * alpha), MaskFilter = GlowOf(halfSpan), IsAntialias = true })
            canvas.DrawPath(path, glow);
        using (var body = new SKPaint { Color = Faded(Body, alpha), IsAntialias = true })
            canvas.DrawPath(path, body);
        using (var edge = new SKPaint
               {
                   Color = Faded(Moonlight, MoonlightAlpha * alpha), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round,
                   StrokeWidth = Math.Max(0.7f, halfSpan * 0.022f),
               })
            canvas.DrawPath(path, edge);
        if (halfSpan >= DetailFrom)
        {
            using var fingers = new SKPaint
            {
                Color = Faded(Fingers, FingersAlpha * alpha), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max(0.5f, halfSpan * 0.016f),
            };
            foreach (var wing in new[] { r, l })
            {
                canvas.DrawLine(wing.Wrist, wing.F1, fingers);
                canvas.DrawLine(wing.Wrist, wing.F2, fingers);
                canvas.DrawLine(wing.Wrist, wing.Tip, fingers);
            }
            using var eyes = new SKPaint { Color = Faded(Eyes, alpha), IsAntialias = true };
            var eye = Math.Max(0.8f, halfSpan * 0.024f);
            canvas.DrawCircle(-0.045f * halfSpan, -0.235f * halfSpan, eye, eyes);
            canvas.DrawCircle(0.045f * halfSpan, -0.235f * halfSpan, eye, eyes);
        }
        canvas.Restore();
    }

    private static SKColor Faded(SKColor color, float alpha) => color.WithAlpha((byte)(255 * Math.Clamp(alpha, 0, 1)));

    // The panel's blur, a canvas shadow of max(4, 0.42 × half-span) DIP: twice the sigma Skia takes. A filter per half a
    // DIP of sigma, kept for the app's life: a colony's bats grow as they come at you, and a filter a bat a frame was the
    // one allocation worth avoiding. At most 36 of them, from 4 steps up to the 39 of the largest bat there is (55 DIP on a
    // panel that makes it 1.7 times that, BatColony.SizeScale); they hold no state, so any thread may share them.
    private static readonly ConcurrentDictionary<int, SKMaskFilter> Glows = new();

    private static SKMaskFilter GlowOf(float halfSpan)
    {
        var steps = (int)MathF.Round(Math.Max(4, halfSpan * 0.42f));
        return Glows.GetOrAdd(steps, s => SKMaskFilter.CreateBlur(SKBlurStyle.Normal, s / 2f));
    }
}
