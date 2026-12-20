using System.Text;
using System.Xml.Linq;
using Shturmap.Core.Maps;
using SkiaSharp;

namespace Shturmap.Map.Tests;

// The Lab as the community drawing on tarkov.dev's frame (owner, 2026-12-20; docs/DESIGN.md §4, "Map drawing", *The Lab:
// the community drawing on tarkov.dev's frame*). Made-up drawings and tiles; no artwork.
public class LabFitTests
{
    private const string Template = "https://assets.tarkov.dev/maps/labs_v4/1st/{z}/{x}/{y}.png";

    // A made-up drawing: one floor group with a mid-grey room at (10, 10)–(50, 50), and an arrows group that must go.
    private const string Svg = """
        <svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 100 100"><style>.shadow{filter:drop-shadow(0 0 8px #000)}</style>
        <g id="First_Level" class="shadow"><g id="Rooms"><path d="M10 10h40v40H10Z" style="fill:#707070"/></g><g id="Arrows"><path d="M60 60h30v30H60Z" style="fill:#707070"/></g></g>
        <g id="Second_Level"><path d="M0 0h100v100H0Z" style="fill:#707070"/></g></svg>
        """;

    private static LabFit Fit(string svgHash, string tilesHash, double[][]? affine = null) => new()
    {
        Version = 1, SvgUrl = "https://example.invalid/Labs.svg", SvgHash = svgHash, SvgAuthor = "Someone",
        RenderWidth = 100, RenderHeight = 100, FrameWidth = 2048, FrameHeight = 1536, Zoom = 3, FirstColumn = 0, FirstRow = 1, Columns = 8, Rows = 6,
        Floors = new Dictionary<string, LabFloorFit>
        {
            // The drawing's render pixel (x, y) lies at (x + 200, y + 200) in the frame; the tiles show in the top left 100 px.
            ["1st"] = new("First_Level", affine ?? [[1, 0, 200], [0, 1, 200]], tilesHash, [[new(0, 0), new(100, 0), new(100, 100), new(0, 100)]]),
        },
    };

    private static string SvgHash(string svg) => LabFit.CanonicalSvgHash(XDocument.Parse(svg));

    // ---- the fit file

    [Fact]
    public void The_built_in_fit_parses_with_every_floor()
    {
        var fit = LabFit.Embedded;
        Assert.NotNull(fit);
        Assert.Equal(["1st", "2nd", "technical"], fit.Floors.Keys.Order());
        foreach (var floor in fit.Floors.Values)
        {
            Assert.Equal(64, floor.TilesHash.Length);
            Assert.NotEmpty(floor.Regions);
            Assert.All(floor.Regions, r => Assert.True(r.Length >= 3));
            Assert.True(floor.Affine[0][0] * floor.Affine[1][1] - floor.Affine[0][1] * floor.Affine[1][0] > 0);
        }
        Assert.Equal(64, fit.SvgHash.Length);
        Assert.Equal((2048, 1536, 3), (fit.FrameWidth, fit.FrameHeight, fit.Zoom));
        Assert.Equal("1st", LabFit.FloorOf(Template));
    }

    [Fact]
    public void The_matrix_places_a_render_pixel_where_the_fit_says()
    {
        var floor = Fit("", "", [[1.02, 0.01, 320], [0.005, 1.1, 70]]).Floors["1st"];
        Assert.Equal((320d, 70d), floor.Map(0, 0));
        var (x, y) = floor.Map(100, 50);
        Assert.Equal(1.02 * 100 + 0.01 * 50 + 320, x, 9);
        Assert.Equal(0.005 * 100 + 1.1 * 50 + 70, y, 9);
        // In Skia's edge coordinates the fit's pixel centres lie half a pixel in: the centre of pixel (100, 50) is
        // (100.5, 50.5), and lands half a pixel after where the fit puts it.
        var mapped = floor.Matrix.MapPoint(100.5f, 50.5f);
        Assert.Equal(x + 0.5, mapped.X, 2);
        Assert.Equal(y + 0.5, mapped.Y, 2);
    }

    // ---- the hashes

    [Fact]
    public void The_drawings_hash_ignores_how_the_file_is_written_and_notices_its_shapes()
    {
        var rewritten = Svg.Replace("/>", "></path>").Replace("<g id=\"First_Level\"", "<g data-layer=\"First_Level\" id=\"First_Level\"")
            .Replace("<path", "<path data-x=\"1\"");
        // Closing tags: only paths were self-closed above, the replacement made them "<path ...></path>" (and "/>" in "<path d=… />").
        Assert.Equal(SvgHash(Svg), SvgHash(rewritten));
        Assert.NotEqual(SvgHash(Svg), SvgHash(Svg.Replace("M10 10h40v40H10Z", "M10 10h41v40H10Z")));
    }

