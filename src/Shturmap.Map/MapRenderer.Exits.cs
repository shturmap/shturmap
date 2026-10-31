using SkiaSharp;

namespace Shturmap.Map;

public static partial class MapRenderer
{
    // ---- the player's extracts this raid, once the game's own list was read (docs/DESIGN.md "Map drawing") ----

    /// <summary>
    /// An extract's triangle by what the game's list said of it this raid: solid and lit when it is on the list, solid
    /// with a dark "?" in it when the list marks it "??:??:??", and struck out when the list leaves it out (owner,
    /// 2026-10-14: "Exits that are marked as not open should be marked better as such"; "Also mark exits that have a ?
    /// better"). Until a list was read, and outside raids, every extract is solid.
    /// </summary>
    private static void DrawExtract(SKCanvas canvas, MapScene scene, ShownMarker shown, float ui, DateTime now, SymbolTrace? trace)
    {
        var (at, r, color) = (shown.At, shown.R, shown.Color);
        using var tri = Triangle(at, r);
        DrawCollar(canvas, tri, ui);
        if (trace is not null)
            trace.Look = shown.NotListed ? ExitLook.NotListed : shown.Unsure ? ExitLook.Unsure : shown.Listed ? ExitLook.Listed : ExitLook.Plain;
        if (shown.NotListed)
        {
            // Not one of the player's ways out this raid: the triangle's outline on the collar's dark, faint, and a
            // stroke through it, the sign for "not available" everywhere. Faint, so the eye goes to the solid ones;
            // still there, since the list could have been read wrong.
            var faint = color.WithAlpha(ClosedAlpha);
            using var ground = new SKPaint { Color = Background.WithAlpha(215), IsAntialias = true };
            using var edge = new SKPaint { Color = faint, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f * ui, StrokeJoin = SKStrokeJoin.Round };
            canvas.DrawPath(tri, ground);
            canvas.DrawPath(tri, edge);
            var (from, to) = Strike(at, r);
            using var band = new SKPaint { Color = Background.WithAlpha(MarkerCollarAlpha), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 4.6f * ui, StrokeCap = SKStrokeCap.Round };
            using var line = new SKPaint { Color = faint, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.9f * ui, StrokeCap = SKStrokeCap.Round };
            canvas.DrawLine(from, to, band);
            canvas.DrawLine(from, to, line);
            return;
        }
        using var fill = new SKPaint { Color = color, IsAntialias = true };
        using var outline = new SKPaint { Color = Background, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2 * ui };
        canvas.DrawPath(tri, fill);
        canvas.DrawPath(tri, outline);
        // "??:??:??" on the list: maybe open, maybe it needs something. A dark "?" in the triangle, as a quest's glyph
        // is dark on its disc; it pops in as the list just read reaches it.
        var question = shown.Unsure ? QuestionPop(ArrivalOf(scene, shown.Marker, now)) : 0;
        if (trace is not null && shown.Unsure)
            trace.Question = question;
        // Shared by both sides: split down the middle, so it differs from your side's triangle in shape too (green and
        // khaki come within ΔE 7 with red-green colour blindness); above the "?" where there is one.
        if (shown.Marker.Kind == MarkerKind.ExtractShared)
        {
            using var split = new SKPaint { Color = Background, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 2.2f * ui };
            canvas.DrawLine(at.X, at.Y - r * 0.85f, at.X, at.Y + (question > 0 ? -r * 0.3f : r * 0.8f), split);
        }
        if (question > 0)
        {
            // As large as the triangle holds, and heavier than the labels' type, so it reads at a glance.
            using var font = new SKFont(QuestionFace, r * 1.62f * question);
            using var ink = new SKPaint { Color = Background, IsAntialias = true, Style = SKPaintStyle.StrokeAndFill, StrokeWidth = 0.35f * ui, StrokeJoin = SKStrokeJoin.Round };
            canvas.DrawText(PossibleTag, at.X + 0.2f * ui, at.Y + r * 0.76f, SKTextAlign.Center, font, ink);
        }
    }

    // The "?" in a "??:??:??" extract's triangle: Bahnschrift at its boldest.
    private static readonly SKTypeface QuestionFace =
        SKTypeface.FromFamilyName("Bahnschrift", new SKFontStyle(SKFontStyleWeight.Bold, SKFontStyleWidth.SemiCondensed, SKFontStyleSlant.Upright)) ?? SKTypeface.Default;

