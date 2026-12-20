using System.Text.RegularExpressions;
using SkiaSharp;
using Shturmap.Core.Quests;

namespace Shturmap.Game.Screenshots;

/// <summary>A story part's state as a picture of the game's story chapter screen shows it (docs/QUESTVIEW.md §19).</summary>
public enum StoryPartState
{
    NotStarted,
    Active,
    Done,

    /// <summary>A part the reading couldn't make out: it keeps its last state.</summary>
    Unread,
}

/// <summary>
/// What a picture of the game's story chapter screen showed (docs/QUESTVIEW.md §19): the chapter, by the id the data gives
/// it, and each of its parts' states in the chapter's order (part 1 first). Matching the chapter's name and its parts to the
/// corrections file's chapters and steps is the reader's, with its picture. A null <paramref name="ChapterId"/> is a story
/// chapter screen that couldn't be read at all.
/// </summary>
public sealed record StoryChapterReading(string? ChapterId, IReadOnlyList<StoryPartState> Parts)
{
    public IReadOnlyDictionary<string, string> ObjectiveWords { get; init; } = new Dictionary<string, string>();
    public DateTimeOffset? ReadAt { get; init; }
    public string? State { get; init; }
    public IReadOnlyList<int> CurrentParts { get; init; } = [];
    public IReadOnlyList<StoryBoxReading> Boxes { get; init; } = [];

    /// <summary>A fixed developer reason, never an unmatched word from the picture. The consumer uses its failed-read notice.</summary>
    public string? Failure { get; init; }
}

public sealed record StoryBoxReading(SKRectI Box, bool? Ticked, bool Optional)
{
    public string? ObjectiveId { get; init; }
    public int? Part { get; init; }
}

/// <summary>Catalogue facts only. Words are the objective's description, or words made from typed facts, never flavour text.</summary>
public sealed record StoryObjectiveCandidate(string Id, string? Type, string Words, IReadOnlyList<string> Items, IReadOnlyList<string> Maps, bool Optional)
{
    public IReadOnlyList<string> WordHashes { get; init; } = [];
}
public sealed record StoryPartCandidate(string Id, IReadOnlyList<StoryObjectiveCandidate> Objectives, IReadOnlyList<string> RequiresDone);
public sealed record StoryChapterCandidate(string Id, string Name, IReadOnlyList<StoryPartCandidate> Parts);

/// <summary>
/// The story chapter screen's reader (docs/QUESTVIEW.md §19, *The reader's seam*; docs/DESIGN.md §2, *The story chapter
/// screen*), beside <see cref="TasksReader"/>: the menu screenshot pipeline hands it the picture, and it returns the chapter
/// the picture shows and each part's state, or null for a picture of no story chapter screen. A recognised screen with
/// an uncertain chapter, state or current part returns a failed reading to the existing notice consumer.
/// </summary>
public interface IStoryChapterReader
{
    /// <summary>The chapter the picture shows and its parts' states, or null where it shows no story chapter screen.</summary>
    Task<StoryChapterReading?> ReadAsync(SKBitmap picture, CancellationToken ct = default);
}

/// <summary>English Windows OCR, the chapter banner and objective rows only; pixels only at their checkbox positions.</summary>
public sealed class StoryChapterReader(PictureOcrReader ocr, Func<IReadOnlyList<StoryChapterCandidate>> catalogue) : IStoryChapterReader
{
    public const string CurrentPartNotIdentified = "current part not identified";

    public static StoryChapterReader? Create(Func<IReadOnlyList<StoryChapterCandidate>> catalogue) =>
        PictureOcrReader.Create() is { } ocr ? new StoryChapterReader(ocr, catalogue) : null;

    public async Task<StoryChapterReading?> ReadAsync(SKBitmap picture, CancellationToken ct = default)
    {
        var words = await ocr.ReadAsync(picture, leftOnly: true, ct: ct);
        return Read(words, catalogue(), box => StoryCheckbox.Read(picture, box));
    }

