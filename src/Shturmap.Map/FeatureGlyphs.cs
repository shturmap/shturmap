using SkiaSharp;

namespace Shturmap.Map;

/// <summary>A feature's picture on What's New's card, where no map symbol says it (owner, 2026-10-27, D4 B).</summary>
public enum FeatureGlyph
{
    /// <summary>The stash desk: a few of its cells, the keep notch in one corner, their figures.</summary>
    Desk,

    /// <summary>Dailies and weeklies: a stopwatch in a frame, as the operational glyphs are framed.</summary>
    Tasks,

    /// <summary>Text size: a small and a large "A".</summary>
    TextSize,

    /// <summary>The in-raid glance: its plate, a band between two amber hairlines, its total and its cells.</summary>
    Glance,

    /// <summary>The squad grid: its lines and the player's dot in a square.</summary>
    Grid,

    /// <summary>The desk's newest look in front (0.7.1): one region's cells full, with their figures, an earlier one's
    /// beside it faint and without them.</summary>
    DeskLook,

    /// <summary>The prices with their age (0.7.1): a cell's amber price figure and a small clock.</summary>
    Prices,

    /// <summary>The grid under the pointer (0.7.1): a square of the grid lit, its ninth more, the pointer's arrow on it.</summary>
    GridPointer,

    /// <summary>Halloween (0.7.3): a bat carrying an extract's triangle, as the roll call flies it in the season.</summary>
    Halloween,

    /// <summary>Screenshot taps (0.8.0): the taps' plate's pips, two amber and one outlined, beside a view inside a larger
    /// one, the player's dot in both.</summary>
    Taps,

    /// <summary>Feedback while a screenshot is read (0.8.0): the desk's cells, two read with their figures, two still the
    /// screenshot's outlines under the sweep's band.</summary>
    Reading,

    /// <summary>The Quests view (0.9.0-beta.1): a search field with its magnifier above a quest's line as a small graph.</summary>
    Quests,

    /// <summary>One quest's details everywhere (0.9.0-beta.1): the pane at the right, its title, lines and a picture.</summary>
    Pane,

    /// <summary>Story progress (0.9.0-beta.1): chapter chips, one lit, above parts done and active.</summary>
    Story,

    /// <summary>The Lab's map (0.9.0-beta.1): two floors, their areas in the maps' flat colours and dark walls.</summary>
    Lab,

    /// <summary>The optional keys (0.9.0-beta.1): two key caps with an arrow up and an arrow down.</summary>
    Hotkeys,

    /// <summary>The quests through a raid (0.9.0-beta.2): marked rows at the left, the next quest's pane at the right, a line
    /// from the player's dot to its place between them.</summary>
    RaidQuests,

    /// <summary>A story chapter's endings (0.9.0-beta.2): a decision's diamond, its two ways, an ending open and one closed.</summary>
    Endings,
}

/// <summary>The plates of 0.9.0's betas' previews (<see cref="FeatureGlyphs.Plate"/>).</summary>
public enum PlatePicture
{
    /// <summary>A search with its suggestions and a quest's line as a graph.</summary>
    Quests,

    /// <summary>A quest's pane: head, brief, objectives with pictures.</summary>
    Pane,

    /// <summary>Chapter chips and a chapter's parts, done and active.</summary>
    Story,

    /// <summary>Three optional key combinations with their actions.</summary>
    Hotkeys,

    /// <summary>A raid's quests by distance, two marked, and the next one's pane beside them.</summary>
    RaidQuests,

    /// <summary>A decision with its two answers and the three endings they lead to, one of them closed.</summary>
    Endings,
}

/// <summary>
/// What's New's pictures for features from 0.7.0 on (owner, 2026-10-27, D4 B: "each feature should have a icon and a appropriate
/// picture or even animation"; docs/DESIGN.md §4, *What's New*): drawn by the app in the design system's colours, at the
/// card's 56×34 picture place, never a bundled image (§3). And the text size preview's plate: the same lines drawn at each
/// step's size, side by side, so the window's own text size never changes under the pointer.
/// </summary>
public static class FeatureGlyphs
{
    /// <summary>The card's picture place, in DIP.</summary>
    public const float Width = 56, Height = 34;