    // A closed exit's outline and stroke: faint beside the solid ones.
    private const byte ClosedAlpha = 165;

    // The stroke through a closed exit, from upper left to lower right, a little past the triangle.
    private static (SKPoint From, SKPoint To) Strike(SKPoint at, float r) =>
        (new SKPoint(at.X - r * 1.05f, at.Y - r * 1.15f), new SKPoint(at.X + r * 1.05f, at.Y + r * 0.95f));

    // An extract on the player's list this raid is lit (owner, 2026-10-05: "highlighted better on the map so it can be
    // seen that they are active"): a steady glow in its own colour around the triangle. A glow, since a ring is a
    // pick's and a pulse the pointer's; steady once lit, since nothing moves for long on a second monitor.
    private const float ListedGlowReach = 2.8f;

    /// <param name="strength">1 lit; from 0 to a little more and back to 1 while the list just read lights it.</param>
    internal static void DrawListedGlow(SKCanvas canvas, ShownMarker m, float strength = 1)
    {
        if (strength <= 0)
            return;
        var radius = m.R * ListedGlowReach * (strength > 1 ? 1 + 0.3f * (strength - 1) : 1);
        var a = Math.Min(1, strength);
        using var shader = SKShader.CreateRadialGradient(m.At, radius,
            [m.Color.WithAlpha((byte)(210 * a)), m.Color.WithAlpha((byte)(120 * a)), m.Color.WithAlpha(0)], [0.3f, 0.55f, 1f], SKShaderTileMode.Clamp);
        using var paint = new SKPaint { Shader = shader, IsAntialias = true };
        canvas.DrawCircle(m.At, radius, paint);
    }

    // ---- the list just read: the extracts it names ring out, one after another (owner, 2026-10-14: "animate the
    // icons for a couple of seconds so they are visible pre-attentively when the exits are read") ----

    /// <summary>How far apart the extracts' turns are as a list just read reaches them, nearest you first.</summary>
    public static readonly TimeSpan ExitTurn = TimeSpan.FromMilliseconds(160);

    /// <summary>The turns a list read at once takes: past them, the rest take the last one together, so it stays short.</summary>
    public const int ExitTurns = 6;

    // A lit extract's echoes: its triangle's outline leaving it, three times; one for a "??:??:??" one.
    private static readonly double[] ListedEchoes = [0, 0.5, 1.0];
    private static readonly double[] UnsureEchoes = [0];
    private const double EchoLength = 1.1;

    /// <summary>How long an extract rings out from its turn: a lit one's three echoes, a "??:??:??" one's one.</summary>
    public static TimeSpan RingLength(bool listed) => TimeSpan.FromSeconds((listed ? ListedEchoes : UnsureEchoes)[^1] + EchoLength);

    /// <summary>
    /// Seconds since this extract's turn came as a list just read reached it (negative before it), or null when it
    /// isn't ringing: no list was read just now, animation effects are off, or its ring is over (<see
    /// cref="MapScene.RingExits"/>).
    /// </summary>
    internal static double? ArrivalOf(MapScene scene, MapMarker marker, DateTime now)
    {
        if (!scene.Pulse || !scene.ExitsRinging.TryGetValue(marker.Id, out var ring))
            return null;
        var t = (now - ring.At).TotalSeconds;
        return t < RingLength(ring.Listed).TotalSeconds ? t : null;
    }

    // The glow of a lit extract as the list reaches it: none before its turn, then swelling past its strength and
    // settling.
    private static float GlowAt(double? t) => t switch
    {
        null => 1,
        < 0 => 0,
        < 0.3 => (float)(1.6 * (1 - Math.Pow(1 - t.Value / 0.3, 3))),
        < 1.0 => (float)(1.6 - 0.6 * Eased((t.Value - 0.3) / 0.7)),
        _ => 1,
    };

    // The "?" of a "??:??:??" extract: none before its turn, then popping in a size and a half, and settling.
    private static float QuestionPop(double? t) => t switch
    {
        null => 1,
        < 0 => 0,
        < 0.35 => (float)(Math.Sin(Math.PI * 0.5 * t.Value / 0.35) * (1 + 0.5 * Math.Sin(Math.PI * t.Value / 0.35))),
        _ => 1,
    };

    private static double Eased(double t) => t < 0.5 ? 2 * t * t : 1 - Math.Pow(-2 * t + 2, 2) / 2;