    /// <summary>Pure apart from the supplied pixel lookup. More than one part may be visible; ties and unknown words fail.</summary>
    public static StoryChapterReading? Read(PictureOcr picture, IReadOnlyList<StoryChapterCandidate> catalogue,
        Func<SKRectI, bool?> checkbox, DateTimeOffset? readAt = null)
    {
        var lines = picture.Lines;
        int w = picture.Width, h = picture.Height;
        if (!StoryScreen.IsStory(lines, w, h))
            return null;
        var boxes = new List<StoryBoxReading>();
        var state = lines.Any(l => l.X >= w * 0.58 && l.X < w * 0.665 && l.Y > h * 0.09 && l.Bottom < h * 0.23
            && Fold(l.Text) == "active") ? "ACTIVE" : null;
        StoryChapterReading Failed(string reason) => new(null, []) { Failure = reason, State = state, ReadAt = readAt, Boxes = boxes };
        // ACTIVE is the only banner word evidenced by the samples. In particular, a tick isn't evidence for a new banner state.
        if (state is null)
            return Failed("state not recognised");
        var chapterHead = lines.First(l => StoryScreen.IsChapterLabel(l.Text) && l.Y > h * 0.09 && l.Bottom < h * 0.2);
        var names = catalogue.Where(c => lines.Any(l => l.X >= w * 0.06 && l.X < w * 0.58 && l.Y >= chapterHead.Bottom
            && l.Bottom < h * 0.23 && Fold(l.Text) == Fold(c.Name))).ToList();
        if (names.Count != 1)
            return Failed("chapter not recognised");
        var chapter = names[0];
        var main = lines.First(l => StoryScreen.Has(l.Text, "Main objectives") && l.X < w * 0.4 && l.Y >= h * 0.23);
        var optional = lines.Where(l => StoryScreen.Has(l.Text, "Optional objectives") && l.X < w * 0.4 && l.Y > main.Y).MinBy(l => l.Y);
        var end = lines.Where(l => StoryScreen.Has(l.Text, "Related items") && l.X < w * 0.4 && l.Y > main.Y)
            .Select(l => l.Y).DefaultIfEmpty(h * 0.94).Min();
        var scale = Math.Min(w / 2560.0, h / 1440.0);
        var size = Math.Max(10, (int)Math.Round(26 * scale));
        var matches = new List<(int Part, StoryObjectiveCandidate Objective, bool Ticked)>();
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        var uncertain = false;
        foreach (var line in lines.Where(l => l.Y > main.Bottom && l.Bottom < end && l.X >= main.X + 30 * scale
                     && l.X < main.X + 150 * scale).OrderBy(l => l.Y))
        {
            var isOptional = optional is not null && line.Y > optional.Bottom;
            if (optional is not null && Math.Abs(line.Y - optional.Y) < optional.H)
                continue;
            var x = (int)Math.Round(main.X + 47 * scale);
            var y = (int)Math.Round(line.Y + line.H / 2 - size / 2.0);
            var box = SKRectI.Create(x, y, size, size);
            bool? tick = null;
            // OCR's glyph bounds aren't the box's bounds. A few pixels round their predicted centre find the frame.
            var offsets = Enumerable.Range(0, Math.Max(1, (int)Math.Ceiling(6 * scale)) + 1).SelectMany(n => n == 0 ? new[] { 0 } : new[] { -n, n }).ToList();
            foreach (var dy in offsets)
            {
                foreach (var dx in offsets)
                {
                    var probe = SKRectI.Create(x + dx, y + dy, size, size);
                    if (checkbox(probe) is { } value)
                    {
                        box = probe;
                        tick = value;
                        break;
                    }
                }
                if (tick is not null)
                    break;
            }
            // The smaller hint under an objective has no box and isn't an objective of its own.
            if (tick is null && line.H < main.H * 0.9)
                continue;
            boxes.Add(new StoryBoxReading(box, tick, isOptional));
            if (tick is null)
            {
                if (!isOptional)
                    uncertain = true;
                continue;
            }
            var text = CleanObjectiveWords(line.Words.Count > 0
                ? string.Join(" ", line.Words.Where(w => w.X + w.W <= box.Left || w.X >= box.Right).Select(w => w.Text))
                : line.Text);
            var candidates = chapter.Parts.SelectMany((p, i) => p.Objectives.Where(o => o.Optional == isOptional)
                .Select(o => (Part: i, Objective: o, Score: Score(text, o)))).Where(c => c.Score.Overlap > 0).ToList();
            var best = candidates.Count == 0 ? (Overlap: 0.0, Facts: 0) : candidates.Max(c => c.Score);
            var winners = candidates.Where(c => c.Score == best).ToList();
            if (winners.Count != 1)
            {
                if (!isOptional)
                    uncertain = true;
            }
            else
            {
                words[winners[0].Objective.Id] = text;
                boxes[^1] = boxes[^1] with { ObjectiveId = winners[0].Objective.Id, Part = winners[0].Part + 1 };
                if (!isOptional)
                    matches.Add((winners[0].Part, winners[0].Objective, tick.Value));
            }
        }
        if (uncertain || matches.Count == 0)
            return new StoryChapterReading(chapter.Id, Enumerable.Repeat(StoryPartState.Unread, chapter.Parts.Count).ToArray())
            {
                Failure = CurrentPartNotIdentified, State = state, ReadAt = readAt, Boxes = boxes,
            };
        var current = matches.Select(m => m.Part).Distinct().Order().ToList();
        var parts = Enumerable.Range(0, chapter.Parts.Count)
            .Select(i => i < current[0] ? StoryPartState.Done : StoryPartState.NotStarted).ToArray();
        foreach (var i in current)
        {
            var required = chapter.Parts[i].Objectives.Where(o => !o.Optional).Select(o => o.Id).ToHashSet(StringComparer.Ordinal);
            var seen = matches.Where(m => m.Part == i).ToList();
            parts[i] = seen.All(m => m.Ticked) && required.SetEquals(seen.Select(m => m.Objective.Id)) ? StoryPartState.Done : StoryPartState.Active;
        }
        return new StoryChapterReading(chapter.Id, parts) { State = state, ReadAt = readAt, Boxes = boxes, ObjectiveWords = words, CurrentParts = current.Select(i => i + 1).ToList() };
    }

