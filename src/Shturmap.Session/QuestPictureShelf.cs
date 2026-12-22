using Shturmap.Data.Wiki;

namespace Shturmap.Session;

public enum PictureFrameState
{
    /// <summary>The picture, from <see cref="PictureFrame.Path"/>.</summary>
    Picture,

    /// <summary>Loading picture…, with the quiet sweep.</summary>
    Loading,

    /// <summary>The sign, Picture didn't load. and Open on the wiki.</summary>
    Failed,
}

/// <summary>A frame of an objective's pictures: the picture, its number within the frames of its set, and its state.</summary>
public sealed record PictureFrame(QuestPicture Picture, int Number, int Of, PictureFrameState State, string? Path = null);

/// <summary>A set's frames under its objective.</summary>
public sealed record PictureShelfSet(QuestPictureSet Set, IReadOnlyList<PictureFrame> Frames);

/// <summary>What the details show of a quest's pictures: the sets with frames, or one line in their place
/// (<see cref="OfflineLine"/>); neither where the quest has no pictures.</summary>
public sealed record PictureShelf(IReadOnlyList<PictureShelfSet> Sets, string? OfflineLine)
{
    public static PictureShelf None { get; } = new([], null);
}

/// <summary>A quest's pictures in the middle (docs/QUESTVIEW.md §16): every frame numbered across the quest, 1 to n, or
/// one line in their place.</summary>
public sealed record PictureBoardFrames(IReadOnlyList<PictureFrame> Frames, string? OfflineLine)
{
    public static PictureBoardFrames None { get; } = new([], null);
}

/// <summary>A credit line for the pictures of a quest under one licence, and the wiki page they stand on.</summary>
public sealed record PictureCredits(string Line, Uri Page);

/// <summary>
/// Which pictures the details show, and how (docs/QUESTVIEW.md §10, *States*, *Rendering and availability*). A kept
/// picture shows, offline too. Online, a pending one is Loading and a failed one the failed frame. Offline, what isn't
/// kept is left out, without empty frames, and where nothing is kept one line stands in place of all frames. A set
/// with no frame left has no slot.
/// </summary>
public static class QuestPictureShelf
{
    /// <param name="loads">Each picture's load: null while it is pending.</param>
    /// <param name="offline">No connection now (<see cref="QuestPictureFetcher.Offline"/>).</param>
    public static PictureShelf Plan(IReadOnlyList<QuestPictureSet> sets, Func<QuestPicture, PictureLoad?> loads, bool offline, bool inRaid)
    {
        if (sets.Count == 0)
            return PictureShelf.None;
        var shelf = new List<PictureShelfSet>();
        foreach (var set in sets)
        {
            var shown = new List<(QuestPicture Picture, PictureFrameState State, string? Path)>();
            // Never without its author's name: the credits couldn't give it (QuestWiki leaves such a record out too).
            foreach (var picture in set.Pictures.Where(p => !string.IsNullOrWhiteSpace(p.Uploader)))
            {
                var load = loads(picture);
                if (load is { Outcome: PictureOutcome.Shown, Path: { } path })
                    shown.Add((picture, PictureFrameState.Picture, path));
                else if (!offline)
                    shown.Add((picture, load is null ? PictureFrameState.Loading : PictureFrameState.Failed, null));
            }
            if (shown.Count > 0)
                shelf.Add(new(set, shown.Select((f, i) => new PictureFrame(f.Picture, i + 1, shown.Count, f.State, f.Path)).ToList()));
        }
        if (shelf.Count == 0 && offline)
            return new([], inRaid ? SessionTexts.QuestViewPicturesOfflineInRaid : SessionTexts.QuestViewPicturesOffline);
        return new(shelf, null);
    }

    /// <summary>
    /// All of a quest's pictures for the middle (§16, *All pictures*): in objective order (a set whose objective isn't in
    /// <paramref name="objectives"/> after the rest) and each set's order, a file once, numbered 1 to n across the quest.
    /// </summary>
    public static PictureBoardFrames Board(PictureShelf shelf, IReadOnlyList<string> objectives)
    {
        var order = objectives.Select((o, i) => (o, i)).GroupBy(p => p.o, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.First().i, StringComparer.Ordinal);
        var frames = shelf.Sets
            .Select((set, i) => (set, i))
            .OrderBy(p => order.GetValueOrDefault(p.set.Set.Objective, int.MaxValue)).ThenBy(p => p.i)
            .SelectMany(p => p.set.Frames)
            .DistinctBy(f => f.Picture.File, StringComparer.OrdinalIgnoreCase)
            .ToList();
        return new(frames.Select((f, i) => f with { Number = i + 1, Of = frames.Count }).ToList(), shelf.OfflineLine);
    }