    /// <summary>
    /// Under every symbol: the glow of the extracts on the player's list, and while a list just read arrives, their
    /// echoes: the triangle's own outline leaving it in its colour on a dark band, as a ping's rings leave the player
    /// and a completed quest's leave its places, in the shape that says "way out" (a pulse's round rings are the
    /// pointer's). Nothing moves with animation effects off: they are simply lit.
    /// </summary>
    private static void DrawExitsLit(SKCanvas canvas, MapScene scene, IReadOnlyList<ShownMarker> markers, float ui, DateTime now,
        Dictionary<ShownMarker, SymbolTrace>? traced)
    {
        foreach (var m in markers.Where(m => m.Listed || m.Unsure))
        {
            var t = ArrivalOf(scene, m.Marker, now);
            var trace = traced is null ? null : Traced(traced, m);
            if (trace is not null)
                trace.Arrival = t;
            if (m.Listed)
            {
                var glow = GlowAt(t);
                DrawListedGlow(canvas, m, glow);
                if (trace is not null)
                    trace.Glow = glow;
            }
            if (t is { } since)
            {
                foreach (var start in m.Listed ? ListedEchoes : UnsureEchoes)
                {
                    var p = (since - start) / EchoLength;
                    if (DrawEcho(canvas, m, p, ui))
                        trace?.EchoesDrawn.Add(p);
                }
            }
        }
    }

    // One echo of an extract's triangle, p of the way out (0 to 1); false when it is out of that range and isn't drawn.
    private static bool DrawEcho(SKCanvas canvas, ShownMarker m, double p, float ui)
    {
        if (p is < 0 or >= 1)
            return false;
        var eased = 1 - Math.Pow(1 - p, 3);
        var fade = (float)Math.Pow(1 - p, 1.5);
        var width = (float)(3.5 - 2 * p) * ui;
        using var echo = Triangle(m.At, m.R + (float)(3 + 24 * eased) * ui);
        using var band = new SKPaint
        {
            Color = Background.WithAlpha((byte)(150 * fade)), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width + 2.5f * ui,
            StrokeJoin = SKStrokeJoin.Round,
        };
        using var line = new SKPaint
        {
            Color = m.Color.WithAlpha((byte)(255 * fade)), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = width,
            StrokeJoin = SKStrokeJoin.Round,
        };
        canvas.DrawPath(echo, band);
        canvas.DrawPath(echo, line);
        return true;
    }

    // ---- the roll call: each extract the band names flies from its row to its place and lands as its ring starts
    // (owner, 2026-10-15, from the design panel: option A, "Roll call, then fly-out"; MapScene.CallOutExits) ----

    // Within this lean of the vertical (a fifth of the way across for the way along) the "upper side" of a flight's line
    // turns on which way it leans, and its end moves while the view zooms out: there the arc flattens toward the straight
    // line instead of swinging from one side of it to the other between two frames.
    private const float ArcUpright = 0.2f;

    /// <summary>
    /// Where a called extract's icon is <paramref name="p"/> of its flight's time (0 to 1) from <paramref name="from"/> (its
    /// row in the band) to <paramref name="to"/> (its symbol as drawn), and how large against its symbol, as the design
    /// panel drew it: a quadratic arc whose control point lies a fifth of the distance off the straight line on its upper
    /// side, eased in and out, growing from 0.8 to 1 with a slight lift halfway (0.22 more at the top).
    /// </summary>
    public static (SKPoint At, float Scale) FlightAt(SKPoint from, SKPoint to, double p)
    {
        p = Math.Clamp(p, 0, 1);
        var u = p < 0.5 ? 4 * p * p * p : 1 - Math.Pow(-2 * p + 2, 3) / 2;
        var d = to - from;
        var length = d.Length;
        // (dy, -dx) is the line's normal that points up where it runs right; leaning left, the other one does.
        var lean = length > 0 ? Math.Clamp(d.X / (ArcUpright * length), -1f, 1f) : 0;
        var control = new SKPoint(from.X + d.X / 2 + lean * d.Y / 5, from.Y + d.Y / 2 - lean * d.X / 5);
        var (a, b, c) = ((1 - u) * (1 - u), 2 * u * (1 - u), u * u);
        var at = new SKPoint((float)(a * from.X + b * control.X + c * to.X), (float)(a * from.Y + b * control.Y + c * to.Y));
        return (p >= 1 ? to : at, (float)(0.8 + 0.2 * u + 0.22 * Math.Sin(Math.PI * u)));
    }

