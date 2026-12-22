using SkiaSharp;

namespace Shturmap.Game.Screenshots;

/// <summary>A box's brightest-channel pixels, row by row. An absent frame or doubtful interior is unread, never empty.</summary>
public static class StoryCheckbox
{
    // An open objective's frame is near white. The game dims a finished objective's frame and tick to 91, on a ground of 17.
    private const byte Bright = 150, Dimmed = 64;

    public static bool? Read(ReadOnlySpan<byte> pixels, int width, int height)
    {
        if (width < 10 || height < 10 || pixels.Length != width * height)
            return null;
        if (pixels.IndexOfAnyInRange(Bright, byte.MaxValue) >= 0)
            return Read(pixels, width, height, Bright);
        // Only a finished objective is dimmed, so a dimmed box counts by its tick alone: one without stays unread.
        return Read(pixels, width, height, Dimmed) == true ? true : null;
    }

    private static bool? Read(ReadOnlySpan<byte> pixels, int width, int height, byte level)
    {
        // The sampled box includes its pale frame. Measure the four edges independently, then only its inset interior:
        // at least 8% bright ink is a tick; at most 2% is empty. The gap deliberately leaves faint/partial marks unread.
        var rim = Math.Max(2, Math.Min(width, height) / 8);
        int top = 0, bottom = 0, left = 0, right = 0, ink = 0, area = 0;
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var lit = pixels[y * width + x] >= level;
                if (y < rim && lit) top++;
                if (y >= height - rim && lit) bottom++;
                if (x < rim && lit) left++;
                if (x >= width - rim && lit) right++;
                if (x >= rim + 1 && x < width - rim - 1 && y >= rim + 1 && y < height - rim - 1)
                {
                    area++;
                    if (lit) ink++;
                }
            }
        if (top < width * rim * 0.35 || bottom < width * rim * 0.35 || left < height * rim * 0.35 || right < height * rim * 0.35 || area == 0)
            return null;
        var fraction = ink / (double)area;
        return fraction is >= 0.08 and <= 0.6 ? true : fraction <= 0.02 ? false : null;
    }

    internal static bool? Read(SKBitmap picture, SKRectI box) =>
        Pixels(picture, box, p => Math.Max(p.Red, Math.Max(p.Green, p.Blue))) is { } pixels ? Read(pixels, box.Width, box.Height) : null;

    /// <summary>A failed objective's box: the game draws its frame in a dark red (121, 34, 30) round a cross or a bar in a
    /// bright one (231, 54, 54). Only pixels at least twice as red as anything else count, which no other box has.</summary>
    public static bool Failed(SKBitmap picture, SKRectI box) =>
        Pixels(picture, box, p => p.Red >= 2 * Math.Max(p.Green, p.Blue) ? p.Red : (byte)0) is { } pixels
        && box is { Width: >= 10, Height: >= 10 } && Read(pixels, box.Width, box.Height, Dimmed) == true;

    private static byte[]? Pixels(SKBitmap picture, SKRectI box, Func<SKColor, byte> level)
    {
        if (box.Left < 0 || box.Top < 0 || box.Right > picture.Width || box.Bottom > picture.Height)
            return null;
        var pixels = new byte[box.Width * box.Height];
        for (var y = 0; y < box.Height; y++)
            for (var x = 0; x < box.Width; x++)
                pixels[y * box.Width + x] = level(picture.GetPixel(box.Left + x, box.Top + y));
        return pixels;
    }
}
