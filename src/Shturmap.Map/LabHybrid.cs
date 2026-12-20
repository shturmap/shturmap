using System.Xml.Linq;
using Svg.Skia;
using SkiaSharp;

namespace Shturmap.Map;

/// <summary>
/// The Lab's floor as the community drawing on tarkov.dev's frame (<see cref="LabFit"/>): the drawing's floor rendered,
/// its colours put into the palette of the SVG maps (<see cref="TilePalette"/>), placed on the frame of the stitched
/// tiles by the floor's matrix, and the tiles, recoloured pixel by pixel, in the regions where the drawing lacks areas.
/// Steps as <c>tools/lab-fit</c> (render.py) makes them, so the picture is the one the fit was checked on.
/// </summary>
public static class LabHybrid
{
    /// <summary>
    /// A floor of the drawing, as render.py draws it: the floor's group only, without its arrows, the page's styles
    /// (the group's drop shadow) and the group's class, at the fit's render size.
    /// </summary>
    public static SKBitmap RenderDrawing(byte[] svg, LabFit fit, LabFloorFit floor)
    {
        using var input = new MemoryStream(svg);
        var doc = XDocument.Load(input);
        var root = doc.Root ?? throw new FormatException("Empty SVG.");
        foreach (var e in root.Elements().ToList())
        {
            if (e.Name.LocalName == "style" || (e.Name.LocalName == "g" && (string?)e.Attribute("id") != floor.Group))
                e.Remove();
        }
        var group = root.Elements().FirstOrDefault(e => e.Name.LocalName == "g") ?? throw new FormatException($"The drawing has no floor {floor.Group}.");
        group.Attribute("class")?.Remove();
        foreach (var arrows in group.Elements().Where(e => (string?)e.Attribute("id") == "Arrows").ToList())
            arrows.Remove();
        using var stream = new MemoryStream();
        doc.Save(stream);
        stream.Position = 0;
        using var svgPicture = new SKSvg();
        var picture = svgPicture.Load(stream) ?? throw new FormatException("SVG could not be drawn.");
        var cull = picture.CullRect;
        var bitmap = new SKBitmap(new SKImageInfo(fit.RenderWidth, fit.RenderHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.Scale(fit.RenderWidth / cull.Width, fit.RenderHeight / cull.Height);
            canvas.Translate(-cull.Left, -cull.Top);
            canvas.DrawPicture(picture);
        }
        return bitmap;
    }

    // The drawing's own paints (blue, yellow and pink rooms, red locks, cyan fixtures) put into the palette: by luma
    // (below 32 walls, below 72 dark floors, from 170 light floors, else floors); a tint (chroma above 20) between
    // luma 50 and 170 is a room's paint, so a floor; strong red a lock, as the dark floors; strong cyan water.
    public static SKColor RecolourDrawn(SKColor c)
    {
        float r = c.Red, g = c.Green, b = c.Blue;
        var luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
        var chroma = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        var colour = TilePalette.Floor;
        if (luma < 72)
            colour = TilePalette.Locked;
        if (luma < 32)
            colour = TilePalette.Building;
        if (luma >= 170)
            colour = TilePalette.Cement;
        if (chroma > 20 && luma >= 50 && luma < 170)
            colour = TilePalette.Floor;
        if (r > 150 && g < 45 && b < 45)
            colour = TilePalette.Locked;
        if (g > 150 && b > 150 && r < 80)
            colour = TilePalette.Water;
        return colour.WithAlpha(c.Alpha);
    }

    /// <summary>A tile's pixel put into the palette, pixel by pixel, keeping its alpha.</summary>
    public static SKColor RecolourTile(SKColor c) => TilePalette.Classify(c.WithAlpha(255)).WithAlpha(c.Alpha);

    /// <summary>The drawing's render, recoloured, placed on the frame: the frame's pixels (unpremultiplied).</summary>
    public static SKColor[] Place(SKBitmap drawing, LabFit fit, LabFloorFit floor)
    {
        using var recoloured = new SKBitmap(drawing.Info);
        var pixels = drawing.Pixels;
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = RecolourDrawn(pixels[i]);
        recoloured.Pixels = pixels;
        using var image = SKImage.FromBitmap(recoloured);
        using var frame = new SKBitmap(new SKImageInfo(fit.FrameWidth, fit.FrameHeight, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(frame))
        {
            canvas.Clear(SKColors.Transparent);
            canvas.SetMatrix(floor.Matrix);
            canvas.DrawImage(image, 0, 0, new SKSamplingOptions(SKFilterMode.Linear), null);
        }
        return frame.Pixels;
    }

    /// <summary>The frame's pixels inside any of the polygons (a pixel counts by its centre).</summary>
    public static bool[] Mask(IReadOnlyList<SKPoint[]> regions, int width, int height)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Alpha8, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = SKColors.White, IsAntialias = false, Style = SKPaintStyle.Fill };
            foreach (var polygon in regions)
            {
                using var path = new SKPath();
                path.AddPoly(polygon, close: true);
                canvas.DrawPath(path, paint);
            }
        }
        var bytes = bitmap.GetPixelSpan();
        var mask = new bool[width * height];
        for (var i = 0; i < mask.Length; i++)
            mask[i] = bytes[i] != 0;
        return mask;
    }

    /// <summary>
    /// The floor: the drawing placed on the frame, and inside the regions the tiles recoloured (also where a tile is
    /// empty: the drawing's own lines there are not the tiles' area).
    /// </summary>
    public static SKColor[] Compose(SKColor[] placedDrawing, SKColor[] tilePixels, bool[] mask)
    {
        var result = new SKColor[placedDrawing.Length];
        for (var i = 0; i < result.Length; i++)
            result[i] = mask[i] ? RecolourTile(tilePixels[i]) : placedDrawing[i];
        return result;
    }
}
