using SkiaSharp;
using Shturmap.Core.Maps;

namespace Shturmap.Map.Tests;

// The Lab's tiles drawn flat in the community SVG maps' palette (owner, 2026-12-20; docs/DESIGN.md §4, "Map drawing",
// *Tile maps in the SVG maps' colours*).
public class TilePaletteTests
{
    private static SKColor Grey(byte v) => new(v, v, v);

    private static readonly SKColor FloorGrey = Grey(128);
    private static readonly SKColor LightGrey = Grey(200);
    private static readonly SKColor DarkGrey = Grey(80);
    private static readonly SKColor WallBlack = Grey(20);

    // A picture to flatten, outside (transparent) unless painted.
    private sealed class Picture(int width, int height)
    {
        public readonly SKColor[] Pixels = new SKColor[width * height];

        public Picture Fill(int x, int y, int w, int h, SKColor color)
        {
            for (var yy = y; yy < y + h; yy++)
                for (var xx = x; xx < x + w; xx++)
                    Pixels[yy * width + xx] = color;
            return this;
        }

        public SKColor[] Flat() => TilePalette.Flatten(Pixels, width, height);

        public SKColor At(SKColor[] flat, int x, int y) => flat[y * width + x];
    }

    [Theory]
    [InlineData(20, 20, 20, "building")]
    [InlineData(80, 80, 80, "locked")]
    [InlineData(128, 128, 128, "floor")]
    [InlineData(125, 128, 135, "floor")]     // a faint tint is still grey
    [InlineData(200, 200, 200, "cement")]
    [InlineData(40, 90, 190, "water")]
    [InlineData(20, 80, 50, "trees")]
    [InlineData(170, 110, 50, "wood")]
    public void Sample_colours_take_their_class_colour(byte r, byte g, byte b, string expected)
    {
        var want = expected switch
        {
            "building" => TilePalette.Building, "locked" => TilePalette.Locked, "floor" => TilePalette.Floor,
            "cement" => TilePalette.Cement, "water" => TilePalette.Water, "trees" => TilePalette.Trees, _ => TilePalette.Wood,
        };
        Assert.Equal(want, TilePalette.Classify(new SKColor(r, g, b)));
        Assert.Equal(SKColors.Transparent, TilePalette.Classify(new SKColor(r, g, b, 0)));
    }

    [Fact]
    public void A_room_with_furniture_becomes_one_colour_with_a_dark_edge()
    {
        // A 120 × 80 floor with desks, a crate, a blue bin and a black cabinet on it.
        var room = new Picture(140, 100).Fill(10, 10, 120, 80, FloorGrey)
            .Fill(25, 20, 12, 6, DarkGrey).Fill(60, 30, 6, 6, LightGrey).Fill(90, 60, 5, 5, new SKColor(40, 90, 190))
            .Fill(40, 60, 8, 8, WallBlack).Fill(100, 20, 10, 4, new SKColor(170, 110, 50));
        var flat = room.Flat();
        for (var y = 11; y < 89; y++)
            for (var x = 11; x < 129; x++)
                Assert.True(room.At(flat, x, y) == TilePalette.Floor, $"{x},{y}: {room.At(flat, x, y)}");
        Assert.Equal(TilePalette.Building, room.At(flat, 10, 50));    // the room's edge
        Assert.Equal(TilePalette.Building, room.At(flat, 70, 89));
        Assert.Equal(0, room.At(flat, 5, 5).Alpha);                   // outside stays outside
    }

    [Fact]
    public void A_thin_wall_survives()
    {
        // A 2 px wall down the middle of a long room, a doorway left in it.
        var room = new Picture(160, 80).Fill(0, 0, 160, 80, FloorGrey).Fill(80, 0, 2, 30, WallBlack).Fill(80, 45, 2, 35, WallBlack);
        var flat = room.Flat();
        foreach (var y in new[] { 5, 20, 50, 70 })
        {
            Assert.Equal(TilePalette.Building, room.At(flat, 80, y));
            Assert.Equal(TilePalette.Building, room.At(flat, 81, y));
            Assert.Equal(TilePalette.Floor, room.At(flat, 78, y));
            Assert.Equal(TilePalette.Floor, room.At(flat, 84, y));
        }
        Assert.Equal(TilePalette.Floor, room.At(flat, 80, 38));       // the doorway
    }