    [Fact]
    public void A_tile_set_with_a_tile_missing_or_changed_has_another_hash()
    {
        var tiles = new[] { (0, 1, new byte[] { 1 }), (0, 2, new byte[] { 2 }) };
        var whole = LabFit.TileSetHash(tiles.Select(t => (t.Item1, t.Item2, (byte[]?)t.Item3)));
        Assert.Equal(whole, LabFit.TileSetHash(tiles.Reverse().Select(t => (t.Item1, t.Item2, (byte[]?)t.Item3))));
        Assert.NotEqual(whole, LabFit.TileSetHash([(0, 1, new byte[] { 1 }), (0, 2, null)]));
        Assert.NotEqual(whole, LabFit.TileSetHash([(0, 1, new byte[] { 1 }), (0, 2, new byte[] { 3 })]));
    }

    // ---- compositing

    [Fact]
    public void The_tiles_show_only_inside_the_regions()
    {
        const int w = 40, h = 30;
        var drawing = new SKColor[w * h];
        var tiles = new SKColor[w * h];
        Array.Fill(drawing, TilePalette.Floor);
        Array.Fill(tiles, new SKColor(200, 200, 200));
        var mask = LabHybrid.Mask([[new(10, 5), new(20, 5), new(20, 15), new(10, 15)]], w, h);
        var result = LabHybrid.Compose(drawing, tiles, mask);
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var inside = x is >= 10 and < 20 && y is >= 5 and < 15;
                Assert.Equal(inside ? TilePalette.Cement : TilePalette.Floor, result[y * w + x]);
            }
        }
    }

    [Fact]
    public void An_empty_tile_pixel_inside_a_region_clears_the_drawing_there()
    {
        var mask = LabHybrid.Mask([[new(0, 0), new(2, 0), new(2, 2), new(0, 2)]], 2, 2);
        var result = LabHybrid.Compose([TilePalette.Floor, TilePalette.Floor, TilePalette.Floor, TilePalette.Floor],
            [SKColors.Transparent, SKColors.Transparent, SKColors.Transparent, SKColors.Transparent], mask);
        Assert.All(result, c => Assert.Equal(0, c.Alpha));
    }

    [Fact]
    public void The_drawings_paints_take_the_palette()
    {
        Assert.Equal(TilePalette.Building, LabHybrid.RecolourDrawn(new SKColor(10, 10, 10)));
        Assert.Equal(TilePalette.Locked, LabHybrid.RecolourDrawn(new SKColor(60, 60, 60)));
        Assert.Equal(TilePalette.Floor, LabHybrid.RecolourDrawn(new SKColor(112, 112, 112)));
        Assert.Equal(TilePalette.Floor, LabHybrid.RecolourDrawn(new SKColor(67, 85, 112)));   // a blue room paint is a floor
        Assert.Equal(TilePalette.Cement, LabHybrid.RecolourDrawn(new SKColor(200, 200, 200)));
        Assert.Equal(TilePalette.Locked, LabHybrid.RecolourDrawn(new SKColor(220, 20, 20)));  // a red lock
        Assert.Equal(TilePalette.Water, LabHybrid.RecolourDrawn(new SKColor(0, 200, 220)));   // a cyan fixture
        Assert.Equal(40, LabHybrid.RecolourDrawn(new SKColor(112, 112, 112, 40)).Alpha);
    }

    [Fact]
    public void The_drawing_is_placed_by_its_matrix_without_its_arrows()
    {
        var fit = Fit("", "");
        using var drawing = LabHybrid.RenderDrawing(Encoding.UTF8.GetBytes(Svg), fit, fit.Floors["1st"]);
        var placed = LabHybrid.Place(drawing, fit, fit.Floors["1st"]);
        SKColor At(int x, int y) => placed[y * fit.FrameWidth + x];
        Assert.Equal(TilePalette.Floor, At(230, 230));    // the room (10–50) lies 200 px in
        Assert.Equal(0, At(30, 30).Alpha);                // the render's own place of it holds nothing
        Assert.Equal(0, At(280, 280).Alpha);              // the arrows' square (60–90) was left out
    }

    // ---- MapTiles: the hybrid, and the fallback to the recoloured tiles

    private static readonly MapDefinition Lab = new()
    {
        Key = LabFit.Map, Transform = [1, 0, 1, 0], Bounds = new WorldBox(0, 0, 256, -256), TilePath = Template, TileSize = 256, MinZoom = 1, MaxZoom = 6,
    };

    // 8 × 6 tiles at zoom 3 in map units of 32 (tile size 256), rows 1 to 6.
    private static readonly MapRect Frame = new(0, 32, 256, 224);

    private static byte[] CementTile()
    {
        using var bitmap = new SKBitmap(256, 256);
        bitmap.Erase(new SKColor(200, 200, 200));
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(SKEncodedImageFormat.Png, 100).ToArray();
    }

    private sealed record Shown(SKColor At10, SKColor At230, SKColor At800);

    private static async Task<(Shown Shown, MapTiles Tiles, List<string> Problems)> Show(string svgHash, bool tilesChanged, Func<CancellationToken, Task<byte[]>> drawing)
    {
        var tile = CementTile();
        var hash = LabFit.TileSetHash(Enumerable.Range(0, 8).SelectMany(x => Enumerable.Range(1, 6).Select(y => (x, y, (byte[]?)tile))));
        var tiles = new MapTiles(Lab, (_, _) => Task.FromResult<byte[]?>(tile), lab: Fit(svgHash, tilesChanged ? new string('0', 64) : hash), drawing: drawing);
        var problems = new List<string>();
        tiles.FitProblem += problems.Add;
        await tiles.LoadAsync(Template, Frame, Frame, 8);
        var colours = new Dictionary<(int, int), SKBitmap>();
        tiles.Draw(Template, Frame, Frame, 8, (image, _, target) => colours[((int)(target.Left / 32), (int)(target.Top / 32))] = SKBitmap.FromImage(image));
        SKColor Pixel(int x, int y) => colours[(x / 256, 1 + y / 256)].GetPixel(x % 256, y % 256);
        var shown = new Shown(Pixel(10, 10), Pixel(230, 230), Pixel(800, 800));
        foreach (var b in colours.Values)
            b.Dispose();
        return (shown, tiles, problems);
    }

    [Fact]
    public async Task The_floor_is_the_drawing_with_the_tiles_where_the_regions_are()
    {
        var (shown, tiles, problems) = await Show(SvgHash(Svg), false, _ => Task.FromResult(Encoding.UTF8.GetBytes(Svg)));
        using var _ = tiles;
        Assert.Empty(problems);
        Assert.True(tiles.Hybrid);
        Assert.Equal("Someone", tiles.DrawingAuthor);
        Assert.NotEqual(0, shown.At10.Alpha);       // the region: the tiles
        Assert.NotEqual(0, shown.At230.Alpha);      // the drawn room
        Assert.NotEqual(shown.At10, shown.At230);   // a floor's grey beside the tiles' cement
        Assert.Equal(0, shown.At800.Alpha);         // neither: empty, as the drawing is
    }

    public static IEnumerable<object[]> Failures()
    {
        yield return ["drawing changed", new string('0', 64), false, false];
        yield return ["tiles changed", null!, true, false];
        yield return ["no drawing", null!, false, true];
    }

    [Theory]
    [MemberData(nameof(Failures))]
    public async Task When_the_fit_does_not_hold_the_recoloured_tiles_stand_in_and_the_developer_is_told(string why, string? svgHash, bool tilesChanged, bool offline)
    {
        Func<CancellationToken, Task<byte[]>> drawing = offline
            ? _ => throw new HttpRequestException("offline")
            : _ => Task.FromResult(Encoding.UTF8.GetBytes(Svg));
        var (shown, tiles, problems) = await Show(svgHash ?? SvgHash(Svg), tilesChanged, drawing);
        using var _ = tiles;
        Assert.False(tiles.Hybrid, why);
        Assert.Null(tiles.DrawingAuthor);
        Assert.Single(problems);
        // The tiles flattened whole: the cement all over, also where the drawing has nothing.
        Assert.NotEqual(0, shown.At800.Alpha);
        Assert.Equal(shown.At10, shown.At230);
    }

    [Fact]
    public async Task Without_a_fit_the_lab_keeps_its_recoloured_tiles_and_says_nothing()
    {
        var tile = CementTile();
        using var tiles = new MapTiles(Lab, (_, _) => Task.FromResult<byte[]?>(tile));
        var problems = new List<string>();
        tiles.FitProblem += problems.Add;
        await tiles.LoadAsync(Template, Frame, Frame, 8);
        Assert.False(tiles.Hybrid);
        Assert.Empty(problems);
        Assert.Equal(TileStatus.Showing, tiles.Status);
    }
}