    /// <summary>
    /// Over every symbol and under the player: the icons in the air from the roll call's band to their places. Each is its
    /// extract's own symbol (its kind's colour, the dark collar, no "?" yet), drawn along its arc toward the symbol as this
    /// frame draws it, which waits unlit until the icon lands on it and its ring starts (<see cref="ArrivalOf"/>). One whose
    /// place is still out of view flies toward where the place is, as the view zooms out to it. Nothing flies with
    /// animation effects off, or for one the list no longer lights or marks. While the season is on a bat carries each icon,
    /// and leaves as it lands (<see cref="MapScene.BatsCarry"/>).
    /// </summary>
    /// <returns>The trace's records of called extracts out of view, which the layout's symbols don't hold; null for none.</returns>
    private static List<SymbolTrace>? DrawFlights(SKCanvas canvas, Camera camera, MapScene scene, IReadOnlyList<ShownMarker> markers, float ui,
        DateTime now, Dictionary<ShownMarker, SymbolTrace>? traced)
    {
        if (!scene.Pulse || scene.ExitFlights.Count == 0)
            return null;
        List<SymbolTrace>? outOfView = null;
        foreach (var flight in scene.ExitFlights.Values.OrderBy(f => f.LiftOff).ThenBy(f => f.Turn))
        {
            var p = (now - flight.LiftOff) / MapScene.FlightLength;
            var id = flight.MarkerId;
            var leaving = scene.BatsCarry && p >= 1 && now - flight.Landing < MapScene.BatLeaves;
            if ((p is < 0 or >= 1 && !leaving) || scene.ExitsNotListed.Contains(id) || !(scene.ExitsListed.Contains(id) || scene.ExitsUnsure.Contains(id)))
                continue;
            var shown = markers.FirstOrDefault(m => m.Marker.Id == id);
            var inView = shown is not null;
            if (shown is null)
            {
                if (scene.Markers.FirstOrDefault(m => m.Id == id) is not { } marker)
                    continue;
                shown = Show(camera, scene, marker, ui);
            }
            if (leaving)
            {
                DrawBatLeaving(canvas, camera, flight, shown.At, (now - flight.Landing) / MapScene.BatLeaves, ui);
                continue;
            }
            var (at, scale) = FlightAt(new SKPoint(flight.FromX, flight.FromY), shown.At, p);
            if (scene.BatsCarry)
            {
                var bob = BatBob(flight, p) * ui;
                DrawExtract(canvas, scene, shown with { At = new SKPoint(at.X, at.Y + bob), R = shown.R * scale }, ui, now, null);
                DrawBatCarrying(canvas, flight, at, bob, FlightAt(new SKPoint(flight.FromX, flight.FromY), shown.At, Math.Min(1, p + 0.02)).At.X, p, ui);
            }
            else
            {
                DrawExtract(canvas, scene, shown with { At = at, R = shown.R * scale }, ui, now, null);
            }
            if (traced is null)
                continue;
            var trace = Traced(traced, shown);
            if (!inView)
            {
                trace.InView = false;
                trace.Look = shown.Unsure ? ExitLook.Unsure : ExitLook.Listed;
                trace.Arrival = ArrivalOf(scene, shown.Marker, now);
                (outOfView ??= []).Add(trace);
            }
            trace.Flight = p;
            trace.Flying = at;
            trace.FlightScale = scale;
        }
        return outOfView;
    }

    // ---- the season's carriers (owner, 2026-10-31: "change the animation to be one with cool bats flying"; from a panel the
    // same day; docs/DESIGN.md, "Halloween", *The bats*): the icon's flight is as it always is, a bat over it ----

    // DIPs: half the span of a bat carrying, its middle above the icon's, its legs.
    private const float BatCarrySpan = 32;
    private const float BatCarryAbove = 20;
    private const float BatLegTop = 10;
    private const float BatLegFoot = 6;
    private const float BatBobReach = 1.6f;

    // Beats a second, carrying and leaving; a bat leaving flaps a little faster.
    private const double BatCarryBeats = 7.5;
    private const double BatLeaveBeats = 9;

