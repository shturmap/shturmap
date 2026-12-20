using System.Text.RegularExpressions;

namespace Shturmap.Game.Screenshots;

/// <summary>The TASKS → STORY chapter screen, from its three labels and their positions, never the task-item grids.</summary>
public static class StoryScreen
{
    public static bool IsStory(IReadOnlyList<PictureOcrLine> lines, int width, int height)
    {
        if (width <= 0 || height <= 0)
            return false;
        bool At(string text, double left, double right, double top, double bottom) => lines.Any(l =>
            l.X < width * right && l.X + l.W > width * left && l.Y >= height * top && l.Bottom <= height * bottom && (text == "CHAPTER" ? IsChapterLabel(l.Text) : Has(l.Text, text)));
        return At("TASKS", 0, 0.665, 0, 0.045)
            && At("CHAPTER", 0.06, 0.4, 0.09, 0.2) && At("Main objectives", 0.06, 0.4, 0.23, 0.8);
    }

    internal static bool IsChapterLabel(string text) => string.Equals(text.Trim(), "CHAPTER", StringComparison.OrdinalIgnoreCase);

    internal static bool Has(string text, string wanted) => Regex.IsMatch(text,
        @"\b" + Regex.Escape(wanted).Replace(@"\ ", @"\s*") + @"\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static List<PictureOcrLine> Lines(IReadOnlyList<DeskWord> words) => words.GroupBy(w => w.Line).Select(g =>
    {
        var list = g.OrderBy(w => w.X).ToList();
        var x = list.Min(w => w.X);
        var y = list.Min(w => w.Y);
        return new PictureOcrLine(string.Join(" ", list.Select(w => w.Text)), x, y, list.Max(w => w.Right) - x, list.Max(w => w.Bottom) - y)
        {
            Words = list.Select(w => new PictureOcrWord(w.Text, w.X, w.Y, w.W, w.H)).ToList(),
        };
    }).ToList();

    internal static bool RefuseDesk(IReadOnlyList<PictureOcrLine> lines, int width, int height) =>
        IsStory(lines, width, height) || TaskTable.Read(PictureOcr.TaskWords(lines), width, height).Screen != TaskScreen.None;
}