    /// <summary>Draws one picture into a new bitmap, <paramref name="scale"/> device pixels per DIP, on a transparent ground.</summary>
    public static SKBitmap Draw(FeatureGlyph glyph, float scale)
    {
        var bitmap = new SKBitmap(new SKImageInfo((int)Math.Ceiling(Width * scale), (int)Math.Ceiling(Height * scale), SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        MapRenderer.DrawFeatureGlyph(canvas, glyph);
        return bitmap;
    }

    /// <summary>
    /// A plate of 0.9.0's betas' previews, drawn from made-up words the caller gives in the order the picture's drawing says
    /// (MapRenderer.DrawPlate): the app's own colours and type, no real names, no bundled image.
    /// </summary>
    public static SKBitmap Plate(PlatePicture picture, IReadOnlyList<string> words, float scale) => MapRenderer.DrawPlate(picture, words, scale);

    /// <summary>One step of the text size preview: its caption ("NORMAL") and the sizes its lines are drawn at, in DIP.</summary>
    public sealed record TextStepSample(string Caption, float Name, float Note, float Label);

    /// <summary>
    /// The text size preview's picture: for each step a panel with a quest's name, a muted line and a map label, each at the
    /// step's size, its caption under it, the panels side by side and top-aligned, so the larger text reads as larger.
    /// Words come from the caller (the data's names, the texts files).
    /// </summary>
    public static SKBitmap TextSizes(IReadOnlyList<TextStepSample> steps, string name, string note, string label, float scale) =>
        MapRenderer.DrawTextSizes(steps, name, note, label, scale);
}

public static partial class MapRenderer
{
    // A paint for a hairline or a stroke, and one for a fill, in a design system colour.
    private static SKPaint StrokeOf(SKColor color, float width, SKStrokeCap cap = SKStrokeCap.Butt) =>
        new() { Color = color, Style = SKPaintStyle.Stroke, StrokeWidth = width, StrokeCap = cap, IsAntialias = true };

    private static SKPaint FillOf(SKColor color) => new() { Color = color, Style = SKPaintStyle.Fill, IsAntialias = true };

    /// <summary>Draws a feature's picture in DIP on a canvas scaled to device pixels (<see cref="FeatureGlyphs.Draw"/>).</summary>
    internal static void DrawFeatureGlyph(SKCanvas canvas, FeatureGlyph glyph)
    {
        var lineStrong = Palette.Sk(Palette.LineStrong);
        var cell = Palette.Sk(Palette.Cell);
        switch (glyph)
        {
            case FeatureGlyph.Desk:
            {
                // Five cells of the desk's page, one of them two wide; the keep notch in the first's corner, the figures'
                // bands in amber, as the desk draws its prices.
                using var fill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                SKRect[] cells = [SKRect.Create(11.5f, 5.5f, 11, 11), SKRect.Create(22.5f, 5.5f, 11, 11), SKRect.Create(33.5f, 5.5f, 11, 11),
                    SKRect.Create(11.5f, 16.5f, 11, 11), SKRect.Create(22.5f, 16.5f, 22, 11)];
                foreach (var r in cells)
                {
                    canvas.DrawRect(r, fill);
                    canvas.DrawRect(r, edge);
                }
                using var notch = new SKPath();
                notch.MoveTo(12, 6);
                notch.LineTo(17, 6);
                notch.LineTo(12, 11);
                notch.Close();
                using var amber = FillOf(Amber);
                canvas.DrawPath(notch, amber);
                using var figure = StrokeOf(Amber, 1.6f);
                canvas.DrawLine(27, 8.5f, 32, 8.5f, figure);
                canvas.DrawLine(38, 8.5f, 43, 8.5f, figure);
                canvas.DrawLine(36, 19.5f, 43, 19.5f, figure);
                break;
            }
            case FeatureGlyph.Tasks:
            {
                // A stopwatch in a frame, as the operational tasks' glyphs stand framed on NEXT RAID's rows.
                using var frame = StrokeOf(lineStrong, 1);
                canvas.DrawRect(SKRect.Create(15.5f, 3.5f, 27, 27), frame);
                using var watch = StrokeOf(Amber, 1.6f, SKStrokeCap.Square);
                canvas.DrawCircle(29, 18.5f, 7.5f, watch);
                canvas.DrawLine(29, 18.5f, 29, 14, watch);
                canvas.DrawLine(26.5f, 7.5f, 31.5f, 7.5f, watch);
                canvas.DrawLine(29, 7.5f, 29, 11, watch);
                break;
            }
            case FeatureGlyph.TextSize:
            {
                // A small "A" and a large one in the app's type, a caret between them pointing up.
                using var ink = FillOf(Ink);
                using var small = new SKFont(TypefaceBold, 11);
                using var large = new SKFont(TypefaceBold, 27);
                canvas.DrawText("A", 12, 27, SKTextAlign.Left, small, ink);
                canvas.DrawText("A", 23, 29, SKTextAlign.Left, large, ink);
                using var caret = StrokeOf(Muted, 1.2f);
                using var path = new SKPath();
                path.MoveTo(19.5f, 9);
                path.LineTo(22.5f, 6);
                path.LineTo(25.5f, 9);
                canvas.DrawPath(path, caret);
                break;
            }
            case FeatureGlyph.Glance:
            {
                // The glance's plate: the ground at 90 % between two amber hairlines, its title (the word in ink, the total
                // in amber) and three of its cells with their figures.
                using var band = FillOf(Palette.Sk(Palette.Ground).WithAlpha(230));
                canvas.DrawRect(SKRect.Create(4, 5, 48, 24), band);
                using var hairline = StrokeOf(Amber, 1);
                canvas.DrawLine(4, 5.5f, 52, 5.5f, hairline);
                canvas.DrawLine(4, 28.5f, 52, 28.5f, hairline);
                using var word = StrokeOf(Ink, 2);
                canvas.DrawLine(8, 10.5f, 15, 10.5f, word);
                using var total = StrokeOf(Amber, 2);
                canvas.DrawLine(17, 10.5f, 27, 10.5f, total);
                using var fill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                for (var i = 0; i < 4; i++)
                {
                    var r = SKRect.Create(8.5f + i * 10, 14.5f, 10, 10);
                    canvas.DrawRect(r, fill);
                    canvas.DrawRect(r, edge);
                }
                using var figure = StrokeOf(Amber, 1.4f);
                canvas.DrawLine(11, 16.5f, 16, 16.5f, figure);
                canvas.DrawLine(31, 16.5f, 36, 16.5f, figure);
                break;
            }
            case FeatureGlyph.Grid:
            {
                // The grid's lines and the player's dot in a square, sand on a ground rim as the map draws the player.
                using var line = StrokeOf(lineStrong, 1);
                foreach (var x in new[] { 8.5f, 18.5f, 28.5f, 38.5f, 48.5f })
                    canvas.DrawLine(x, 2, x, 32, line);
                foreach (var y in new[] { 7.5f, 17.5f, 27.5f })
                    canvas.DrawLine(6, y, 51, y, line);
                using var rim = FillOf(Palette.Sk(Palette.Ground));
                using var body = FillOf(Player);
                canvas.DrawCircle(33.5f, 22.5f, 3.6f, rim);
                canvas.DrawCircle(33.5f, 22.5f, 2.4f, body);
                break;
            }
            case FeatureGlyph.DeskLook:
            {
                // Two regions under their heads: the newest look's at the left, its cells full with the keep notch and the
                // figures' amber bands; an earlier look's at the right, a step back as the desk draws it (its grid at 25 %,
                // no figure), its head whole.
                using var head = StrokeOf(Muted, 1.6f);
                canvas.DrawLine(6, 4.5f, 18, 4.5f, head);
                canvas.DrawLine(30, 4.5f, 46, 4.5f, head);
                using var fill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                using var faintFill = FillOf(cell.WithAlpha(64));
                using var faintEdge = StrokeOf(lineStrong.WithAlpha(64), 1);
                foreach (var (x, y) in new[] { (6.5f, 8.5f), (16.5f, 8.5f), (6.5f, 18.5f), (16.5f, 18.5f) })
                {
                    var r = SKRect.Create(x, y, 10, 10);
                    canvas.DrawRect(r, fill);
                    canvas.DrawRect(r, edge);
                }
                foreach (var r in new[] { SKRect.Create(30.5f, 8.5f, 10, 10), SKRect.Create(40.5f, 8.5f, 10, 10), SKRect.Create(30.5f, 18.5f, 20, 10) })
                {
                    canvas.DrawRect(r, faintFill);
                    canvas.DrawRect(r, faintEdge);
                }
                using var notchBuilder = new SKPathBuilder();
                notchBuilder.MoveTo(7, 9);
                notchBuilder.LineTo(11.5f, 9);
                notchBuilder.LineTo(7, 13.5f);
                notchBuilder.Close();
                using var notch = notchBuilder.Detach();
                using var amber = FillOf(Amber);
                canvas.DrawPath(notch, amber);
                using var figure = StrokeOf(Amber, 1.6f);
                canvas.DrawLine(19, 11, 24, 11, figure);
                canvas.DrawLine(9, 21, 14, 21, figure);
                canvas.DrawLine(19, 21, 24, 21, figure);
                break;
            }
            case FeatureGlyph.Prices:
            {
                // A cell with its price figure in amber, as the desk draws it, and beside it a small clock: how old it is.
                using var fill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                var r = SKRect.Create(7.5f, 6.5f, 24, 21);
                canvas.DrawRect(r, fill);
                canvas.DrawRect(r, edge);
                using var figure = StrokeOf(Amber, 2);
                canvas.DrawLine(10.5f, 10.5f, 22, 10.5f, figure);
                using var count = StrokeOf(Muted, 1.4f);
                canvas.DrawLine(10.5f, 23.5f, 15.5f, 23.5f, count);
                using var face = StrokeOf(Muted, 1.4f);
                canvas.DrawCircle(42, 17, 7.5f, face);
                using var hand = StrokeOf(Amber, 1.6f, SKStrokeCap.Round);
                canvas.DrawLine(42, 17, 42, 11.5f, hand);
                canvas.DrawLine(42, 17, 46, 19, hand);
                break;
            }
            case FeatureGlyph.GridPointer:
            {
                // The grid's lines, one square lit faintly and its ninth more, as the map lights them under the pointer, and
                // the pointer's arrow on the ninth, white on a dark rim as the tour draws it.
                using var square = FillOf(Ink.WithAlpha(46));
                canvas.DrawRect(new SKRect(29, 8, 38, 17), square);
                using var ninth = FillOf(Ink.WithAlpha(96));
                canvas.DrawRect(new SKRect(31.8f, 14, 35.2f, 17), ninth);
                using var line = StrokeOf(lineStrong, 1);
                foreach (var x in new[] { 8.5f, 18.5f, 28.5f, 38.5f, 48.5f })
                    canvas.DrawLine(x, 2, x, 32, line);
                foreach (var y in new[] { 7.5f, 17.5f, 27.5f })
                    canvas.DrawLine(6, y, 51, y, line);
                // The tour's drawn pointer's outline (MainWindow.TourPointerShape).
                using var arrowBuilder = new SKPathBuilder();
                arrowBuilder.MoveTo(0, 0);
                arrowBuilder.LineTo(0, 19);
                arrowBuilder.LineTo(4.6f, 14.6f);
                arrowBuilder.LineTo(7.9f, 21.6f);
                arrowBuilder.LineTo(10.6f, 20.4f);
                arrowBuilder.LineTo(7.4f, 13.5f);
                arrowBuilder.LineTo(13.6f, 13.5f);
                arrowBuilder.Close();
                using var arrow = arrowBuilder.Detach();
                canvas.Save();
                canvas.Translate(33.5f, 15.5f);
                canvas.Scale(0.72f);
                using var rim = StrokeOf(Palette.Sk(Palette.Ground), 1.6f);
                rim.StrokeJoin = SKStrokeJoin.Round;
                using var white = FillOf(SKColors.White);
                canvas.DrawPath(arrow, white);
                canvas.DrawPath(arrow, rim);
                canvas.Restore();
                break;
            }
            case FeatureGlyph.Halloween:
            {
                // A bat with an extract's triangle in its claws, as the roll call flies it (DrawBatCarrying, DrawExtract), its
                // wings a little raised: the triangle in the green of the player's extracts, on the ground's dark rim.
                using var legs = StrokeOf(Ink.WithAlpha(153), 1);
                canvas.DrawLine(25, 18, 26, 21.5f, legs);
                canvas.DrawLine(31, 18, 30, 21.5f, legs);
                using var triangleBuilder = new SKPathBuilder();
                triangleBuilder.MoveTo(28, 20);
                triangleBuilder.LineTo(33, 29);
                triangleBuilder.LineTo(23, 29);
                triangleBuilder.Close();
                using var triangle = triangleBuilder.Detach();
                using var green = FillOf(Green);
                canvas.DrawPath(triangle, green);
                using var rim = StrokeOf(Palette.Sk(Palette.Ground), 1.2f);
                canvas.DrawPath(triangle, rim);
                Bat.Draw(canvas, new SKPoint(28, 12.5f), 19, 0.3f, 0, 1, 1);
                break;
            }
            case FeatureGlyph.Taps:
            {
                // The taps' plate's pips (MainWindow.xaml, TapPlate): two taps lit in amber, the third outlined; beside them
                // the view a code moves to, a frame inside a larger one in amber, the player's dot in the middle of both.
                using var lit = FillOf(Amber);
                using var unlit = StrokeOf(lineStrong, 1);
                canvas.DrawRect(SKRect.Create(5, 14, 6, 6), lit);
                canvas.DrawRect(SKRect.Create(13, 14, 6, 6), lit);
                canvas.DrawRect(SKRect.Create(21.5f, 14.5f, 5, 5), unlit);
                using var outer = StrokeOf(lineStrong, 1);
                canvas.DrawRect(SKRect.Create(31.5f, 4.5f, 20, 25), outer);
                using var inner = StrokeOf(Amber, 1.4f);
                canvas.DrawRect(SKRect.Create(36.5f, 11, 10, 12), inner);
                using var rim = FillOf(Palette.Sk(Palette.Ground));
                using var body = FillOf(Player);
                canvas.DrawCircle(41.5f, 17, 3.2f, rim);
                canvas.DrawCircle(41.5f, 17, 2.1f, body);
                break;
            }
            case FeatureGlyph.Reading:
            {
                // Four of the desk's cells: two read, the cell's own look with the figures' amber bands, and two still the
                // screenshot's outlines, Raised in a Muted frame (DeskReadingRules.OutlineFill, OutlineFrame), with the
                // sweep's soft band of the ink's light over them.
                using var fill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                foreach (var r in new[] { SKRect.Create(6.5f, 5.5f, 11, 11), SKRect.Create(6.5f, 17.5f, 22, 11) })
                {
                    canvas.DrawRect(r, fill);
                    canvas.DrawRect(r, edge);
                }
                using var figure = StrokeOf(Amber, 1.6f);
                canvas.DrawLine(10, 8.5f, 15, 8.5f, figure);
                canvas.DrawLine(20, 20.5f, 26, 20.5f, figure);
                using var outlineFill = FillOf(Palette.Sk(Palette.Raised));
                using var outlineEdge = StrokeOf(Muted, 1);
                SKRect[] outlines = [SKRect.Create(18.5f, 5.5f, 11, 11), SKRect.Create(30.5f, 5.5f, 11, 23), SKRect.Create(42.5f, 5.5f, 8, 11)];
                foreach (var r in outlines)
                    canvas.DrawRect(r, outlineFill);
                using var band = new SKPaint
                {
                    IsAntialias = true,
                    Shader = SKShader.CreateLinearGradient(new SKPoint(29, 0), new SKPoint(47, 0),
                        [Ink.WithAlpha(0), Ink.WithAlpha(60), Ink.WithAlpha(0)], [0, 0.5f, 1], SKShaderTileMode.Clamp),
                };
                foreach (var r in outlines)
                    canvas.DrawRect(r, band);
                foreach (var r in outlines)
                    canvas.DrawRect(r, outlineEdge);
                break;
            }
            case FeatureGlyph.Quests:
            {
                // A search field with its magnifier, and under it a quest's line as a graph: one quest leading to two, which
                // lead to the last, lit in amber.
                var field = SKRect.Create(5.5f, 3.5f, 45, 9);
                using var fieldFill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                canvas.DrawRect(field, fieldFill);
                canvas.DrawRect(field, edge);
                using var glass = StrokeOf(Muted, 1.2f, SKStrokeCap.Round);
                canvas.DrawCircle(10.5f, 8, 2.2f, glass);
                canvas.DrawLine(12, 9.5f, 14, 11, glass);
                using var typed = StrokeOf(Ink, 1.4f);
                canvas.DrawLine(18, 8, 26, 8, typed);
                using var link = StrokeOf(lineStrong, 1);
                canvas.DrawLine(28, 19, 20, 22, link);
                canvas.DrawLine(28, 19, 36, 22, link);
                canvas.DrawLine(20, 25, 28, 28, link);
                canvas.DrawLine(36, 25, 28, 28, link);
                foreach (var r in new[] { SKRect.Create(24.5f, 15.5f, 7, 4), SKRect.Create(16.5f, 21.5f, 7, 4), SKRect.Create(32.5f, 21.5f, 7, 4) })
                {
                    canvas.DrawRect(r, fieldFill);
                    canvas.DrawRect(r, edge);
                }
                using var lit = StrokeOf(Amber, 1.4f);
                canvas.DrawRect(SKRect.Create(24.5f, 27.5f, 7, 4), fieldFill);
                canvas.DrawRect(SKRect.Create(24.5f, 27.5f, 7, 4), lit);
                break;
            }
            case FeatureGlyph.Pane:
            {
                // The pane at the right of a window: its head in amber, text lines, a picture with its mountain.
                using var pane = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                canvas.DrawRect(SKRect.Create(4.5f, 3.5f, 14, 27), edge);
                var box = SKRect.Create(22.5f, 3.5f, 29, 27);
                canvas.DrawRect(box, pane);
                canvas.DrawRect(box, edge);
                using var head = StrokeOf(Amber, 1.8f);
                canvas.DrawLine(26, 8, 40, 8, head);
                using var text = StrokeOf(Muted, 1.2f);
                canvas.DrawLine(26, 13, 47, 13, text);
                canvas.DrawLine(26, 16.5f, 43, 16.5f, text);
                var picture = SKRect.Create(26.5f, 20.5f, 21, 7);
                canvas.DrawRect(picture, edge);
                using var hill = StrokeOf(Ink.WithAlpha(180), 1.1f);
                canvas.DrawLine(29, 26.5f, 33, 22.5f, hill);
                canvas.DrawLine(33, 22.5f, 36.5f, 26.5f, hill);
                canvas.DrawLine(36.5f, 26.5f, 39, 24, hill);
                canvas.DrawLine(39, 24, 42, 26.5f, hill);
                break;
            }
            case FeatureGlyph.Story:
            {
                // Three chapter chips, the second lit in amber; under them three parts: two done, one active.
                using var edge = StrokeOf(lineStrong, 1);
                using var lit = StrokeOf(Amber, 1.4f);
                canvas.DrawRect(SKRect.Create(5.5f, 4.5f, 14, 7), edge);
                canvas.DrawRect(SKRect.Create(21.5f, 4.5f, 14, 7), lit);
                canvas.DrawRect(SKRect.Create(37.5f, 4.5f, 14, 7), edge);
                using var tick = StrokeOf(Green, 1.5f, SKStrokeCap.Round);
                using var text = StrokeOf(Muted, 1.2f);
                for (var i = 0; i < 2; i++)
                {
                    var y = 17.5f + i * 6;
                    canvas.DrawLine(6.5f, y, 8.5f, y + 2, tick);
                    canvas.DrawLine(8.5f, y + 2, 12, y - 2, tick);
                    canvas.DrawLine(16, y, 40, y, text);
                }
                using var active = FillOf(Amber);
                canvas.DrawCircle(9.5f, 29.5f, 2.2f, active);
                using var now = StrokeOf(Ink, 1.4f);
                canvas.DrawLine(16, 29.5f, 34, 29.5f, now);
                break;
            }
            case FeatureGlyph.Lab:
            {
                // Two floors one above the other as the flat drawing has them: areas in their colours, dark walls round.
                using var wall = StrokeOf(Palette.Sk(Palette.Ground), 1.6f);
                using var areaA = FillOf(Green.WithAlpha(110));
                using var areaB = FillOf(Amber.WithAlpha(110));
                using var areaC = FillOf(Muted.WithAlpha(110));
                foreach (var top in new[] { 4.5f, 18.5f })
                {
                    canvas.DrawRect(SKRect.Create(8, top, 12, 11), areaA);
                    canvas.DrawRect(SKRect.Create(20, top, 16, 11), areaB);
                    canvas.DrawRect(SKRect.Create(36, top, 12, 11), areaC);
                    canvas.DrawRect(SKRect.Create(8, top, 40, 11), wall);
                    canvas.DrawLine(20, top, 20, top + 11, wall);
                    canvas.DrawLine(36, top, 36, top + 11, wall);
                }
                using var rim = StrokeOf(lineStrong, 1);
                canvas.DrawRect(SKRect.Create(7.5f, 3.5f, 41, 13), rim);
                canvas.DrawRect(SKRect.Create(7.5f, 17.5f, 41, 13), rim);
                break;
            }
            case FeatureGlyph.Hotkeys:
            {
                // Two key caps, one with an arrow up (previous), one with an arrow down (next).
                using var capFill = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                using var arrow = StrokeOf(Amber, 1.6f, SKStrokeCap.Round);
                foreach (var (left, up) in new[] { (7.5f, true), (30.5f, false) })
                {
                    var key = SKRect.Create(left, 7.5f, 18, 18);
                    canvas.DrawRect(key, capFill);
                    canvas.DrawRect(key, edge);
                    canvas.DrawLine(left + 9, 12, left + 9, 21, arrow);
                    var tip = up ? 12 : 21;
                    var back = up ? 16 : 17;
                    canvas.DrawLine(left + 9, tip, left + 5.5f, back, arrow);
                    canvas.DrawLine(left + 9, tip, left + 12.5f, back, arrow);
                }
                break;
            }
            case FeatureGlyph.RaidQuests:
            {
                // The lists at the left, two rows marked; the player's dot with a dashed line to the next place; the pane at
                // the right, its head in the mark's colour.
                using var side = FillOf(cell);
                using var edge = StrokeOf(lineStrong, 1);
                using var text = StrokeOf(Muted, 1.2f);
                foreach (var box in new[] { SKRect.Create(4.5f, 3.5f, 15, 27), SKRect.Create(36.5f, 3.5f, 15, 27) })
                {
                    canvas.DrawRect(box, side);
                    canvas.DrawRect(box, edge);
                }
                for (var i = 0; i < 3; i++)
                {
                    var y = 9.5f + i * 7.5f;
                    canvas.DrawLine(9, y, 17, y, text);
                    if (i == 2)
                        continue;
                    using var mark = StrokeOf(PickColors[i], 1.8f);
                    canvas.DrawLine(6.5f, y - 2.5f, 6.5f, y + 2.5f, mark);
                }
                using var head = StrokeOf(PickColors[0], 1.8f);
                canvas.DrawLine(39, 9.5f, 47, 9.5f, head);
                canvas.DrawLine(39, 15, 49, 15, text);
                canvas.DrawLine(39, 19, 46, 19, text);
                using var way = StrokeOf(PickColors[0], 1.2f);
                way.PathEffect = SKPathEffect.CreateDash([2.4f, 1.8f], 0);
                canvas.DrawLine(24.5f, 24, 31.5f, 11, way);
                using var you = FillOf(Ink);
                canvas.DrawCircle(24, 25, 2.2f, you);
                using var place = FillOf(PickColors[0]);
                canvas.DrawCircle(32, 10, 2.2f, place);
                break;
            }
            case FeatureGlyph.Endings:
            {
                // A decision's diamond with two ways down: the one taken in amber to an open ending, the other faint to a closed one.
                using var edge = StrokeOf(lineStrong, 1);
                using var lit = StrokeOf(Amber, 1.4f);
                using var text = StrokeOf(Muted, 1.2f);
                using var decision = FillOf(Amber);
                PlateLines(canvas, edge, (28, 13), (28, 15.5f), (42.5f, 15.5f), (42.5f, 20));
                PlateLines(canvas, lit, (28, 13), (28, 15.5f), (13.5f, 15.5f), (13.5f, 20));
                using (var diamond = new SKPathBuilder())
                {
                    diamond.MoveTo(28, 2);
                    diamond.LineTo(33.5f, 7.5f);
                    diamond.LineTo(28, 13);
                    diamond.LineTo(22.5f, 7.5f);
                    diamond.Close();
                    using var path = diamond.Detach();
                    canvas.DrawPath(path, decision);
                }
                canvas.DrawRect(SKRect.Create(4.5f, 20.5f, 18, 10), lit);
                canvas.DrawRect(SKRect.Create(33.5f, 20.5f, 18, 10), edge);
                using var open = StrokeOf(Ink, 1.4f);
                canvas.DrawLine(8.5f, 25.5f, 18.5f, 25.5f, open);
                canvas.DrawLine(37.5f, 25.5f, 47.5f, 25.5f, text);
                break;
            }
        }
    }

    /// <summary>The text size preview's picture (<see cref="FeatureGlyphs.TextSizes"/>).</summary>
    internal static SKBitmap DrawTextSizes(IReadOnlyList<FeatureGlyphs.TextStepSample> steps, string name, string note, string label, float scale)
    {
        const float pad = 12, gap = 16, captionGap = 8, caption = 10;
        var fonts = steps.Select(s => (Name: new SKFont(TypefaceBold, s.Name), Note: new SKFont(Typeface, s.Note), Label: new SKFont(TypefaceBold, s.Label))).ToList();
        using var captionFont = new SKFont(TypefaceBold, caption);
        try
        {
            // Each panel as wide as its widest line, as high as its lines; the panels top-aligned, their captions under them.
            var panels = fonts.Select(f =>
            {
                var width = new[] { f.Name.MeasureText(name), f.Note.MeasureText(note), f.Label.MeasureText(label) }.Max() + 2 * pad;
                var height = pad + f.Name.Size * 1.25f + 4 + f.Note.Size * 1.3f + 10 + f.Label.Size * 1.25f + pad;
                return new SKSize(width, height);
            }).ToList();
            var tallest = panels.Max(p => p.Height);
            var widthAll = panels.Sum(p => p.Width) + gap * Math.Max(0, panels.Count - 1);
            var heightAll = tallest + captionGap + caption * 1.3f;
            var bitmap = new SKBitmap(new SKImageInfo((int)Math.Ceiling(widthAll * scale), (int)Math.Ceiling(heightAll * scale), SKColorType.Rgba8888, SKAlphaType.Premul));
            using var canvas = new SKCanvas(bitmap);
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(scale);
            using var ground = FillOf(Palette.Sk(Palette.Panel));
            using var edge = StrokeOf(Palette.Sk(Palette.LineStrong), 1);
            using var ink = FillOf(Ink);
            using var muted = FillOf(Muted);
            using var green = FillOf(Green);
            using var halo = new SKPaint { Color = Palette.Sk(Palette.Ground), Style = SKPaintStyle.Stroke, StrokeJoin = SKStrokeJoin.Round, IsAntialias = true };
            var x = 0f;
            for (var i = 0; i < panels.Count; i++)
            {
                var (size, font) = (panels[i], fonts[i]);
                var box = SKRect.Create(x + 0.5f, 0.5f, size.Width - 1, size.Height - 1);
                canvas.DrawRect(box, ground);
                canvas.DrawRect(box, edge);
                var y = pad + font.Name.Size;
                canvas.DrawText(name, x + pad, y, SKTextAlign.Left, font.Name, ink);
                y += font.Name.Size * 0.25f + 4 + font.Note.Size;
                canvas.DrawText(note, x + pad, y, SKTextAlign.Left, font.Note, muted);
                y += font.Note.Size * 0.3f + 10 + font.Label.Size;
                // A map label as the map writes it: on a halo of the ground, so it reads over the artwork.
                halo.StrokeWidth = Math.Max(2, font.Label.Size * 0.28f);
                canvas.DrawText(label, x + pad, y, SKTextAlign.Left, font.Label, halo);
                canvas.DrawText(label, x + pad, y, SKTextAlign.Left, font.Label, green);
                canvas.DrawText(steps[i].Caption, x, tallest + captionGap + caption, SKTextAlign.Left, captionFont, muted);
                x += size.Width + gap;
            }
            return bitmap;
        }
        finally
        {
            foreach (var f in fonts)
            {
                f.Name.Dispose();
                f.Note.Dispose();
                f.Label.Dispose();
            }
        }
    }
}