    // The farthest a bat carrying leans with its horizontal speed, and a bat leaving; its turn's share of a second on the beat,
    // so no two beat alike.
    private const float BatCarryTilt = 0.5f;
    private const float BatLeaveTilt = 0.42f;
    private const double BatTurnBeat = 0.13;

    // A bat leaving: half its span as it lets go, how far it climbs (DIPs, with its acceleration and evenly) and at least how
    // far it goes aside (the panel's 640 DIP; on a larger view, past the nearer edge).
    private const float BatLeaveSpan = 34;
    private const float BatLeaveAside = 640;
    private const float BatLeaveClimb = 300;
    private const float BatLeaveDrift = 60;
    private const float BatLeaveFrom = 22;

    // A bat's small bob at this point of its flight, in DIPs, with the icon it holds: none as it lifts off its row and as it
    // lands, so the flight starts and ends where it always does.
    private static float BatBob(ExitFlight flight, double p)
    {
        var beat = 2 * Math.PI * BatCarryBeats * p * MapScene.FlightLength.TotalSeconds + flight.Turn;
        return (float)(Math.Sin(beat) * BatBobReach * Math.Min(1, Math.Min(p, 1 - p) * 8));
    }

    // The bat over an icon in the air: its legs down to the icon, its lean from its horizontal speed.
    private static void DrawBatCarrying(SKCanvas canvas, ExitFlight flight, SKPoint at, float bob, float nextX, double p, float ui)
    {
        using var legs = new SKPaint { Color = Ink.WithAlpha(153), IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = ui };
        var (top, foot) = (at.Y + bob - BatLegTop * ui, at.Y + bob - BatLegFoot * ui);
        canvas.DrawLine(at.X - 3 * ui, top, at.X - 2 * ui, foot, legs);
        canvas.DrawLine(at.X + 3 * ui, top, at.X + 2 * ui, foot, legs);
        var tilt = Math.Clamp((nextX - at.X) / ui * 0.05f, -BatCarryTilt, BatCarryTilt);
        Bat.Draw(canvas, new SKPoint(at.X, at.Y + bob - BatCarryAbove * ui), BatCarrySpan, Bat.Raise(BatBeat(flight, p * MapScene.FlightLength.TotalSeconds, 0)), tilt, 1, ui);
    }

    // The bat that has let go, q of the way out (0 to 1): it accelerates to the nearer side and upward, flapping a little
    // faster, narrowing a quarter as it goes away, fading only in the last fifth.
    private static void DrawBatLeaving(SKCanvas canvas, Camera camera, ExitFlight flight, SKPoint landed, double q, float ui)
    {
        var e = (float)(q * q);
        var left = landed.X < camera.Viewport.Width / 2;
        var edge = left ? landed.X : camera.Viewport.Width - landed.X;
        var aside = Math.Max(BatLeaveAside * ui, edge + 2 * BatLeaveSpan * ui);
        var side = left ? -1 : 1;
        var x = landed.X + side * e * aside + (float)(Math.Sin(q * 7 + flight.Turn) * 8 * q) * ui;
        var y = landed.Y - (BatLeaveFrom + e * BatLeaveClimb + (float)q * BatLeaveDrift) * ui;
        // Into its lean over the first moments, not in a frame.
        var tilt = side * BatLeaveTilt * (float)Math.Min(1, q / 0.15);
        var alpha = 1 - (float)Math.Clamp((q - 0.8) / 0.2, 0, 1);
        var raise = Bat.Raise(BatBeat(flight, MapScene.FlightLength.TotalSeconds, q * MapScene.BatLeaves.TotalSeconds));
        Bat.Draw(canvas, new SKPoint(x, y), BatLeaveSpan * (1 - 0.25f * (float)q), raise, tilt, alpha, ui);
    }

    // Where a bat is on its beat, flying that long and then leaving that long: one beat on from the other, so its wings don't
    // jump as it lets go.
    private static double BatBeat(ExitFlight flight, double flying, double leaving) =>
        2 * Math.PI * (BatCarryBeats * (flying + flight.Turn * BatTurnBeat) + BatLeaveBeats * leaving);

    // A symbol's record in a developer's trace of the frame (Render), made by whichever drawing reaches it first.
    private static SymbolTrace Traced(Dictionary<ShownMarker, SymbolTrace> traced, ShownMarker shown)
    {
        if (!traced.TryGetValue(shown, out var trace))
            traced[shown] = trace = new SymbolTrace(shown);
        return trace;
    }
}
