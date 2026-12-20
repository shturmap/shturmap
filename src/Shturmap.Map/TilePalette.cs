using SkiaSharp;
using Shturmap.Core.Maps;

namespace Shturmap.Map;

/// <summary>
/// Redraws a floor of a tile render in the manner of the community SVG maps, so a map tarkov.dev publishes only as
/// tiles looks like the maps drawn from SVG (owner, 2026-12-20; docs/DESIGN.md §4, "Map drawing", *Tile maps in the
/// SVG maps' colours*): each area one flat colour of their palette, walls and room edges dark, furniture and texture
/// gone. A fixed rule on the pixels of whatever tiles tarkov.dev serves, so the geometry and placement stay its own.
/// It runs once per floor on the whole floor at <see cref="FlatZoom"/>, stitched (<see cref="MapTiles"/>): rooms span
/// tiles, and a room's colour decided tile by tile would change at the tile borders.
/// </summary>
public static class TilePalette
{
    /// <summary>The maps (<see cref="MapDefinition.Key"/>) drawn flat; others keep the render as it is.</summary>
    public static IReadOnlySet<string> Maps { get; } = new HashSet<string>(StringComparer.Ordinal) { "the-lab" };

    public static bool AppliesTo(MapDefinition definition) => Maps.Contains(definition.Key);

    /// <summary>
    /// The one zoom level a flat map is drawn from, at every scale: The Lab's 256 px tiles are 0.15 m a pixel there,
    /// fine enough for its walls; a flat picture gains nothing from finer tiles. Its whole floor is 48 tiles at most.
    /// </summary>
    public const int FlatZoom = 3;

    // The palette: fills of style_common.css in github.com/the-hideout/tarkov-dev-svg-maps at commit c61a7eec7e62
    // (2024-01-30), by class. Read once; the file isn't shipped or downloaded.

    /// <summary><c>.building</c>: walls and room edges.</summary>
    public static readonly SKColor Building = new(0x1a, 0x26, 0x32);

    /// <summary><c>.locked</c>: dark floors (corridors, the technical level's concrete).</summary>
    public static readonly SKColor Locked = new(0x37, 0x41, 0x4c);

    /// <summary><c>.floor</c>: the rooms' floors.</summary>
    public static readonly SKColor Floor = new(0x70, 0x77, 0x7f);

    /// <summary><c>.cement</c>: light floors.</summary>
    public static readonly SKColor Cement = new(0xc6, 0xc2, 0xc2);

    /// <summary><c>.water</c>: blue floors.</summary>
    public static readonly SKColor Water = new(0x4a, 0x6b, 0x96);

    /// <summary><c>.trees</c>: green (planted) areas.</summary>
    public static readonly SKColor Trees = new(0x14, 0x40, 0x43);

    /// <summary><c>.wood</c>: brown, orange and red floors.</summary>
    public static readonly SKColor Wood = new(0x59, 0x37, 0x00);

    // The classes a pixel can take; 0 is outside the render (transparent).
    private const byte Outside = 0, Dark = 1, LockedClass = 2, FloorClass = 3, CementClass = 4, WaterClass = 5, TreesClass = 6, WoodClass = 7;

    private static readonly SKColor[] ClassColors = [SKColors.Transparent, Building, Locked, Floor, Cement, Water, Trees, Wood];

    // 1. Each pixel's class, from the mean colour of the 3 × 3 pixels around it: by its Rec. 709 luma (0–255), dark
    //    below DarkBelow, Locked below LockedBelow, Floor below FloorBelow, Cement above; a chroma (largest channel less
    //    smallest) from HueChroma on makes it its hue's class instead (blue Water, green Trees, red Wood). Picked from
    //    the Lab's tiles: walls and shadows lie below 50, the dark floors around 64–96, the rooms' floors 112–144.
    public const float DarkBelow = 54;
    public const float LockedBelow = 102;
    public const float FloorBelow = 156;
    public const float HueChroma = 32;

    // 2. Furniture goes: each pixel takes the class most of the pixels within MajorityRadius across it have, then the
    //    same down it, MajorityPasses times; dark pixels don't vote (furniture and shadows aren't floor), and walls
    //    (step 3) and the outside end the count, so a room's colour doesn't reach through its walls into the next
    //    room: only round a wall's end, through a doorway. 12 px is 1.8 m at FlatZoom.
    public const int MajorityRadius = 12;
    public const int MajorityPasses = 2;

    // 3. Walls: dark pixels (luma below WallLuma) in a straight run of at least WallRun pixels across or down that is at
    //    most WallThickness thick the other way, as the render's walls are (3 m and 0.45 m at FlatZoom), and where
    //    walls meet, the dark pixels of long runs next to them. Cables and dark furniture are curved or thick, and go
    //    with step 2.
    public const float WallLuma = 60;
    public const int WallRun = 20;
    public const int WallThickness = 3;

