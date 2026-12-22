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

    /// <summary>A picture's load ended (shown, failed or offline): the details showing it are drawn again. Raised off the
    /// window's thread.</summary>
    public event Action? QuestPicturesChanged;

    // The pictures whose load is watched already, so each ends in one change.
    private readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> _picturesWatched = new(StringComparer.Ordinal);

    // A quest's brief and picture sets as laid out for the raid's map, kept so the details, asked again with every change
    // of the session, see the same ones and stay as they are.
    private sealed record WikiPlaces(GameData Data, string? RaidMap, string Language)
    {
        public System.Collections.Concurrent.ConcurrentDictionary<string, RaidBrief?> Briefs { get; } = new(StringComparer.Ordinal);

        public System.Collections.Concurrent.ConcurrentDictionary<string, IReadOnlyList<QuestPictureSet>> Sets { get; } = new(StringComparer.Ordinal);
    }

    private WikiPlaces? _wikiPlaces;

    private WikiPlaces PlacesOf(GameData data)
    {
        var (map, language) = (_raidMap?.Id, Shturmap.Core.UiLanguage.Code);
        return _wikiPlaces is { } kept && ReferenceEquals(kept.Data, data) && kept.RaidMap == map && kept.Language == language
            ? kept : _wikiPlaces = new(data, map, language);
    }

    /// <summary>The quest's raid brief in the language in use, else its English one; null without one (§9, §11). In a raid
    /// the lines of its map come first (§23).</summary>
    public RaidBrief? QuestBrief(GameData data, string quest) =>
        MadeUpBrief(quest) ?? PlacesOf(data).Briefs.GetOrAdd(quest, q => data.RaidBrief(q, Shturmap.Core.UiLanguage.Code) is { } brief
            ? QuestWikiPlaces.Ordered(data, brief, _raidMap?.Id) : null);

    /// <summary>The quest's facts the wiki and tarkov.dev disagree on, from the corrections file (§7.4).</summary>
    public IReadOnlyList<SourcesDifference> QuestSourcesOf(GameData data, string quest) => MadeUpDifferences(quest) ?? QuestSources.Of(data, quest);

    /// <summary>The wiki's picture sets of the quest's objectives' places (§10), by map and place, in a raid its map's
    /// first (§23).</summary>
    public IReadOnlyList<QuestPictureSet> QuestPictureSets(GameData data, string quest) =>
        MadeUpPictureSets(quest) ?? PlacesOf(data).Sets.GetOrAdd(quest, q => QuestWikiPlaces.Ordered(data, q, data.PictureSets(q), _raidMap?.Id));

    /// <summary>
    /// What the details show of these sets (<see cref="QuestPictureShelf.Plan"/>): a picture not had yet is asked of the
    /// wiki now, once per run, ahead of every other (§10, *Fetched before a raid*: one not fetched yet loads like any
    /// other), and its end raises <see cref="QuestPicturesChanged"/>.
    /// </summary>
    public PictureShelf QuestPictureShelfOf(IReadOnlyList<QuestPictureSet> sets, bool inRaid)
    {
        if (MadeUpPictureLoads() is { } dev)
            return QuestPictureShelf.Plan(sets, dev.Load, dev.Offline, inRaid);
        if (QuestPictures is not { } fetcher)
            return QuestPictureShelf.Plan(sets, _ => null, offline: false, inRaid);
        fetcher.Open(sets.SelectMany(s => s.Pictures).ToList());
        return QuestPictureShelf.Plan(sets, p => LoadOf(fetcher, p), fetcher.Offline, inRaid);
    }

    private PictureLoad? LoadOf(QuestPictureFetcher fetcher, QuestPicture picture)
    {
        var load = fetcher.GetAsync(picture);
        if (load.IsCompletedSuccessfully)
            return load.Result;
        if (_picturesWatched.TryAdd(picture.File, true))
            _ = load.ContinueWith(_ => QuestPicturesChanged?.Invoke(), TaskScheduler.Default);
        return null;
    }

#if DEVTOOLS
    private RaidBrief? MadeUpBrief(string quest) => DevWiki?.Brief(quest);

    private IReadOnlyList<QuestPictureSet>? MadeUpPictureSets(string quest) => DevWiki?.Sets(quest);

    private IReadOnlyList<SourcesDifference>? MadeUpDifferences(string quest) => DevWiki is { } dev ? dev.Differences(quest) ?? [] : null;

    private (Func<QuestPicture, PictureLoad?> Load, bool Offline)? MadeUpPictureLoads() => DevWiki is { } dev ? (dev.Load, dev.Offline) : null;

    /// <summary>The developer script's made-up briefs and pictures ("wiki demo"), in place of the corrections file's.</summary>
    public DevWikiPictures? DevWiki { get; private set; }

    /// <summary>"wiki demo": made-up briefs and pictures for these quests, drawn into the data folder's dev-wiki; "wiki
    /// off" (no quests): the corrections file's again.</summary>
    public void SetDevWiki(GameData? data, IReadOnlyList<string> quests)
    {
        DevWiki = data is null || quests.Count == 0 ? null : new DevWikiPictures(data, quests, Path.Combine(paths.Root, "dev-wiki"));
        QuestPicturesChanged?.Invoke();
    }

    /// <summary>"wiki pictures …": the made-up pictures' state changed.</summary>
    public void DevWikiChanged() => QuestPicturesChanged?.Invoke();