    /// <summary>Remove a short OCR checkbox token where word positions are unavailable, including older kept readings.</summary>
    public static string CleanObjectiveWords(string text)
    {
        text = text.Trim();
        var token = Regex.Match(text, @"^\S{1,2}(?=\s|$)");
        // Preserve English one-letter words and two-letter words such as Go, Do, Be, In and To.
        return token.Success && !Regex.IsMatch(token.Value, @"^(?:[aAiI]|[A-Za-z]{2})$")
            ? text[token.Length..].TrimStart() : text;
    }

    private static (double Overlap, int Facts) Score(string text, StoryObjectiveCandidate objective)
    {
        if (StoryScreen.Has(text, "Hand over") && objective.Type != "giveItem"
            || StoryScreen.Has(text, "Repair") && objective.Type != "plantItem")
            return (0, 0);
        var read = Tokens(text);
        var words = Tokens(string.Join(" ", new[] { objective.Words }.Concat(objective.Items).Concat(objective.Maps)));
        var common = read.Intersect(words).Count();
        if (objective.WordHashes.Count > 0)
        {
            var hashes = StoryObjectiveFingerprint.Create(text).ToHashSet(StringComparer.Ordinal);
            var known = objective.WordHashes.ToHashSet(StringComparer.Ordinal);
            var overlap = hashes.Intersect(known).Count() / (double)hashes.Union(known).Count();
            return overlap >= StoryObjectiveFingerprint.MinimumJaccard ? (overlap, common) : (0, 0);
        }
        // Older files have no fingerprints. Two factual words remain a conservative second signal.
        return common >= 2 ? (StoryObjectiveFingerprint.MinimumJaccard, common) : (0, 0);
    }

    private static string Fold(string text) => string.Join(" ", Regex.Matches(text.ToLowerInvariant(), @"[\p{L}\p{N}]+").Select(m => m.Value));

    private static HashSet<string> Tokens(string text)
    {
        text = Regex.Replace(text, @"\d[\d ]*\d", m => m.Value.Replace(" ", ""));
        return Fold(text).Split(' ').Where(s => s.Length > 2 && !StopWords.Contains(s))
            .Select(s => s.EndsWith('s') ? s[..^1] : s).ToHashSet(StringComparer.Ordinal);
    }

    private static readonly HashSet<string> StopWords = new(StringComparer.Ordinal)
    {
        "the", "and", "with", "from", "into", "for", "that", "this", "your", "hand", "over", "locate", "find", "visit", "search",
        "ensure", "access", "get", "place", "item", "items", "objective", "objectives", "optional", "unknown",
    };
}
