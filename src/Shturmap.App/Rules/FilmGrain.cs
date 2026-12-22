namespace Shturmap.App.Rules;

/// <summary>
/// The film grain on the window's own grounds (docs/DESIGN.md §4, *Grain and the worn sign*; owner, 2026-12-22): one square of
/// dots, worked out once from a fixed seed and laid side by side without a seam. A dot is so many levels of 255 lighter
/// or darker than the ground it lies on.
/// </summary>
public static class FilmGrain
{
    /// <summary>The square's side in the screen's own pixels: large enough that no eye finds the repeat.</summary>
    public const int Side = 512;

    /// <summary>One standard deviation of the dots, in levels of 255.</summary>
    public const double Strength = 5;

    /// <summary>No dot is further off its ground than this many deviations, so the muted words keep at least 4.5:1
    /// against the lightest one.</summary>
    public const double Cut = 2.5;

    /// <summary>The square's dots, row by row. Neighbours share a little, and across the edges too.</summary>
    public static sbyte[] Dots(double strength = Strength)
    {
        var random = new Random(91);
        var raw = new double[Side * Side];
        for (var i = 0; i < raw.Length; i++)
            raw[i] = Math.Sqrt(-2 * Math.Log(1 - random.NextDouble())) * Math.Cos(2 * Math.PI * random.NextDouble());
        var dots = new double[raw.Length];
        for (var y = 0; y < Side; y++)
        {
            var above = (y + Side - 1) % Side * Side;
            var below = (y + 1) % Side * Side;
            for (var x = 0; x < Side; x++)
                dots[y * Side + x] = raw[y * Side + x] + 0.45 * (raw[y * Side + (x + 1) % Side] + raw[y * Side + (x + Side - 1) % Side]
                    + raw[above + x] + raw[below + x]);
        }
        var mean = dots.Average();
        var deviation = Math.Sqrt(dots.Average(d => (d - mean) * (d - mean)));
        return [.. dots.Select(d => (sbyte)Math.Round(Math.Clamp((d - mean) / deviation, -Cut, Cut) * strength))];
    }

    /// <summary>The dots as premultiplied BGRA pixels to lay over any dark ground: white where a dot is lighter, black
    /// where it is darker, as thin as <paramref name="ground"/> (its level of 255) needs for the dot to come out right.</summary>
    public static byte[] Pixels(sbyte[] dots, int ground)
    {
        var pixels = new byte[dots.Length * 4];
        for (var i = 0; i < dots.Length; i++)
        {
            var dot = dots[i];
            var alpha = dot > 0 ? 255.0 * dot / (255 - ground) : 255.0 * Math.Min(-dot, ground) / ground;
            pixels[i * 4 + 3] = (byte)Math.Round(alpha);
            if (dot > 0)
                pixels[i * 4] = pixels[i * 4 + 1] = pixels[i * 4 + 2] = pixels[i * 4 + 3];
        }
        return pixels;
    }
}
