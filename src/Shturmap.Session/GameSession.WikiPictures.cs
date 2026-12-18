using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Session;

// The quest view's raid briefs and wiki pictures (docs/QUESTVIEW.md §9, §10): the briefs and the pictures' records come
// with the corrections file (GameData.RaidBrief, GameData.PictureSets); the pictures themselves from the wiki at runtime.
public sealed partial class GameSession
{
    /// <summary>The wiki's pictures of the quests' places: <see cref="QuestPictureFetcher.Cached"/> for what can be shown
    /// at once, <see cref="QuestPictureFetcher.GetAsync"/> for the rest. Null before the session starts.</summary>
    public QuestPictureFetcher? QuestPictures { get; private set; }

    private void OpenQuestPictures() =>
        QuestPictures = new QuestPictureFetcher(QuestPictureFetcher.CreateClient(), paths.WikiPictureCache, message => AppLog.Warn(message));

    /// <summary>How long the active quests must stay as they are before their pictures are fetched: the log's replay at
    /// the start passes through quests that are done a moment later.</summary>
    private static readonly TimeSpan PicturesCalm = TimeSpan.FromSeconds(5);

    private IReadOnlyList<string> _picturesFor = [];
    private int _picturesPending;

    /// <summary>The pictures of the active quests, fetched before a raid needs them: at the start once the data is in,
    /// and when a quest becomes active (owner, 2026-12-11), once the quests have been calm for <see cref="PicturesCalm"/>.
    /// Each file once per run; nothing without picture records.</summary>
    private void PrefetchQuestPictures(IReadOnlyList<string> active)
    {
        _picturesFor = active;
        if (QuestPictures is not { } fetcher || _data is not { QuestCorrections.Pictures.Count: > 0 }
            || Interlocked.Exchange(ref _picturesPending, 1) == 1)
            return;
        _ = Task.Run(async () =>
        {
            IReadOnlyList<string> settled;
            do
            {
                settled = _picturesFor;
                try
                {
                    await Task.Delay(PicturesCalm, _stop.Token);
                }
                catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
                {
                    return;
                }
            }
            while (!ReferenceEquals(settled, _picturesFor));
            Volatile.Write(ref _picturesPending, 0);
            if (_data is { } data)
                fetcher.Prefetch(settled.SelectMany(q => data.PictureSets(q)).SelectMany(s => s.Pictures));
        });
    }

    private static void LogQuestCorrections(GameData data)
    {
        if (data.QuestCorrections is not { } corrections)
            return;
        if (corrections.Problem is { } problem)
        {
            AppLog.Warn($"Quest corrections ({corrections.Source}) not applied: {problem.InEnglish}");
            return;
        }
        var counts = string.Join(", ", corrections.Done.GroupBy(d => d.Status).OrderBy(g => g.Key, StringComparer.Ordinal)
            .Select(g => $"{g.Count()} {g.Key}"));
        AppLog.Info($"Quest corrections, run {corrections.Run} ({corrections.Source}): {(counts.Length > 0 ? counts : "nothing to apply")}; "
                    + $"{corrections.Briefs.Count} raid briefs, {corrections.Pictures.Count} wiki pictures");
    }
}
