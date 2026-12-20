using System.Globalization;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Xml.Linq;
using Shturmap.Core.Maps;
using SkiaSharp;

namespace Shturmap.Map;

/// <summary>One floor of <see cref="LabFit"/>: where the community drawing's floor lies in the tile frame.</summary>
/// <param name="Group">The drawing's top-level group of the floor.</param>
/// <param name="Affine">2 × 3 matrix, row by row: the drawing's render pixels to the stitched tiles' pixels.</param>
/// <param name="TilesHash">Hash of the floor's tile set the fit was made on (<see cref="LabFit.TileSetHash"/>).</param>
/// <param name="Regions">Polygons in the tile frame's pixels, where the tiles show instead of the drawing.</param>
public sealed record LabFloorFit(string Group, double[][] Affine, string TilesHash, IReadOnlyList<SKPoint[]> Regions)
{
    /// <summary>The matrix in Skia's pixel-edge coordinates (the fit counts a pixel by its centre).</summary>
    public SKMatrix Matrix
    {
        get
        {
            double a = Affine[0][0], b = Affine[0][1], tx = Affine[0][2], c = Affine[1][0], d = Affine[1][1], ty = Affine[1][2];
            return new SKMatrix((float)a, (float)b, (float)(tx + 0.5 - 0.5 * (a + b)),
                                (float)c, (float)d, (float)(ty + 0.5 - 0.5 * (c + d)), 0, 0, 1);
        }
    }

    /// <summary>Where a pixel of the drawing's render (by its centre's index) lies in the tile frame.</summary>
    public (double X, double Y) Map(double x, double y) =>
        (Affine[0][0] * x + Affine[0][1] * y + Affine[0][2], Affine[1][0] * x + Affine[1][1] * y + Affine[1][2]);
}

/// <summary>
/// How The Lab's map is drawn (owner, 2026-12-20; docs/DESIGN.md §4, "Map drawing", *The Lab: the community drawing on
/// tarkov.dev's frame*): the constants of <c>data/lab-fit.json</c>, made by <c>tools/lab-fit</c>. Each floor of the community
/// <c>Labs.svg</c> is placed on the frame of tarkov.dev's <c>labs_v4</c> tiles, so game positions stay exact; where the
/// drawing lacks areas, the tiles show, recoloured. The fit holds only for the drawing and the tiles it was made on
/// (their hashes); otherwise the Lab keeps its recoloured tiles (<see cref="TilePalette.Flatten"/>).
/// </summary>
public sealed class LabFit
{
    public const string Map = "the-lab";

    public required int Version { get; init; }
    public required string SvgUrl { get; init; }
    public required string SvgHash { get; init; }
    /// <summary>Whose drawing it is, for the credit line.</summary>
    public required string SvgAuthor { get; init; }
    /// <summary>The size the drawing is rendered at before the matrix places it.</summary>
    public required int RenderWidth { get; init; }
    public required int RenderHeight { get; init; }
    /// <summary>The stitched tile frame: its size, the zoom, and the tiles' first column and row, columns and rows.</summary>
    public required int FrameWidth { get; init; }
    public required int FrameHeight { get; init; }
    public required int Zoom { get; init; }
    public required int FirstColumn { get; init; }
    public required int FirstRow { get; init; }
    public required int Columns { get; init; }
    public required int Rows { get; init; }
    /// <summary>By the floor's folder in the tile URL (1st, 2nd, technical).</summary>
    public required IReadOnlyDictionary<string, LabFloorFit> Floors { get; init; }

    /// <summary>The fit built into the app, or null when it can't be read (the Lab then keeps its recoloured tiles).</summary>
    public static LabFit? Embedded
    {
        get
        {
            try
            {
                using var stream = typeof(LabFit).Assembly.GetManifestResourceStream("lab-fit.json");
                return stream is null ? null : Parse(stream);
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException or FormatException or IOException)
            {
                return null;
            }
        }
    }

