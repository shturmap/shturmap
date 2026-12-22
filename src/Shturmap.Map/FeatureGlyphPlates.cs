using SkiaSharp;

namespace Shturmap.Map;

public static partial class MapRenderer
{
    // The plates of 0.9.0's betas' What's New previews (FeatureGlyphs.Plate): a still each, drawn from made-up words in the
    // design system's colours, as TextSizes is. The words come in the order each picture names.
    internal static SKBitmap DrawPlate(PlatePicture picture, IReadOnlyList<string> words, float scale)
    {
        var (width, height) = picture switch
        {
            PlatePicture.Quests => (330f, 190f),
            PlatePicture.Pane => (250f, 230f),
            PlatePicture.Story => (300f, 170f),
            PlatePicture.RaidQuests => (400f, 150f),
            PlatePicture.Endings => (330f, 184f),
            _ => (300f, 120f),
        };
        var bitmap = new SKBitmap(new SKImageInfo((int)Math.Ceiling(width * scale), (int)Math.Ceiling(height * scale), SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(bitmap);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        string W(int i) => i < words.Count ? words[i] : "";
        switch (picture)
        {
            case PlatePicture.Quests:
                DrawQuestsPlate(canvas, W);
                break;
            case PlatePicture.Pane:
                DrawPanePlate(canvas, W);
                break;
            case PlatePicture.Story:
                DrawStoryPlate(canvas, W);
                break;
            case PlatePicture.RaidQuests:
                DrawRaidQuestsPlate(canvas, W);
                break;
            case PlatePicture.Endings:
                DrawEndingsPlate(canvas, W);
                break;
            default:
                DrawHotkeysPlate(canvas, W);
                break;
        }
        return bitmap;
    }

    private static void PlateText(SKCanvas canvas, string text, float x, float y, float size, SKColor color, bool bold = false, SKTextAlign align = SKTextAlign.Left)
    {
        using var font = new SKFont(bold ? TypefaceBold : Typeface, size);
        using var paint = FillOf(color);
        canvas.DrawText(text, x, y, align, font, paint);
    }

    private static void PlateBox(SKCanvas canvas, SKRect box, SKColor fill, SKColor edge, float edgeWidth = 1)
    {
        using var f = FillOf(fill);
        using var e = StrokeOf(edge, edgeWidth);
        canvas.DrawRect(box, f);
        canvas.DrawRect(box, e);
    }

    // Words: 0 the typed letters, 1 to 3 the three suggestions' names, 4 to 6 their kinds (capitals), 7 to 10 the line's four
    // quests, from the first to the last, which is the one open.
    private static void DrawQuestsPlate(SKCanvas canvas, Func<int, string> w)
    {
        var panel = Palette.Sk(Palette.Panel);
        var line = Palette.Sk(Palette.LineStrong);
        var cell = Palette.Sk(Palette.Cell);
        PlateBox(canvas, SKRect.Create(0.5f, 0.5f, 329, 189), panel, line);
        // The search field and its suggestions.
        PlateBox(canvas, SKRect.Create(12.5f, 12.5f, 150, 24), cell, line);
        using (var glass = StrokeOf(Muted, 1.4f, SKStrokeCap.Round))
        {
            canvas.DrawCircle(24, 24, 4, glass);
            canvas.DrawLine(27, 27, 30, 30, glass);
        }
        PlateText(canvas, w(0), 38, 29, 12, Ink);
        for (var i = 0; i < 3; i++)
        {
            var top = 40.5f + i * 30;
            PlateBox(canvas, SKRect.Create(12.5f, top, 150, 28), i == 0 ? Palette.Sk(Palette.Raised) : cell, i == 0 ? Amber : line);
            PlateText(canvas, w(1 + i), 20, top + 17.5f, 12, Ink);
            PlateText(canvas, w(4 + i), 156, top + 16.5f, 9, Muted, bold: true, align: SKTextAlign.Right);
        }
        // The line of a quest as a goal graph, top to bottom: one quest leading to two, which lead to the last, open.
        (float X, float Y)[] nodes = [(247, 24), (206, 76), (288, 76), (247, 128)];
        using (var link = StrokeOf(line, 1.2f))
        {
            canvas.DrawLine(247, 38, 206, 66, link);
            canvas.DrawLine(247, 38, 288, 66, link);
            canvas.DrawLine(206, 90, 247, 118, link);
            canvas.DrawLine(288, 90, 247, 118, link);
        }
        for (var i = 0; i < nodes.Length; i++)
        {
            var (x, y) = nodes[i];
            var open = i == nodes.Length - 1;
            PlateBox(canvas, SKRect.Create(x - 36.5f, y - 14.5f, 73, 29), cell, open ? Amber : line, open ? 1.6f : 1);
            PlateText(canvas, w(7 + i), x, y + 4, 10.5f, open ? Ink : Muted, align: SKTextAlign.Center);
        }
    }

    // Words: 0 the quest's name, 1 where it belongs (capitals), 2 the brief's heading, 3 and 4 its two lines, 5 the objectives'
    // heading, 6 and 7 the two objectives.
    private static void DrawPanePlate(SKCanvas canvas, Func<int, string> w)
    {
        var panel = Palette.Sk(Palette.Panel);
        var line = Palette.Sk(Palette.LineStrong);
        var cell = Palette.Sk(Palette.Cell);
        PlateBox(canvas, SKRect.Create(0.5f, 0.5f, 249, 229), panel, line);
        PlateText(canvas, w(0), 14, 28, 15, Ink, bold: true);
        PlateText(canvas, w(1), 14, 44, 9.5f, Muted, bold: true);
        // The pane's ×.
        using (var cross = StrokeOf(Muted, 1.2f))
        {
            canvas.DrawLine(227, 17, 235, 25, cross);
            canvas.DrawLine(235, 17, 227, 25, cross);
        }
        PlateText(canvas, w(2), 14, 70, 9.5f, Muted, bold: true);
        PlateText(canvas, w(3), 14, 87, 11.5f, Ink);
        PlateText(canvas, w(4), 14, 103, 11.5f, Ink);
        PlateText(canvas, w(5), 14, 130, 9.5f, Muted, bold: true);
        for (var i = 0; i < 2; i++)
        {
            var top = 138.5f + i * 44;
            using var tick = StrokeOf(line, 1);
            canvas.DrawRect(SKRect.Create(14.5f, top + 6.5f, 10, 10), tick);
            PlateText(canvas, w(6 + i), 32, top + 15.5f, 11.5f, Ink);
            // The picture under the objective, the wiki's as a frame with a hill and a sun, made up.
            var frame = SKRect.Create(32.5f, top + 21, 62, 18);
            PlateBox(canvas, frame, cell, line);
            using var hill = StrokeOf(Ink.WithAlpha(150), 1.2f);
            canvas.DrawLine(36, top + 36, 50, top + 26, hill);
            canvas.DrawLine(50, top + 26, 62, top + 36, hill);
            canvas.DrawLine(62, top + 36, 70, top + 30, hill);
            canvas.DrawLine(70, top + 30, 80, top + 36, hill);
            using var sun = FillOf(Amber);
            canvas.DrawCircle(85, top + 27, 2.4f, sun);
        }
    }

    // Words: 0 the group's heading (capitals), 1 to 3 the chapters, 4 to 7 the chapter's parts, 8 to 11 their states (capitals):
    // the first two done, the third active, the fourth not read.
    private static void DrawStoryPlate(SKCanvas canvas, Func<int, string> w)
    {
        var panel = Palette.Sk(Palette.Panel);
        var line = Palette.Sk(Palette.LineStrong);
        var cell = Palette.Sk(Palette.Cell);
        PlateBox(canvas, SKRect.Create(0.5f, 0.5f, 299, 169), panel, line);
        PlateText(canvas, w(0), 14, 26, 9.5f, Muted, bold: true);
        var x = 14f;
        using (var font = new SKFont(Typeface, 11))
        {
            for (var i = 0; i < 3; i++)
            {
                var chip = font.MeasureText(w(1 + i)) + 18;
                PlateBox(canvas, SKRect.Create(x + 0.5f, 34.5f, chip, 22), cell, i == 1 ? Amber : line, i == 1 ? 1.6f : 1);
                PlateText(canvas, w(1 + i), x + chip / 2 + 0.5f, 49.5f, 11, i == 1 ? Ink : Muted, align: SKTextAlign.Center);
                x += chip + 8;
            }
        }
        for (var i = 0; i < 4; i++)
        {
            var y = 82f + i * 20;
            var state = i switch { 0 or 1 => Green, 2 => Amber, _ => Muted };
            if (i < 2)
            {
                using var tick = StrokeOf(Green, 1.7f, SKStrokeCap.Round);
                canvas.DrawLine(16, y - 4, 19.5f, y - 0.5f, tick);
                canvas.DrawLine(19.5f, y - 0.5f, 25, y - 7, tick);
            }
            else if (i == 2)
            {
                using var dot = FillOf(Amber);
                canvas.DrawCircle(20.5f, y - 4, 4, dot);
            }
            else
            {
                using var ring = StrokeOf(Muted, 1.2f);
                canvas.DrawCircle(20.5f, y - 4, 3.5f, ring);
            }
            PlateText(canvas, w(4 + i), 36, y, 12, i == 3 ? Muted : Ink);
            PlateText(canvas, w(8 + i), 286, y, 9, state, bold: true, align: SKTextAlign.Right);
        }
    }

    // Words: 0 to 5 the three quests by distance, each its name and its distance, the first two marked; 6 the pane's NEXT, 7 the
    // objectives' heading (capitals), 8 and 9 the next quest's two objectives.
    private static void DrawRaidQuestsPlate(SKCanvas canvas, Func<int, string> w)
    {
        var panel = Palette.Sk(Palette.Panel);
        var line = Palette.Sk(Palette.LineStrong);
        PlateBox(canvas, SKRect.Create(0.5f, 0.5f, 165, 149), panel, line);
        for (var i = 0; i < 3; i++)
        {
            var top = 14f + i * 42;
            if (i < 2)
            {
                using var tint = FillOf(PickColors[i].WithAlpha(0x1C));
                canvas.DrawRect(SKRect.Create(1, top, 164, 36), tint);
                using var bar = FillOf(PickColors[i]);
                canvas.DrawRect(SKRect.Create(1, top, 3, 36), bar);
            }
            PlateText(canvas, w(2 * i), 14, top + 22, 12.5f, Ink, bold: true);
            PlateText(canvas, w(2 * i + 1), 154, top + 22, 12, i < 2 ? PickColors[i] : Muted, bold: true, align: SKTextAlign.Right);
        }
        // The way from the player to the next quest's place, as the map draws it.
        using (var way = StrokeOf(PickColors[0], 1.4f))
        {
            way.PathEffect = SKPathEffect.CreateDash([5, 4], 0);
            canvas.DrawLine(180, 118, 200, 38, way);
        }
        using (var you = FillOf(Ink))
            canvas.DrawCircle(179, 122, 4, you);
        using (var place = FillOf(PickColors[0]))
            canvas.DrawCircle(201, 34, 4.5f, place);
        PlateBox(canvas, SKRect.Create(214.5f, 0.5f, 185, 149), panel, line);
        using (var tab = FillOf(PickColors[0]))
            canvas.DrawRect(SKRect.Create(215, 1, 3, 26), tab);
        PlateText(canvas, w(6), 228, 19, 9.5f, Amber, bold: true);
        PlateText(canvas, w(0), 228, 48, 15, Ink, bold: true);
        PlateText(canvas, w(7), 228, 74, 9.5f, Muted, bold: true);
        for (var i = 0; i < 2; i++)
        {
            var y = 96f + i * 26;
            using var tick = StrokeOf(line, 1);
            canvas.DrawRect(SKRect.Create(228.5f, y - 9.5f, 10, 10), tick);
            PlateText(canvas, w(8 + i), 246, y, 11.5f, Ink);
        }
    }

    private static void PlateLines(SKCanvas canvas, SKPaint paint, params (float X, float Y)[] points)
    {
        for (var i = 1; i < points.Length; i++)
            canvas.DrawLine(points[i - 1].X, points[i - 1].Y, points[i].X, points[i].Y, paint);
    }

    // Words: 0 the decision, 1 and 2 its answers, the first given; 3 to 5 the endings, the first two of the first answer, 6 what
    // an open ending says, 7 what a closed one does.
    private static void DrawEndingsPlate(SKCanvas canvas, Func<int, string> w)
    {
        var panel = Palette.Sk(Palette.Panel);
        var line = Palette.Sk(Palette.LineStrong);
        var cell = Palette.Sk(Palette.Cell);
        PlateBox(canvas, SKRect.Create(0.5f, 0.5f, 329, 183), panel, line);
        using (var rest = StrokeOf(line, 1.2f))
            PlateLines(canvas, rest, (165, 44), (165, 54), (268, 54), (268, 64), (268, 120));
        using (var way = StrokeOf(Amber, 1.4f))
        {
            PlateLines(canvas, way, (165, 44), (165, 54), (113, 54), (113, 110), (62, 110), (62, 120));
            PlateLines(canvas, way, (113, 110), (164, 110), (164, 120));
        }
        PlateBox(canvas, SKRect.Create(95.5f, 12.5f, 139, 32), Palette.Sk(Palette.Raised), line);
        using (var mark = FillOf(Amber))
        {
            canvas.Save();
            canvas.Translate(113, 28.5f);
            canvas.RotateDegrees(45);
            canvas.DrawRect(SKRect.Create(-5, -5, 10, 10), mark);
            canvas.Restore();
        }
        PlateText(canvas, w(0), 128, 33, 12.5f, Ink, bold: true);
        PlateBox(canvas, SKRect.Create(14.5f, 64.5f, 197, 32), cell, Amber, 1.6f);
        PlateText(canvas, w(1), 26, 85, 12, Ink, bold: true);
        PlateBox(canvas, SKRect.Create(220.5f, 64.5f, 95, 32), cell, line);
        PlateText(canvas, w(2), 232, 85, 12, Muted, bold: true);
        for (var i = 0; i < 3; i++)
        {
            var left = 14.5f + i * 103;
            var open = i < 2;
            PlateBox(canvas, SKRect.Create(left, 120.5f, open ? 94 : 95, 50), cell, open ? Amber : line);
            PlateText(canvas, w(3 + i), left + 11.5f, 142, 13, open ? Ink : Muted, bold: true);
            PlateText(canvas, open ? w(6) : w(7), left + 11.5f, 159, 11, open ? Amber : Muted);
        }
    }

    // Words: 0 the heading (capitals), 1 to 3 the key combinations, 4 to 6 their actions.
    private static void DrawHotkeysPlate(SKCanvas canvas, Func<int, string> w)
    {
        var panel = Palette.Sk(Palette.Panel);
        var line = Palette.Sk(Palette.LineStrong);
        var cell = Palette.Sk(Palette.Cell);
        PlateBox(canvas, SKRect.Create(0.5f, 0.5f, 299, 119), panel, line);
        PlateText(canvas, w(0), 14, 26, 9.5f, Muted, bold: true);
        for (var i = 0; i < 3; i++)
        {
            var top = 36.5f + i * 27;
            PlateBox(canvas, SKRect.Create(14.5f, top, 104, 21), cell, line);
            PlateText(canvas, w(1 + i), 66.5f, top + 15, 11, Ink, bold: true, align: SKTextAlign.Center);
            PlateText(canvas, w(4 + i), 132, top + 15, 12, Ink);
        }
    }
}