    // 4. Areas of one class smaller than MinSliver pixels (3.2 m² at FlatZoom: slivers step 2 leaves along walls, its
    //    window reaching past them) take the class they border most. Then, twice, areas smaller than MinRegion pixels
    //    (68 m²) do too, unless walls make up most of their border: a closet keeps its own colour.
    public const int MinSliver = 144;
    public const int MinRegion = 3000;

    // 5. Walls, and the edge of an area where it meets a darker class or the outside, are drawn in Building, one pixel.

    /// <summary>The class colour a single colour takes in step 1 (unpremultiplied); transparent stays transparent.</summary>
    public static SKColor Classify(SKColor c) => c.Alpha < 128 ? SKColors.Transparent : ClassColors[ClassOf(c.Red, c.Green, c.Blue)];

    private static byte ClassOf(float r, float g, float b)
    {
        var chroma = Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b));
        if (chroma >= HueChroma)
            return b >= r && b >= g ? WaterClass : g >= r ? TreesClass : WoodClass;
        var luma = Luma(r, g, b);
        return luma < DarkBelow ? Dark : luma < LockedBelow ? LockedClass : luma < FloorBelow ? FloorClass : CementClass;
    }

    private static float Luma(float r, float g, float b) => 0.2126f * r + 0.7152f * g + 0.0722f * b;

    /// <summary>
    /// A whole floor, flattened (steps 1 to 5 above): unpremultiplied pixels in, row by row, the same size out.
    /// Pixels with alpha below 128 are outside the render and come out transparent.
    /// </summary>
    public static SKColor[] Flatten(SKColor[] pixels, int width, int height)
    {
        int w = width, h = height, n = w * h;
        var cls = new byte[n];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                if (pixels[y * w + x].Alpha < 128)
                    continue;
                float r = 0, g = 0, b = 0;
                var k = 0;
                for (var yy = Math.Max(0, y - 1); yy <= Math.Min(h - 1, y + 1); yy++)
                {
                    for (var xx = Math.Max(0, x - 1); xx <= Math.Min(w - 1, x + 1); xx++)
                    {
                        var c = pixels[yy * w + xx];
                        if (c.Alpha < 128)
                            continue;
                        r += c.Red;
                        g += c.Green;
                        b += c.Blue;
                        k++;
                    }
                }
                cls[y * w + x] = ClassOf(r / k, g / k, b / k);
            }
        }
        var walls = Walls(pixels, w, h);
        for (var pass = 0; pass < MajorityPasses; pass++)
        {
            cls = Majority(cls, walls, w, h, across: true);
            cls = Majority(cls, walls, w, h, across: false);
        }
        Absorb(cls, walls, w, h, MinSliver, keepWalled: false);
        for (var pass = 0; pass < 2; pass++)
            Absorb(cls, walls, w, h, MinRegion, keepWalled: true);

        var result = new SKColor[n];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w; x++)
            {
                var i = y * w + x;
                var c = cls[i];
                if (c == Outside)
                    continue;
                var edge = walls[i]
                           || (x + 1 < w && Darker(cls[i + 1], c)) || (x > 0 && Darker(cls[i - 1], c))
                           || (y + 1 < h && Darker(cls[i + w], c)) || (y > 0 && Darker(cls[i - w], c))
                           || x == 0 || y == 0 || x == w - 1 || y == h - 1;
                result[i] = edge ? Building : ClassColors[c];
            }
        }
        return result;
    }

    // The neighbour's area meets this one at an edge drawn on this side: outside, or a class later in the list (so an
    // edge between two areas is one pixel, on one side).
    private static bool Darker(byte neighbour, byte self) => neighbour == Outside || (neighbour != self && neighbour > self);

    // Step 2 along each row (across) or each column: the votes of the line's pixels within MajorityRadius, counted
    // only up to a wall or the outside.
    private static byte[] Majority(byte[] cls, bool[] walls, int w, int h, bool across)
    {
        var result = (byte[])cls.Clone();
        int lines = across ? h : w, length = across ? w : h;
        var prefix = new int[WoodClass + 1, length + 1];
        for (var line = 0; line < lines; line++)
        {
            int At(int k) => across ? line * w + k : k * w + line;
            bool Barrier(int k) => walls[At(k)] || cls[At(k)] == Outside;
            for (var k = 0; k < length; k++)
            {
                var c = Barrier(k) ? Outside : cls[At(k)];
                for (var v = LockedClass; v <= WoodClass; v++)
                    prefix[v, k + 1] = prefix[v, k] + (c == v ? 1 : 0);
            }
            for (var k = 0; k < length;)
            {
                if (Barrier(k))
                {
                    k++;
                    continue;
                }
                var start = k;
                while (k < length && !Barrier(k))
                    k++;
                // A stretch between barriers: [start, k).
                for (var p = start; p < k; p++)
                {
                    int from = Math.Max(start, p - MajorityRadius), to = Math.Min(k, p + MajorityRadius + 1), best = 0;
                    for (var v = LockedClass; v <= WoodClass; v++)
                    {
                        var count = prefix[v, to] - prefix[v, from];
                        if (count > best)
                        {
                            best = count;
                            result[At(p)] = v;
                        }
                    }
                }
            }
        }
        return result;
    }

    private static bool[] Walls(SKColor[] pixels, int w, int h)
    {
        int n = w * h;
        var dark = new bool[n];
        for (var i = 0; i < n; i++)
            dark[i] = pixels[i].Alpha >= 128 && Luma(pixels[i].Red, pixels[i].Green, pixels[i].Blue) < WallLuma;
        // The length of the dark run each pixel is in, across and down.
        var across = new ushort[n];
        var down = new ushort[n];
        for (var y = 0; y < h; y++)
        {
            for (var x = 0; x < w;)
            {
                if (!dark[y * w + x]) { x++; continue; }
                var start = x;
                while (x < w && dark[y * w + x])
                    x++;
                for (var k = start; k < x; k++)
                    across[y * w + k] = (ushort)Math.Min(x - start, ushort.MaxValue);
            }
        }
        for (var x = 0; x < w; x++)
        {
            for (var y = 0; y < h;)
            {
                if (!dark[y * w + x]) { y++; continue; }
                var start = y;
                while (y < h && dark[y * w + x])
                    y++;
                for (var k = start; k < y; k++)
                    down[k * w + x] = (ushort)Math.Min(y - start, ushort.MaxValue);
            }
        }
        var walls = new bool[n];
        for (var i = 0; i < n; i++)
            walls[i] = dark[i] && ((across[i] >= WallRun && down[i] <= WallThickness) || (down[i] >= WallRun && across[i] <= WallThickness));
        // Where two walls meet, the corner is in two long runs and thin in neither: dark pixels of a long run next to a
        // wall join it, WallThickness rounds.
        for (var round = 0; round < WallThickness; round++)
        {
            var grown = (bool[])walls.Clone();
            for (var i = 0; i < n; i++)
            {
                if (walls[i] || !dark[i] || (across[i] < WallRun && down[i] < WallRun))
                    continue;
                int x = i % w, y = i / w;
                grown[i] = (x > 0 && walls[i - 1]) || (x + 1 < w && walls[i + 1]) || (y > 0 && walls[i - w]) || (y + 1 < h && walls[i + w]);
            }
            walls = grown;
        }
        return walls;
    }

    private static void Absorb(byte[] cls, bool[] walls, int w, int h, int below, bool keepWalled)
    {
        var n = w * h;
        var seen = new bool[n];
        var queue = new int[n];
        var border = new int[8];
        for (var start = 0; start < n; start++)
        {
            if (cls[start] < LockedClass || walls[start] || seen[start])
                continue;
            var c = cls[start];
            int head = 0, tail = 0, wallBorder = 0;
            Array.Clear(border);
            queue[tail++] = start;
            seen[start] = true;
            while (head < tail)
            {
                var i = queue[head++];
                int x = i % w, y = i / w;
                for (var d = 0; d < 4; d++)
                {
                    int xx = x + (d == 0 ? 1 : d == 1 ? -1 : 0), yy = y + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (xx < 0 || yy < 0 || xx >= w || yy >= h)
                        continue;
                    var j = yy * w + xx;
                    if (walls[j])
                        wallBorder++;
                    else if (cls[j] == c && !seen[j])
                    {
                        seen[j] = true;
                        queue[tail++] = j;
                    }
                    else if (cls[j] != c)
                        border[cls[j]]++;
                }
            }
            if (tail >= below)
                continue;
            int others = 0, mostCount = 0;
            byte most = Outside;
            for (var k = LockedClass; k <= WoodClass; k++)
            {
                others += border[k];
                if (border[k] > mostCount)
                    (most, mostCount) = (k, border[k]);
            }
            // Walled in (a closet), or nothing to merge with: it keeps its colour.
            if (most < LockedClass || (keepWalled && wallBorder >= others))
                continue;
            for (var k = 0; k < tail; k++)
                cls[queue[k]] = most;
        }
    }
}