    [Fact]
    public void Two_small_rooms_separated_by_a_wall_stay_separate()
    {
        // Two closets of 24 × 24 px (3.6 m), a light one and a dark one, a 2 px wall between them, beside a big hall.
        var plan = new Picture(200, 60).Fill(0, 0, 200, 60, FloorGrey)
            .Fill(10, 10, 24, 24, LightGrey).Fill(34, 10, 2, 24, WallBlack).Fill(36, 10, 24, 24, DarkGrey)
            .Fill(8, 8, 54, 2, WallBlack).Fill(8, 34, 54, 2, WallBlack).Fill(8, 8, 2, 28, WallBlack).Fill(60, 8, 2, 28, WallBlack);
        var flat = plan.Flat();
        Assert.Equal(TilePalette.Cement, plan.At(flat, 20, 22));
        Assert.Equal(TilePalette.Locked, plan.At(flat, 48, 22));
        Assert.Equal(TilePalette.Building, plan.At(flat, 34, 22));
        Assert.Equal(TilePalette.Building, plan.At(flat, 35, 22));
        Assert.Equal(TilePalette.Floor, plan.At(flat, 120, 30));
    }

    [Fact]
    public void Only_the_Lab_is_drawn_flat()
    {
        static MapDefinition Tiled(string key) => new() { Key = key, Transform = [1, 0, 1, 0], Bounds = new WorldBox(0, 0, 1, 1), TilePath = "x" };
        Assert.True(TilePalette.AppliesTo(Tiled("the-lab")));
        Assert.False(TilePalette.AppliesTo(Tiled("the-labyrinth")));
        Assert.False(TilePalette.AppliesTo(Tiled("icebreaker")));
    }

    // ---- through MapTiles: a floor is flattened whole, so its tiles agree at their borders

    private const string Template = "https://assets.tarkov.dev/maps/test/1st/{z}/{x}/{y}.png";
    private const int Px = 64;

    // Two tiles side by side at the flat zoom (tile size 256: 32 map units each): one room across both, its floor
    // bare on the left and crowded with dark furniture on the right, so a room's colour decided per tile would differ.
    private static MapDefinition Map(string key) => new()
    {
        Key = key, Transform = [1, 0, 1, 0], Bounds = new WorldBox(0, 0, 64, -32), TilePath = Template, TileSize = 256, MinZoom = 2, MaxZoom = 6,
    };

    private static readonly MapRect Bounds = new(0, 0, 64, 32);

    private static byte[] Tile(int x)
    {
        using var bitmap = new SKBitmap(new SKImageInfo(Px, Px, SKColorType.Rgba8888, SKAlphaType.Premul));
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Color = FloorGrey };
            canvas.DrawRect(x == 0 ? 8 : 0, 8, x == 0 ? Px - 8 : Px - 8, Px - 16, paint);
            if (x == 1)
            {
                paint.Color = DarkGrey;
                for (var k = 0; k < 6; k++)
                    canvas.DrawRect(4 + k * 9, 12, 6, 40, paint);
            }
        }
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        return data.ToArray();
    }

    private static SKColor[] Column(SKImage image, int x)
    {
        using var bitmap = SKBitmap.FromImage(image);
        return Enumerable.Range(0, image.Height).Select(y => bitmap.GetPixel(x, y)).ToArray();
    }

    // Loaded at 8 px a map unit (zoom 3 while the tiles' size isn't known), drawn at drawPerUnit.
    private static async Task<Dictionary<int, SKImage>> Drawn(MapTiles tiles, double drawPerUnit)
    {
        await tiles.LoadAsync(Template, Bounds, Bounds, 8);
        var drawn = new Dictionary<int, SKImage>();
        tiles.Draw(Template, Bounds, Bounds, drawPerUnit, (image, _, target) => drawn[(int)(target.Left / 32)] = image);
        return drawn;
    }

    [Fact]
    public async Task Tiles_of_a_flat_floor_agree_at_their_borders_and_come_from_one_zoom_at_every_scale()
    {
        var asked = new List<TileKey>();
        using var tiles = new MapTiles(Map("the-lab"), (key, _) =>
        {
            lock (asked)
                asked.Add(key);
            return Task.FromResult<byte[]?>(key.Z == TilePalette.FlatZoom && key.Y == 0 && key.X <= 1 ? Tile(key.X) : null);
        });
        var drawn = await Drawn(tiles, 32);    // a close view: zoom 6 for a map drawn as it is
        Assert.Equal(2, drawn.Count);
        Assert.Equal(Column(drawn[0], Px - 1), Column(drawn[1], 0));
        // The room is one colour on both sides of the border (row 30, away from its edges).
        Assert.Equal(Column(drawn[0], Px - 10)[30], Column(drawn[1], 6)[30]);
        Assert.All(asked, key => Assert.Equal(TilePalette.FlatZoom, key.Z));
    }

    [Fact]
    public async Task Tiles_of_other_maps_are_drawn_as_tarkov_dev_serves_them()
    {
        using var tiles = new MapTiles(Map("test"), (key, _) => Task.FromResult<byte[]?>(key.Y == 0 && key.X <= 1 ? Tile(key.X) : null));
        var drawn = await Drawn(tiles, 2);     // zoom 3 for 64 px tiles
        Assert.Equal(2, drawn.Count);
        Assert.NotEqual(Column(drawn[0], Px - 10)[30], Column(drawn[1], 6)[30]);
    }
}
