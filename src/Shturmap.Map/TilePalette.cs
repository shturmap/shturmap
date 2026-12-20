using SkiaSharp;
using Shturmap.Core.Maps;

namespace Shturmap.Map;

/// <summary>
/// Recolours a tile render to the palette of the community SVG maps, so a map tarkov.dev publishes only as tiles looks
/// like the maps drawn from SVG (owner, 2026-12-20; docs/DESIGN.md §4, "Map drawing", *Tile maps in the SVG maps'
/// colours*). Only each pixel's colour changes, by a fixed rule of its lightness and hue, so the geometry and placement
/// stay tarkov.dev's exactly, whatever tiles it serves. Applied once per tile as it is decoded (<see cref="MapTiles"/>),
/// before the artwork's own treatment (<see cref="ArtworkColors"/>), as an SVG map's colours go through it.
/// </summary>
public static class TilePalette
{
    /// <summary>The maps (<see cref="MapDefinition.Key"/>) whose tiles are recoloured; others keep the render's colours.</summary>
    public static IReadOnlySet<string> Maps { get; } = new HashSet<string>(StringComparer.Ordinal) { "the-lab" };

    public static bool AppliesTo(MapDefinition definition) => Maps.Contains(definition.Key);

    // The palette: fills of style_common.css in github.com/the-hideout/tarkov-dev-svg-maps at commit c61a7eec7e62
    // (2024-01-30), by class. Read once; the file isn't shipped or downloaded.

    /// <summary><c>.building</c>: walls and the darkest parts.</summary>
    public static readonly SKColor Building = new(0x1a, 0x26, 0x32);

    /// <summary><c>.locked</c>: dark floors (corridors, carpets, the technical level's concrete).</summary>
    public static readonly SKColor Locked = new(0x37, 0x41, 0x4c);

    /// <summary><c>.floor</c>: the rooms' floors.</summary>
    public static readonly SKColor Floor = new(0x70, 0x77, 0x7f);

    /// <summary><c>.cement</c>: the lightest parts.</summary>
    public static readonly SKColor Cement = new(0xc6, 0xc2, 0xc2);

    /// <summary><c>.water</c>: blues.</summary>
    public static readonly SKColor Water = new(0x4a, 0x6b, 0x96);

    /// <summary><c>.trees</c>: greens (the plants).</summary>
    public static readonly SKColor Trees = new(0x14, 0x40, 0x43);

    /// <summary><c>.wood</c>: browns, oranges and reds.</summary>
    public static readonly SKColor Wood = new(0x59, 0x37, 0x00);

    // The lightness stops, on the pixel's Rec. 709 luma (0–255): Building at WallAt and below, Locked at DarkFloorAt,
    // Floor at FloorAt, Cement at CementAt and above, and between two stops a straight blend of their colours, so a
    // texture doesn't break into patches of one colour and the next. Picked from the Lab's tiles: their walls and
    // shadows lie below 50, the dark floors around 64–96, the rooms' floors around 112–144, light props above 160.
    public const float WallAt = 32;
    public const float DarkFloorAt = 76;
    public const float FloorAt = 128;
    public const float CementAt = 184;

    // The hue bands, on the pixel's chroma (its largest channel less its smallest, 0–255): grey (the lightness stops'
    // colour) up to GreyChroma, the hue's colour from FullChroma, blended between. The hue is the largest channel:
    // blue Water, green Trees, red Wood.
    public const float GreyChroma = 20;
    public const float FullChroma = 44;

    /// <summary>The palette colour of one pixel of a tile (unpremultiplied); its alpha stays.</summary>
    public static SKColor Map(SKColor c)
    {
        if (c.Alpha == 0)
            return c;
        float r = c.Red, g = c.Green, b = c.Blue;
        var luma = 0.2126f * r + 0.7152f * g + 0.0722f * b;
        var grey = luma < DarkFloorAt ? Mix(Building, Locked, Between(luma, WallAt, DarkFloorAt))
            : luma < FloorAt ? Mix(Locked, Floor, Between(luma, DarkFloorAt, FloorAt))
            : Mix(Floor, Cement, Between(luma, FloorAt, CementAt));
        var chroma = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        var hue = b >= r && b >= g ? Water : g >= r ? Trees : Wood;
        var mixed = Mix(grey, hue, Math.Clamp((chroma - GreyChroma) / (FullChroma - GreyChroma), 0, 1));
        return mixed.WithAlpha(c.Alpha);
    }

    // Each pixel is mapped from the mean colour of the pixels around it, SmoothRadius either way (the render's own
    // pixels, those with any alpha): the render's fine texture (grime, cables, scattered props) would otherwise
    // speckle in the palette's colours, where the SVG maps are flat.
    public const int SmoothRadius = 2;

    /// <summary>Decodes a tile and recolours it (<see cref="Map"/> of each pixel's surroundings); null when the file
    /// isn't an image.</summary>
    public static SKImage? Recolour(SKData encoded)
    {
        using var bitmap = SKBitmap.Decode(encoded);
        if (bitmap is null)
            return null;
        var pixels = bitmap.Pixels;
        int w = bitmap.Width, h = bitmap.Height, stride = w + 1;
        // Summed-area tables of red, green, blue and the count of pixels with alpha.
        var sums = new long[4][];
        for (var k = 0; k < 4; k++)
            sums[k] = new long[stride * (h + 1)];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var c = pixels[y * w + x];
                var on = c.Alpha > 0;
                long[] add = [on ? c.Red : 0, on ? c.Green : 0, on ? c.Blue : 0, on ? 1 : 0];
                var at = (y + 1) * stride + x + 1;
                for (var k = 0; k < 4; k++)
                    sums[k][at] = add[k] + sums[k][at - 1] + sums[k][at - stride] - sums[k][at - stride - 1];
            }
        }
        var mapped = new SKColor[pixels.Length];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var c = pixels[y * w + x];
                if (c.Alpha == 0)
                {
                    mapped[y * w + x] = c;
                    continue;
                }
                int x0 = Math.Max(0, x - SmoothRadius), x1 = Math.Min(w, x + SmoothRadius + 1);
                int y0 = Math.Max(0, y - SmoothRadius), y1 = Math.Min(h, y + SmoothRadius + 1);
                long Box(long[] s) => s[y1 * stride + x1] - s[y0 * stride + x1] - s[y1 * stride + x0] + s[y0 * stride + x0];
                var n = Box(sums[3]);
                var mean = new SKColor((byte)(Box(sums[0]) / n), (byte)(Box(sums[1]) / n), (byte)(Box(sums[2]) / n), c.Alpha);
                mapped[y * w + x] = Map(mean);
            }
        }
        bitmap.Pixels = mapped;
        return SKImage.FromBitmap(bitmap);
    }

    private static float Between(float luma, float from, float to) => Math.Clamp((luma - from) / (to - from), 0, 1);

    private static SKColor Mix(SKColor from, SKColor to, float t) => t <= 0 ? from : t >= 1 ? to : new SKColor(
        (byte)Math.Round(from.Red + (to.Red - from.Red) * t),
        (byte)Math.Round(from.Green + (to.Green - from.Green) * t),
        (byte)Math.Round(from.Blue + (to.Blue - from.Blue) * t));
}