    /// <summary>
    /// The shelf as the details show it: a picture that several of the objectives share stands once, under the first of them
    /// that shows it at once, not behind its fold of other maps (build ruling, 2026-12-22; §10). As that one is done and
    /// folds away, the picture stands under the next.
    /// </summary>
    /// <param name="objectives">The objectives with a row, from the top: the open ones, then those done.</param>
    public static PictureShelf Once(PictureShelf shelf, IReadOnlyList<string> objectives)
    {
        var at = objectives.Distinct(StringComparer.Ordinal).Select((o, i) => (o, i)).ToDictionary(p => p.o, p => p.i, StringComparer.Ordinal);
        var under = shelf.Sets.Where(s => at.ContainsKey(s.Set.Objective)).OrderBy(s => s.Set.Elsewhere).ThenBy(s => at[s.Set.Objective])
            .SelectMany(s => s.Frames.Select(f => (f.Picture.File, Set: s))).DistinctBy(p => p.File, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(p => p.File, p => p.Set, StringComparer.OrdinalIgnoreCase);
        PictureShelfSet Kept(PictureShelfSet set)
        {
            var frames = set.Frames.Where(f => ReferenceEquals(under[f.Picture.File], set)).ToList();
            return frames.Count == set.Frames.Count ? set : set with { Frames = frames.Select((f, i) => f with { Number = i + 1, Of = frames.Count }).ToList() };
        }
        return shelf with { Sets = shelf.Sets.Select(s => at.ContainsKey(s.Set.Objective) ? Kept(s) : s).Where(s => s.Frames.Count > 0).ToList() };
    }

    /// <summary>
    /// The raid details' landmarks (§8): the picture sets of the open objectives, one per place, in the sets' order. Two
    /// objectives at one place show it once; a set without a place is its objective's own.
    /// </summary>
    public static IReadOnlyList<QuestPictureSet> Landmarks(IReadOnlyList<QuestPictureSet> sets, IReadOnlySet<string> openObjectives) =>
        sets.Where(s => openObjectives.Contains(s.Objective))
            .DistinctBy(s => s.Place is { Length: > 0 } place ? "place:" + place : "objective:" + s.Objective)
            .ToList();

    /// <summary>The larger view's line under the picture: the objective, its map and the place, the place left out with
    /// its separator where there is none, and the map too where its text already names it (the quest card's rule).</summary>
    public static string Context(string objective, string map, string? place) =>
        string.IsNullOrEmpty(map) ? objective
        : string.IsNullOrEmpty(place)
            ? SessionTexts.QuestViewPictureContextNoPlace(objective: objective, map: map)
            : SessionTexts.QuestViewPictureContext(objective: objective, map: map, place: place);

    /// <summary>The credit under a picture: its uploader and the wiki, and its licence where the record carries one, the
    /// licence's name kept whole on its line ("CC BY-SA 3.0" never breaks after "BY-"): its spaces no-break, a word joiner
    /// after each hyphen.</summary>
    public static string Credit(QuestPicture picture) =>
        string.IsNullOrWhiteSpace(picture.Licence)
            ? SessionTexts.QuestViewPictureCreditNoLicence(uploader: picture.Uploader)
            : SessionTexts.QuestViewPictureCredit(uploader: picture.Uploader, licence: Whole(picture.Licence));

    /// <summary>
    /// The quest's credit lines for the pictures under the objectives shown, in their order (owner, 2026-12-22; §10): one per
    /// licence, naming every uploader once. They link to the wiki page the pictures stand on, the quest's or a story part's
    /// chapter's; the large view has each picture's own credit with its file's page.
    /// </summary>
    /// <param name="objectives">The objectives whose thumbnails show now, from the top; not those folded away.</param>
    public static IReadOnlyList<PictureCredits> Credits(PictureShelf shelf, IReadOnlyList<string> objectives) =>
        objectives.Distinct(StringComparer.Ordinal).SelectMany(o => shelf.Sets.Where(s => s.Set.Objective == o)).SelectMany(s => s.Frames).Select(f => f.Picture)
            .GroupBy(p => p.Licence?.Trim() ?? "", StringComparer.Ordinal)
            .Select(g =>
            {
                var uploaders = string.Join(SessionTexts.QuestViewPicturesCreditSeparator, g.Select(p => p.Uploader).Distinct(StringComparer.Ordinal));
                return new PictureCredits(g.Key.Length == 0 ? SessionTexts.QuestViewPicturesCreditNoLicence(uploaders: uploaders)
                    : SessionTexts.QuestViewPicturesCredit(uploaders: uploaders, licence: Whole(g.Key)), QuestWiki.PageUrl(g.First().Page));
            })
            .ToList();

    private static string Whole(string licence) => licence.Replace(' ', '\u00A0').Replace("-", "-\u2060", StringComparison.Ordinal);
}