#else
    private static RaidBrief? MadeUpBrief(string quest) => null;

    private static IReadOnlyList<QuestPictureSet>? MadeUpPictureSets(string quest) => null;

    private static IReadOnlyList<SourcesDifference>? MadeUpDifferences(string quest) => null;

    private static (Func<QuestPicture, PictureLoad?> Load, bool Offline)? MadeUpPictureLoads() => null;
#endif

    private void OpenQuestPictures() =>
        QuestPictures = new QuestPictureFetcher(QuestPictureFetcher.CreateClient(GivesOwnData ? new NoNetwork() : null), paths.WikiPictureCache, message => AppLog.Warn(message),
            showsWebP: ShowsWebPAsync);

    /// <summary>Whether Windows decodes WebP here (its WebP codec, which the window's pictures decode through): a small
    /// WebP made here is decoded once.</summary>
    private static async Task<bool> ShowsWebPAsync()
    {
        try
        {
            using var bitmap = new SkiaSharp.SKBitmap(2, 2);
            bitmap.Erase(SkiaSharp.SKColors.Gray);
            using var image = SkiaSharp.SKImage.FromBitmap(bitmap);
            using var webp = image.Encode(SkiaSharp.SKEncodedImageFormat.Webp, 90);
            using var stream = new Windows.Storage.Streams.InMemoryRandomAccessStream();
            await stream.WriteAsync(System.Runtime.InteropServices.WindowsRuntime.WindowsRuntimeBufferExtensions.AsBuffer(webp.ToArray()));
            stream.Seek(0);
            var decoder = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
            using var decoded = await decoder.GetSoftwareBitmapAsync();
            var shows = decoded.PixelWidth == 2;
            AppLog.Info(shows ? "Wiki pictures: WebP kept as served" : "Wiki pictures: WebP kept as JPEG, as Windows decodes it wrongly here");
            return shows;
        }
        catch (Exception e)
        {
            AppLog.Info($"Wiki pictures: WebP kept as JPEG, as Windows decodes no WebP here ({e.GetType().Name})");
            return false;
        }
    }

    /// <summary>How long the active quests must stay as they are before their pictures are fetched: the log's replay at
    /// the start passes through quests that are done a moment later.</summary>
    private static readonly TimeSpan PicturesCalm = TimeSpan.FromSeconds(5);

    private IReadOnlyList<string> _picturesFor = [];
    private int _picturesPending;
    private int _picturesAll;

    /// <summary>The pictures of the active quests, fetched before a raid needs them: at the start once the data is in,
    /// and when a quest becomes active (owner, 2026-12-11), once the quests have been calm for <see cref="PicturesCalm"/>;
    /// behind them, once per run, every other picture of the corrections file (owner, 2026-12-19). Each file once per
    /// run; nothing without picture records.</summary>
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
            if (_data is not { } data)
                return;
            _ = fetcher.Prefetch(settled.SelectMany(q => data.PictureSets(q)).SelectMany(s => s.Pictures));
            if (Interlocked.Exchange(ref _picturesAll, 1) == 0)
                await PrefetchAllPicturesAsync(fetcher, data);
        });
    }

    // Every picture of the corrections file, in the background behind the active quests': a line at the start and one at
    // the end.
    private static async Task PrefetchAllPicturesAsync(QuestPictureFetcher fetcher, GameData data)
    {
        var all = (data.QuestCorrections?.Pictures ?? []).Select(p => p.Quest).Distinct(StringComparer.Ordinal)
            .SelectMany(q => data.PictureSets(q)).SelectMany(s => s.Pictures).DistinctBy(p => p.File).ToList();
        var kept = all.Count(p => fetcher.Cached(p) is not null);
        var (requests, downloaded, bytes) = (fetcher.Requests, fetcher.Downloaded, fetcher.Bytes);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        AppLog.Info($"Wiki pictures: all {all.Count} in the background, {kept} kept already");
        var loads = await fetcher.Prefetch(all, rest: true);
        var outcomes = string.Join(", ", loads.GroupBy(l => l.Outcome).OrderBy(g => g.Key).Select(g => $"{g.Count()} {g.Key.ToString().ToLowerInvariant()}"));
        AppLog.Info($"Wiki pictures: all {all.Count} done in {watch.Elapsed.TotalSeconds:0} s ({outcomes}); "
                    + $"{fetcher.Downloaded - downloaded} downloaded, {(fetcher.Bytes - bytes) / 1e6:0.0} MB, {fetcher.Requests - requests} requests");
    }

    /// <summary>The background's pictures wait while a raid loads or runs; the open quest's still load (owner,
    /// 2026-12-19).</summary>
    private void PausePicturesInRaid()
    {
        if (QuestPictures is { } pictures)
            pictures.Paused = _tracker.State.Phase != Shturmap.Core.Raid.RaidPhase.Menu;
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
