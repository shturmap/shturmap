using System.Text.Json.Serialization;
using SkiaSharp;
using Windows.Globalization;
using Windows.Media.Ocr;

namespace Shturmap.Game.Screenshots;

/// <summary>Windows' words and lines in original image pixels. Used transiently by the story reader and by ocr-dump.</summary>
public sealed record PictureOcrWord(string Text, double X, double Y, double W, double H);

public sealed record PictureOcrLine(string Text, double X, double Y, double W, double H)
{
    public IReadOnlyList<PictureOcrWord> Words { get; init; } = [];

    [JsonIgnore]
    public double Bottom => Y + H;
}

public sealed record PictureOcr(int Width, int Height, IReadOnlyList<PictureOcrLine> Lines)
{
    internal static List<TaskWord> TaskWords(IReadOnlyList<PictureOcrLine> lines) => lines.SelectMany((l, i) =>
        l.Words.Count > 0 ? l.Words.Select(w => new TaskWord(w.Text, w.X, w.Y, w.W, w.H, i))
        : new[] { new TaskWord(l.Text, l.X, l.Y, l.W, l.H, i) }).ToList();
}

/// <summary>The same English Windows recognition and bitmap conversion as the tasks reader; no fallback engine.</summary>
public sealed class PictureOcrReader
{
    private readonly OcrPool _pool;

    private PictureOcrReader(OcrPool pool) => _pool = pool;

    public static PictureOcrReader? Create()
    {
        try
        {
            var english = OcrEngine.AvailableRecognizerLanguages.FirstOrDefault(l => l.LanguageTag.StartsWith("en", StringComparison.OrdinalIgnoreCase));
            var engine = english is null ? null : OcrEngine.TryCreateFromLanguage(new Language(english.LanguageTag));
            return OcrPool.Of(engine) is { } pool ? new PictureOcrReader(pool) : null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            return null;
        }
    }

    public async Task<PictureOcr> ReadAsync(SKBitmap picture, bool leftOnly = false, CancellationToken ct = default)
    {
        // The story is entirely in the left pane. The developer dump deliberately records the whole image.
        using var part = leftOnly ? StashPicture.Block(picture,
            SKRectI.Create(0, 0, (int)(picture.Width * TaskTable.LeftPart), picture.Height),
            (int)(picture.Width * TaskTable.LeftPart), picture.Height) : picture.Copy();
        var result = await _pool.RecognizeAsync(() => StashPicture.ToSoftwareBitmap(part), ct);
        var lines = result.Lines.Where(l => l.Words.Count > 0).Select(l =>
        {
            var words = l.Words.Select(w => new PictureOcrWord(w.Text, w.BoundingRect.X, w.BoundingRect.Y,
                w.BoundingRect.Width, w.BoundingRect.Height)).ToList();
            var x = words.Min(w => w.X);
            var y = words.Min(w => w.Y);
            return new PictureOcrLine(l.Text, x, y, words.Max(w => w.X + w.W) - x, words.Max(w => w.Y + w.H) - y) { Words = words };
        }).ToList();
        return new PictureOcr(picture.Width, picture.Height, lines);
    }
}
