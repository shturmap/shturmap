using SkiaSharp;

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
public sealed record StoryChapterReading(string? ChapterId, IReadOnlyList<StoryPartState> Parts);

/// <summary>
/// The story chapter screen's reader (docs/QUESTVIEW.md §19, *The reader's seam*; docs/DESIGN.md §2, *The story chapter
/// screen*), beside <see cref="TasksReader"/>: the menu screenshot pipeline hands it the picture, and it returns the chapter
/// the picture shows and each part's state, or null for a picture of no story chapter screen. Until the owner's sample
/// screenshots define the screen, none is registered (build ruling, 2026-12-19): a developer script's made-up readings go
/// to the same consumer instead.
/// </summary>
public interface IStoryChapterReader
{
    /// <summary>The chapter the picture shows and its parts' states, or null where it shows no story chapter screen.</summary>
    Task<StoryChapterReading?> ReadAsync(SKBitmap picture, CancellationToken ct = default);
}