    public static LabFit Parse(Stream json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var render = root.GetProperty("render");
        var frame = root.GetProperty("frame");
        var floors = new Dictionary<string, LabFloorFit>(StringComparer.Ordinal);
        foreach (var f in root.GetProperty("floors").EnumerateObject())
        {
            var affine = f.Value.GetProperty("affine").EnumerateArray()
                .Select(row => row.EnumerateArray().Select(v => v.GetDouble()).ToArray()).ToArray();
            if (affine.Length != 2 || affine.Any(r => r.Length != 3))
                throw new FormatException("A floor's affine matrix is 2 x 3.");
            var regions = f.Value.GetProperty("regions").EnumerateArray()
                .Select(r => r.GetProperty("polygon").EnumerateArray()
                    .Select(p => new SKPoint(p[0].GetSingle(), p[1].GetSingle())).ToArray()).ToList();
            floors[f.Name] = new LabFloorFit(f.Value.GetProperty("group").GetString()!, affine,
                f.Value.GetProperty("tilesHash").GetString()!, regions);
        }
        return new LabFit
        {
            Version = root.GetProperty("version").GetInt32(),
            SvgUrl = root.GetProperty("svgUrl").GetString()!,
            SvgHash = root.GetProperty("svgHash").GetString()!,
            SvgAuthor = root.GetProperty("svgAuthor").GetString()!,
            RenderWidth = render.GetProperty("width").GetInt32(),
            RenderHeight = render.GetProperty("height").GetInt32(),
            FrameWidth = frame.GetProperty("width").GetInt32(),
            FrameHeight = frame.GetProperty("height").GetInt32(),
            Zoom = frame.GetProperty("zoom").GetInt32(),
            FirstColumn = frame.GetProperty("firstColumn").GetInt32(),
            FirstRow = frame.GetProperty("firstRow").GetInt32(),
            Columns = frame.GetProperty("columns").GetInt32(),
            Rows = frame.GetProperty("rows").GetInt32(),
            Floors = floors,
        };
    }

    /// <summary>The floor's folder in a tile URL template (".../labs_v4/1st/{z}/{x}/{y}.png" → "1st").</summary>
    public static string? FloorOf(string template)
    {
        var parts = template.Split('/');
        var i = Array.FindIndex(parts, p => p == "{z}");
        return i > 0 ? parts[i - 1] : null;
    }

    /// <summary>
    /// A hash of the drawing that doesn't change when its file is only rewritten (tarkov.dev's CDN closes every tag and
    /// adds <c>data-*</c> attributes): the elements in order, each with its name, its attributes sorted by name (not
    /// <c>data-*</c>, not namespace declarations) and its text. <c>tools/lab-fit/make_fit.py</c> does the same.
    /// </summary>
    public static string CanonicalSvgHash(XDocument svg)
    {
        var text = new StringBuilder();
        void Walk(XElement e)
        {
            text.Append('<').Append(e.Name.ToString());
            foreach (var a in e.Attributes().Where(a => !a.IsNamespaceDeclaration && !a.Name.LocalName.StartsWith("data-", StringComparison.Ordinal))
                         .OrderBy(a => a.Name.ToString(), StringComparer.Ordinal))
                text.Append(' ').Append(a.Name.ToString()).Append('=').Append(a.Value);
            text.Append('>');
            var own = string.Concat(e.Nodes().OfType<XText>().Select(t => t.Value)).Trim();
            if (own.Length > 0)
                text.Append(own);
            foreach (var child in e.Elements())
                Walk(child);
            text.Append('/');
        }
        Walk(svg.Root!);
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text.ToString())));
    }

    /// <summary>
    /// A hash of a floor's tile set: a line "x_y &lt;SHA-256 of the file&gt;" for each tile, columns then rows ascending,
    /// hashed. A tile that is missing leaves its line out, so the set differs.
    /// </summary>
    public static string TileSetHash(IEnumerable<(int X, int Y, byte[]? Bytes)> tiles)
    {
        var lines = new StringBuilder();
        foreach (var (x, y, bytes) in tiles.Where(t => t.Bytes is not null).OrderBy(t => t.X).ThenBy(t => t.Y))
            lines.Append(x.ToString(CultureInfo.InvariantCulture)).Append('_').Append(y.ToString(CultureInfo.InvariantCulture))
                .Append(' ').Append(Convert.ToHexStringLower(SHA256.HashData(bytes!))).Append('\n');
        return Convert.ToHexStringLower(SHA256.HashData(Encoding.ASCII.GetBytes(lines.ToString())));
    }
}
