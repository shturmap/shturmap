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

    /// <summary>Its needs are met by the reading, but its objectives aren't on the screen.</summary>
    ProbablyStarted,

    /// <summary>The game marks its objectives failed: another way through the chapter was taken.</summary>
    Failed,
}

/// <summary>
/// What a picture of the game's story chapter screen showed (docs/QUESTVIEW.md §19): the chapter, by the id the data gives
/// it, and each of its parts' states in play order (part 1 first). Matching the chapter's name and its parts to the
/// corrections file's chapters and steps is the reader's, with its picture. A null <paramref name="ChapterId"/> is a story
/// chapter screen that couldn't be read at all.
/// </summary>
public sealed record StoryChapterReading(string? ChapterId, IReadOnlyList<StoryPartState> Parts)
{
    /// <summary>Matched states by stable part id. The positional list is for notices and developer readings.</summary>
    public IReadOnlyDictionary<string, StoryPartState> PartStates { get; init; } = new Dictionary<string, StoryPartState>();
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

    /// <summary>The game's red box, crossed or with a bar: a failed objective, never a ticked one.</summary>
    public bool Failed { get; init; }
}

/// <summary>Catalogue facts only. Words are the objective's description, or words made from typed facts, never flavour text.</summary>
public sealed record StoryObjectiveCandidate(string Id, string? Type, string Words, IReadOnlyList<string> Items, IReadOnlyList<string> Maps, bool Optional)
{
    public IReadOnlyList<string> WordHashes { get; init; } = [];
}
public sealed record StoryPartCandidate(string Id, IReadOnlyList<StoryObjectiveCandidate> Objectives, IReadOnlyList<string> RequiresDone)
{
    public IReadOnlyList<string> Needs { get; init; } = RequiresDone;
    public IReadOnlyList<QuestRequirement> Requirements { get; init; } = RequiresDone.Select(id => new QuestRequirement(id, ["complete"])).ToList();

