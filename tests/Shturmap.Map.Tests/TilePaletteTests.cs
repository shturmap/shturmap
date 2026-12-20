using SkiaSharp;
using Shturmap.Core.Maps;

namespace Shturmap.Map.Tests;

// The Lab's tiles in the community SVG maps' palette (owner, 2026-12-20; docs/DESIGN.md §4, "Map drawing", *Tile maps
// in the SVG maps' colours*).
public class TilePaletteTests
{
    private static SKColor Grey(byte v) => new(v, v, v);

    [Fact]
    public void Greys_at_the_lightness_stops_take_the_stops_palette_colours()
    {
        Assert.Equal(TilePalette.Building, TilePalette.Map(Grey(0)));
        Assert.Equal(TilePalette.Building, TilePalette.Map(Grey(30)));
        Assert.Equal(TilePalette.Locked, TilePalette.Map(Grey(76)));
        Assert.Equal(TilePalette.Floor, TilePalette.Map(Grey(128)));
        Assert.Equal(TilePalette.Cement, TilePalette.Map(Grey(200)));
        Assert.Equal(TilePalette.Cement, TilePalette.Map(Grey(255)));
    }

    [Fact]
    public void Between_two_stops_the_colours_are_blended_so_textures_dont_break_into_patches()
    {
        // Grey 102 lies halfway between the dark floors' stop (76) and the floors' (128).
        var mid = TilePalette.Map(Grey(102));
        Assert.InRange(mid.Red, 83, 84);
        Assert.InRange(mid.Green, 91, 93);
        Assert.InRange(mid.Blue, 101, 102);
        // From black to white the result never gets darker.
        var last = -1.0;
        for (var v = 0; v <= 255; v++)
        {
            var c = TilePalette.Map(Grey((byte)v));
            var luma = 0.2126 * c.Red + 0.7152 * c.Green + 0.0722 * c.Blue;
            Assert.True(luma >= last, $"grey {v}");
            last = luma;
        }
    }

    [Theory]
    [InlineData(40, 90, 190, "water")]
    [InlineData(20, 80, 50, "trees")]      // a dark green is still green: the hue band goes by chroma, not lightness
    [InlineData(60, 170, 70, "trees")]
    [InlineData(170, 110, 50, "wood")]
    [InlineData(150, 40, 40, "wood")]
    public void Colours_take_the_palette_colour_of_their_hue(byte r, byte g, byte b, string expected)
    {
        var want = expected switch { "water" => TilePalette.Water, "trees" => TilePalette.Trees, _ => TilePalette.Wood };
        Assert.Equal(want, TilePalette.Map(new SKColor(r, g, b)));
    }

    [Fact]
    public void A_faint_tint_stays_mostly_grey()
    {
        // Chroma 10, under the grey limit: the lightness stop's colour alone.
        Assert.Equal(TilePalette.Cement, TilePalette.Map(new SKColor(200, 203, 210)));
    }

    [Fact]
    public void Transparency_stays()
    {
        Assert.Equal(SKColors.Transparent, TilePalette.Map(SKColors.Transparent));
        Assert.Equal(TilePalette.Floor.WithAlpha(90), TilePalette.Map(Grey(128).WithAlpha(90)));
    }

    [Fact]
    public void Only_the_Lab_is_recoloured()
    {
        static MapDefinition Tiled(string key) => new() { Key = key, Transform = [1, 0, 1, 0], Bounds = new WorldBox(0, 0, 1, 1), TilePath = "x" };
        Assert.True(TilePalette.AppliesTo(Tiled("the-lab")));
        Assert.False(TilePalette.AppliesTo(Tiled("the-labyrinth")));
        Assert.False(TilePalette.AppliesTo(Tiled("icebreaker")));
    }

    // A small tile in four quarters: a wall, a floor, a blue and nothing (outside the render).
    private static byte[] QuarterTile()
    {
        using var bitmap = new SKBitmap(new SKImageInfo(64, 64, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint();
            paint.Color = Grey(30);
            canvas.DrawRect(0, 0, 32, 32, paint);
            paint.Color = Grey(128);
            canvas.DrawRect(32, 0, 32, 32, paint);
            paint.Color = new SKColor(40, 90, 190);
            canvas.DrawRect(0, 32, 32, 32, paint);
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static SKColor Pixel(SKImage image, int x, int y)
    {
        using var bitmap = SKBitmap.FromImage(image);
        return bitmap.GetPixel(x, y);
    }

    [Fact]
    public void A_tile_is_recoloured_pixel_by_pixel_and_keeps_its_size()
    {
        using var data = SKData.CreateCopy(QuarterTile());
        using var image = TilePalette.Recolour(data)!;
        Assert.Equal((64, 64), (image.Width, image.Height));
        Assert.Equal(TilePalette.Building, Pixel(image, 16, 16));
        Assert.Equal(TilePalette.Floor, Pixel(image, 48, 16));
        Assert.Equal(TilePalette.Water, Pixel(image, 16, 48));
        Assert.Equal(0, Pixel(image, 48, 48).Alpha);
    }

    [Fact]
    public void A_file_that_isnt_an_image_gives_nothing()
    {
        using var data = SKData.CreateCopy(new byte[] { 1, 2, 3 });
        Assert.Null(TilePalette.Recolour(data));
    }

    [Fact]
    public async Task The_Lab_s_tiles_are_recoloured_as_they_load_and_other_maps_tiles_are_not()
    {
        const string template = "https://assets.tarkov.dev/maps/test/base/{z}/{x}/{y}.png";
        static MapDefinition Map(string key) => new()
        {
            Key = key, Transform = [1, 0, 1, 0], Bounds = new WorldBox(0, 0, 64, -64), TilePath = template, TileSize = 64, MinZoom = 0, MaxZoom = 0,
        };
        var bounds = new MapRect(0, 0, 64, 64);
        var tile = QuarterTile();
        async Task<SKColor> Floor(string key)
        {
            using var tiles = new MapTiles(Map(key), (_, _) => Task.FromResult<byte[]?>(tile));
            await tiles.LoadAsync(template, bounds, bounds, 1);
            var color = SKColors.Empty;
            tiles.Draw(template, bounds, bounds, 1, (image, _, _) => color = Pixel(image, 48, 16));
            return color;
        }

        // Both then go through the artwork's own treatment, as an SVG map's colours do.
        static SKColor Treated(SKColor c)
        {
            using var surface = SKSurface.Create(new SKImageInfo(1, 1, SKColorType.Rgba8888, SKAlphaType.Premul));
            using var paint = new SKPaint { Color = c, ColorFilter = ArtworkColors.Filter };
            surface.Canvas.DrawRect(0, 0, 1, 1, paint);
            using var image = surface.Snapshot();
            return Pixel(image, 0, 0);
        }

        Assert.Equal(Treated(TilePalette.Floor), await Floor("the-lab"));
        Assert.Equal(Treated(Grey(128)), await Floor("test"));
    }
}