    /// <summary>A part only the wiki tells of: its words are the wiki's, so a line the game's own part fits as well is that
    /// part's, and nothing but a line of its own, or of a part that needs it, says anything of it.</summary>
    public bool FromWiki { get; init; }
}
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
        return Read(words, catalogue(), box => StoryCheckbox.Read(picture, box), failed: box => StoryCheckbox.Failed(picture, box));
    }

    /// <summary>Pure apart from the supplied pixel lookup. More than one part may be visible; ties and unknown words fail.</summary>
    public static StoryChapterReading? Read(PictureOcr picture, IReadOnlyList<StoryChapterCandidate> catalogue,
        Func<SKRectI, bool?> checkbox, DateTimeOffset? readAt = null, Func<SKRectI, bool>? failed = null)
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
        var byId = chapter.Parts.ToDictionary(p => p.Id, StringComparer.Ordinal);
        chapter = chapter with { Parts = StoryPartOrder.Order(chapter.Id, chapter.Parts.Select(p => p.Id).ToList(), id => byId[id].Needs, id => byId[id].FromWiki).Select(id => byId[id]).ToList() };
        var main = lines.First(l => StoryScreen.Has(l.Text, "Main objectives") && l.X < w * 0.4 && l.Y >= h * 0.23);
        // The boxes stand by the heading's first word, not its line: Windows reads the green triangle the game puts before
        // it on some screens as a letter, which starts the line 26 px further left.
        var left = main.Words.FirstOrDefault(word => Fold(word.Text) == "main")?.X ?? main.X;
        var optional = lines.Where(l => StoryScreen.Has(l.Text, "Optional objectives") && l.X < w * 0.4 && l.Y > main.Y).MinBy(l => l.Y);
        var end = lines.Where(l => StoryScreen.Has(l.Text, "Related items") && l.X < w * 0.4 && l.Y > main.Y)
            .Select(l => l.Y).DefaultIfEmpty(h * 0.94).Min();
        var scale = Math.Min(w / 2560.0, h / 1440.0);
        var size = Math.Max(10, (int)Math.Round(26 * scale));
        var matches = new List<(int Part, StoryObjectiveCandidate Objective, bool Ticked, bool Failed)>();
        var ties = new List<(int Box, List<(int Part, StoryObjectiveCandidate Objective)> Same, List<(int Part, StoryObjectiveCandidate Objective)> Best, string Text)>();
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        var uncertain = false;
        foreach (var line in lines.Where(l => l.Y > main.Bottom && l.Bottom < end && l.X >= left + 30 * scale
                     && l.X < left + 150 * scale).OrderBy(l => l.Y))
        {
            var isOptional = optional is not null && line.Y > optional.Bottom;
            if (optional is not null && Math.Abs(line.Y - optional.Y) < optional.H)
                continue;
            var x = (int)Math.Round(left + 47 * scale);
            var y = (int)Math.Round(line.Y + line.H / 2 - size / 2.0);
            var box = SKRectI.Create(x, y, size, size);
            bool? tick = null;
            var lost = false;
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
                    if (failed?.Invoke(probe) == true)
                    {
                        box = probe;
                        tick = false;
                        lost = true;
                        break;
                    }
                }
                if (tick is not null)
                    break;
            }
            // The smaller hint under an objective has no box and isn't an objective of its own.
            if (tick is null && line.H < main.H * 0.9)
                continue;
            boxes.Add(new StoryBoxReading(box, tick, isOptional) { Failed = lost });
            if (tick is null)
            {
                if (!isOptional)
                    uncertain = true;
                continue;
            }
            var text = CleanObjectiveWords(line.Words.Count > 0
                ? string.Join(" ", line.Words.Where(w => w.X + w.W <= box.Left || w.X >= box.Right).Select(w => w.Text))
                : line.Text);
            // The game puts "(FAILED)" before a failed objective's own words.
            if (lost)
                text = Regex.Replace(text, @"^\W?FAILED\W?\s+", "");
            var candidates = chapter.Parts.SelectMany((p, i) => p.Objectives.Where(o => o.Optional == isOptional)
                .Select(o => (Part: i, Objective: o, Score: Score(text, o)))).Where(c => c.Score.Overlap > 0).ToList();
            var best = candidates.Count == 0 ? (Overlap: 0.0, Facts: 0) : candidates.Max(c => c.Score);
            // The game's data doesn't always call optional what the screen lists there: its line stays its own even so.
            if (candidates.Count > 0 && chapter.Parts.Where(p => !p.FromWiki).SelectMany(p => p.Objectives).Any(o => Score(text, o).Overlap >= best.Overlap))
            {
                candidates.RemoveAll(c => chapter.Parts[c.Part].FromWiki);
                best = candidates.Count == 0 ? (0.0, 0) : candidates.Max(c => c.Score);
            }
            var winners = candidates.Where(c => c.Score == best).ToList();
            // Objectives of the very same words fit alike: a fact such as a part's trader says nothing about which one it is.
            var same = winners.Count == 0 || winners[0].Objective.WordHashes.Count == 0 ? winners : candidates.Where(c => c.Score.Overlap == best.Overlap
                && c.Objective.WordHashes.SequenceEqual(winners[0].Objective.WordHashes)).ToList();
            if (!isOptional && (winners.Count > 1 || same.Count > 1))
                ties.Add((boxes.Count - 1, same.Union(winners).Select(c => (c.Part, c.Objective)).ToList(), winners.Select(c => (c.Part, c.Objective)).ToList(), text));
            else if (winners.Count != 1)
            {
                if (!isOptional)
                    uncertain = true;
            }
            else
            {
                words[winners[0].Objective.Id] = text;
                boxes[^1] = boxes[^1] with { ObjectiveId = winners[0].Objective.Id, Part = winners[0].Part + 1 };
                if (!isOptional)
                    matches.Add((winners[0].Part, winners[0].Objective, tick.Value, lost));
            }
        }
        // A chapter can say the same words in several parts (waiting for a trader's word, three times in one chapter), and the
        // game shows its finished objectives folded, the newest alone, or unfolded, all of them. The lines of the same words and
        // state are told together: they are the parts that fit, where as many fit as there are lines. A line is never a part's
        // that needs one done whose box is still open, however far back; of the others it is the one next to a part the screen
        // shows: needing it, or needing what it needs, as a wait and what it waits for do. An open one needs a shown part
        // itself, and nothing that came after it is on the screen. Where the numbers differ, the best fit's, if there is one.
        var shown = matches.Select(m => chapter.Parts[m.Part].Id).ToHashSet(StringComparer.Ordinal);
        var beside = matches.SelectMany(m => chapter.Parts[m.Part].Needs).Where(byId.ContainsKey).ToHashSet(StringComparer.Ordinal);
        var open = matches.Where(m => !m.Ticked).Select(m => chapter.Parts[m.Part].Id).ToHashSet(StringComparer.Ordinal);
        bool AfterOpen(string id)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var before = new Stack<string>([id]);
            while (before.TryPop(out var at))
                foreach (var need in byId.TryGetValue(at, out var part) ? part.RequiresDone : [])
                {
                    if (open.Contains(need))
                        return true;
                    if (seen.Add(need))
                        before.Push(need);
                }
            return false;
        }
        foreach (var alike in ties.GroupBy(t => (Ticked: boxes[t.Box].Ticked == true, boxes[t.Box].Failed,
                     Same: string.Join(' ', t.Same.Select(f => f.Objective.Id).Order(StringComparer.Ordinal)))).OrderBy(g => g.Key.Ticked).Select(g => g.ToList()).ToList())
        {
            var (first, same, best, _) = alike[0];
            string Id((int Part, StoryObjectiveCandidate Objective) f) => chapter.Parts[f.Part].Id;
            var possible = same.Where(f => !AfterOpen(Id(f)) && matches.All(m => m.Objective.Id != f.Objective.Id)).ToList();
            var following = possible.Where(f => chapter.Parts[f.Part].Needs.Any(shown.Contains)).ToList();
            var newest = following.Where(f => !matches.Any(m => m.Part != f.Part
                && chapter.Parts[m.Part].RequiresDone.Any(chapter.Parts[f.Part].RequiresDone.Contains))).ToList();
            var next = possible.Where(f => beside.Contains(Id(f)) || chapter.Parts[f.Part].Needs.Any(n => shown.Contains(n) || beside.Contains(n))).ToList();
            var fits = new[] { possible, boxes[first].Ticked == true ? [] : following, boxes[first].Ticked == true ? [] : newest, next,
                best.Where(possible.Contains).ToList() }.FirstOrDefault(f => f.Count == alike.Count);
            if (fits is null)
            {
                uncertain = true;
                continue;
            }
            // The game lists the newest first.
            foreach (var ((index, _, _, text), (part, objective)) in alike.Zip(fits.OrderByDescending(f => f.Part)))
            {
                words[objective.Id] = text;
                boxes[index] = boxes[index] with { ObjectiveId = objective.Id, Part = part + 1 };
                matches.Add((part, objective, boxes[index].Ticked == true, boxes[index].Failed));
                if (boxes[index].Ticked != true)
                    open.Add(chapter.Parts[part].Id);
            }
        }
        if (uncertain || matches.Count == 0)
            return new StoryChapterReading(chapter.Id, Enumerable.Repeat(StoryPartState.Unread, chapter.Parts.Count).ToArray())
            {
                Failure = CurrentPartNotIdentified, State = state, ReadAt = readAt, Boxes = boxes,
            };
        var current = matches.Select(m => m.Part).Distinct().Order().ToList();
        var parts = Enumerable.Repeat(StoryPartState.NotStarted, chapter.Parts.Count).ToArray();
        var predecessors = new HashSet<string>(StringComparer.Ordinal);
        var pending = new Stack<string>(current.SelectMany(i => chapter.Parts[i].Needs));
        while (pending.TryPop(out var id))
            if (byId.TryGetValue(id, out var earlier) && predecessors.Add(id))
                foreach (var need in earlier.Needs)
                    pending.Push(need);
        // Some current parts have no links in the catalogue. Keep the main sequence's earlier ids inferred,
        // without letting an outside root's later display number finish the main line.
        var mainLine = chapter.Parts.Where(p => !p.Needs.Any(n => n != chapter.Id)).Select(p => p.Id).ToHashSet(StringComparer.Ordinal);
        while (true)
        {
            var next = chapter.Parts.Where(p => !mainLine.Contains(p.Id) && p.Needs.Any(mainLine.Contains)).Select(p => p.Id).ToList();
            if (next.Count == 0)
                break;
            mainLine.UnionWith(next);
        }
        var visible = current.Select(i => chapter.Parts[i].Id).ToHashSet(StringComparer.Ordinal);
        var firstMain = chapter.Parts.FirstOrDefault(p => mainLine.Contains(p.Id) && visible.Contains(p.Id));
        if (firstMain is not null && !firstMain.Needs.Any(byId.ContainsKey))
            foreach (var earlier in chapter.Parts.Where(p => mainLine.Contains(p.Id)).TakeWhile(p => p.Id != firstMain.Id))
                predecessors.Add(earlier.Id);
        // What a part reached needs failed, and only failed, is a way not taken, never one done: read as done it would open the
        // parts of another ending.
        var lostNeeds = chapter.Parts.Where((p, i) => predecessors.Contains(p.Id) || current.Contains(i)).SelectMany(p => p.Requirements)
            .Where(r => r.States is ["failed"]).Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal);
        for (var i = 0; i < chapter.Parts.Count; i++)
            if (predecessors.Contains(chapter.Parts[i].Id))
                parts[i] = lostNeeds.Contains(chapter.Parts[i].Id) ? StoryPartState.Failed : StoryPartState.Done;
        foreach (var i in current)
        {
            var required = chapter.Parts[i].Objectives.Where(o => !o.Optional).Select(o => o.Id).ToHashSet(StringComparer.Ordinal);
            var seen = matches.Where(m => m.Part == i).ToList();
            // The game lists some required conditions under Optional objectives, so a ticked part is also done where another
            // part on the screen needs it completed.
            var neededDone = current.Any(other => other != i && chapter.Parts[other].RequiresDone.Contains(chapter.Parts[i].Id));
            // One with an open box left is still active.
            if (seen.Any(m => m.Failed) && seen.All(m => m.Failed || m.Ticked))
                parts[i] = StoryPartState.Failed;
            else
                parts[i] = seen.All(m => m.Ticked) && (neededDone || required.SetEquals(seen.Select(m => m.Objective.Id)))
                    ? StoryPartState.Done : StoryPartState.Active;
        }
        MarkProbablyStarted(chapter, parts);
        return new StoryChapterReading(chapter.Id, parts)
        {
            State = state, ReadAt = readAt, Boxes = boxes, ObjectiveWords = words, CurrentParts = current.Where(i => parts[i] != StoryPartState.Failed).Select(i => i + 1).ToList(),
            PartStates = chapter.Parts.Select((p, i) => (p.Id, State: parts[i])).ToDictionary(p => p.Id, p => p.State, StringComparer.Ordinal),
        };
    }

    /// <summary>The parts not on the screen whose needs the parts read as done or active meet: probably started.</summary>
    /// <param name="parts">The chapter's parts as read, in play order; changed in place.</param>
    public static void MarkProbablyStarted(StoryChapterCandidate chapter, StoryPartState[] parts)
    {
        var readStates = chapter.Parts.Select((p, i) => (p.Id, State: parts[i])).ToDictionary(p => p.Id, p => p.State, StringComparer.Ordinal);
        for (var i = 0; i < chapter.Parts.Count; i++)
        {
            var part = chapter.Parts[i];
            if (parts[i] == StoryPartState.NotStarted && !part.FromWiki && part.Requirements.Count > 0
                && part.Requirements.All(r => readStates.TryGetValue(r.QuestId, out var seen)
                    && (seen == StoryPartState.Done && r.States.Contains("complete")
                        || seen == StoryPartState.Active && r.States.Contains("active"))))
                parts[i] = StoryPartState.ProbablyStarted;
        }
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
