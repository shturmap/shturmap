using System.Collections.Concurrent;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Data.Http;
using SkiaSharp;

namespace Shturmap.Data.Wiki;

public enum PictureOutcome
{
    /// <summary>On disk: <see cref="PictureLoad.Path"/>.</summary>
    Shown,

    /// <summary>The wiki answered, but with no picture to show (gone, refused, not an image).</summary>
    Failed,

    /// <summary>No connection, and no saved copy.</summary>
    Offline,
}

public sealed record PictureLoad(PictureOutcome Outcome, string? Path = null);

/// <summary>
/// The wiki's pictures of the quests' places, fetched at runtime and kept in the shared download cache, never bundled
/// (owner, 2026-12-11 to 2026-12-19; docs/DESIGN.md §3, docs/QUESTVIEW.md §10, §11). Each picture is asked at the address
/// the wiki's API gives for it <see cref="Width"/> px wide (imageinfo's thumbnail, never an address built here), naming
/// the quest page it is shown on (the Referer) and Shturmap by its User-Agent; no redirect followed. One queue asks
/// everything, one request at a time: the API <see cref="MinGap"/> after its last request, <see cref="Batch"/> files a
/// request, a picture <see cref="PictureGap"/> after the last picture, and nothing before a Retry-After has passed. The
/// open quest's pictures go first in the order <see cref="Open"/> gives, then those asked for, then the active quests',
/// then the rest (owner, 2026-12-19); while <see cref="Paused"/> (a raid), only the first two. A file is downloaded once
/// and kept until it changes (its SHA-1), which is asked at most every <see cref="CheckAge"/>. A picture is tried once per
/// run: a failure is not tried again until the next start. A refusal (a challenge, 403 or 429) stops every further
/// request of the run; without a connection the queue's background pictures are given up for the run.
/// </summary>
/// <param name="log">Where the refusal is said (the app log).</param>
/// <param name="time">The clock the gaps are kept by: the system's, a test's own.</param>
/// <param name="showsWebP">Whether this PC's picture controls show WebP (Windows' WebP codec), asked once at the first
/// WebP: kept as served where they do, as JPEG where they don't or nothing says.</param>
public sealed class QuestPictureFetcher(HttpClient wiki, string folder, Action<string>? log = null, TimeProvider? time = null,
    Func<Task<bool>>? showsWebP = null)
{
    public static readonly Uri Api = new("https://escapefromtarkov.fandom.com/api.php");

    /// <summary>Where imageinfo's thumbnails are: Fandom's image host, under the wiki's own folder.</summary>
    public const string ImageHost = "static.wikia.nocookie.net";

    public const string ImageFolder = "/escapefromtarkov_gamepedia/";

    /// <summary>The width asked for (owner, 2026-12-18, in place of 640 px).</summary>
    public const int Width = 1600;

    /// <summary>The quality a picture this PC can't show as served is kept at, as JPEG.</summary>
    public const int JpegQuality = 90;

    /// <summary>The API takes up to 50 titles a request.</summary>
    public const int Batch = 50;

    /// <summary>The least time between the end of one API request and the start of the next.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromSeconds(1.1);

    /// <summary>The least time between the end of one picture's download and the start of the next (owner, 2026-12-19).</summary>
    public static readonly TimeSpan PictureGap = TimeSpan.FromSeconds(0.25);

    /// <summary>How long a kept picture is shown without asking whether its file changed.</summary>
    public static readonly TimeSpan CheckAge = TimeSpan.FromDays(7);

    private sealed record Kept(string File, string Sha1, string Thumb, string Body, DateTimeOffset CheckedAt);

    private sealed record Info(string Sha1, Uri Thumb);

    private sealed class RefusedException(string message) : HttpRequestException(message);

    // Where a queued picture stands: the open quest's (by its place in Open's list) before those asked for, before the
    // active quests', before the rest. The last two wait while paused.
    private enum Tier { Open, Asked, Active, Rest }

    private sealed class Queued(QuestPicture picture, TaskCompletionSource<PictureLoad> done, Kept? kept, Tier tier, long seq)
    {
        public QuestPicture Picture { get; } = picture;
        public TaskCompletionSource<PictureLoad> Done { get; } = done;
        public Kept? Kept { get; } = kept;
        public Tier Tier { get; set; } = tier;
        public long Seq { get; set; } = seq;

        /// <summary>Its imageinfo has been asked: what it gave, to download.</summary>
        public bool Checked { get; set; }

        public Info? Info { get; set; }
    }

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lazy<Task<bool>> _showsWebP = new(() => showsWebP is null ? Task.FromResult(false) : showsWebP());
    private readonly ConcurrentDictionary<string, Task<PictureLoad>> _loads = new(StringComparer.Ordinal);
    private readonly object _gate = new();
    private readonly Dictionary<string, Queued> _queue = new(StringComparer.Ordinal);
    private readonly SemaphoreSlim _wake = new(0);
    private Dictionary<string, int> _open = new(StringComparer.Ordinal);
    private long _seq;
    private bool _paused;
    private bool _working;
    private DateTimeOffset _lastApi = DateTimeOffset.MinValue;
    private DateTimeOffset _lastPicture = DateTimeOffset.MinValue;
    private DateTimeOffset _notBefore = DateTimeOffset.MinValue;

    /// <summary>The last request failed for want of a connection (until one succeeds again).</summary>
    public bool Offline { get; private set; }

    /// <summary>The wiki refused a request: nothing more is asked in this run.</summary>
    public bool Refused { get; private set; }

    /// <summary>The requests sent.</summary>
    public int Requests => _requests;

    /// <summary>The pictures downloaded in this run, and their bytes on disk.</summary>
    public int Downloaded => _downloaded;

    public long Bytes => Interlocked.Read(ref _bytes);

    private int _requests;
    private int _downloaded;
    private long _bytes;

    /// <summary>In a raid: the active quests' and the rest's pictures wait; the open quest's and those asked for still
    /// load.</summary>
    public bool Paused
    {
        get => _paused;
        set
        {
            lock (_gate)
                _paused = value;
            Wake();
        }
    }

    public static bool IsWikiPicture(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == ImageHost
        && uri.AbsolutePath.StartsWith(ImageFolder, StringComparison.Ordinal);

    private static bool IsApi(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == Api.IdnHost && uri.AbsolutePath == Api.AbsolutePath;

    /// <summary>A client that GETs only the wiki's API and its pictures, with Shturmap's User-Agent. Redirects are not
    /// followed. The fetcher's queue keeps its requests one at a time and apart.</summary>
    public static HttpClient CreateClient(HttpMessageHandler? transport = null)
    {
        var client = new HttpClient(new WikiOnly(transport ?? new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, AllowAutoRedirect = false }))
        {
            Timeout = TimeSpan.FromSeconds(60),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(CachedHttp.UserAgent);
        return client;
    }

    private sealed class WikiOnly(HttpMessageHandler transport) : DelegatingHandler(transport)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            request.Method == HttpMethod.Get && (IsApi(request.RequestUri) || IsWikiPicture(request.RequestUri))
                ? base.SendAsync(request, ct)
                : Task.FromException<HttpResponseMessage>(new HttpRequestException($"Not asked: {request.RequestUri?.Host} is not the wiki's API or picture host"));
    }

    /// <summary>The kept picture of the file, whatever its age, or null: what can be shown without a connection.</summary>
    public string? Cached(QuestPicture picture) => Read(picture.File) is { } kept ? BodyOf(kept) : null;

    /// <summary>The picture, from the cache or the wiki; asked once per run, ahead of the background.</summary>
    public Task<PictureLoad> GetAsync(QuestPicture picture) => Load([picture], Tier.Asked)[0];

    /// <summary>The open quest's pictures, in objective order: they go before everything else, a raid's pause included;
    /// those of the quest open before fall back among the active quests'.</summary>
    public void Open(IReadOnlyList<QuestPicture> pictures)
    {
        var open = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var picture in pictures)
            open.TryAdd(picture.File, open.Count);
        lock (_gate)
        {
            foreach (var queued in _queue.Values)
                if (queued.Tier == Tier.Asked && _open.ContainsKey(queued.Picture.File) && !open.ContainsKey(queued.Picture.File))
                    queued.Tier = Tier.Active;
            _open = open;
        }
        Wake();
    }

    /// <summary>Fetches the pictures not kept yet, in the background: an active quest's, at the start and when it becomes
    /// active (owner, 2026-12-11); with <paramref name="rest"/>, behind those, every other (owner, 2026-12-19). Ends
    /// when each has its load.</summary>
    public async Task<IReadOnlyList<PictureLoad>> Prefetch(IEnumerable<QuestPicture> pictures, bool rest = false) =>
        await Task.WhenAll(Load(pictures.DistinctBy(p => p.File).ToList(), rest ? Tier.Rest : Tier.Active));

    private IReadOnlyList<Task<PictureLoad>> Load(IReadOnlyList<QuestPicture> pictures, Tier tier)
    {
        var loads = new List<Task<PictureLoad>>();
        var start = false;
        // The files are read before the lock: the start's background reads every kept picture's, and a card or the details
        // asking for one on the window's thread waited for all of them (0.3 s with 1365 kept).
        var read = new Dictionary<string, (Kept? Kept, PictureLoad? Load)>(StringComparer.Ordinal);
        foreach (var picture in pictures)
            if (!_loads.ContainsKey(picture.File) && !read.ContainsKey(picture.File))
                read[picture.File] = ReadKept(picture.File);
        lock (_gate)
        {
            foreach (var picture in pictures)
            {
                if (_loads.TryGetValue(picture.File, out var load))
                {
                    if (_queue.TryGetValue(picture.File, out var queued) && tier < queued.Tier)
                        (queued.Tier, queued.Seq) = (tier, ++_seq);
                    loads.Add(load);
                    continue;
                }
                var done = new TaskCompletionSource<PictureLoad>(TaskCreationOptions.RunContinuationsAsynchronously);
                _loads[picture.File] = done.Task;
                loads.Add(done.Task);
                var (kept, shown) = read[picture.File];
                if (shown is not null)
                    done.TrySetResult(shown);
                else
                    _queue[picture.File] = new Queued(picture, done, kept, tier, ++_seq);
            }
            if (_queue.Count > 0 && !_working)
                start = _working = true;
        }
        if (start)
            _ = Task.Run(WorkAsync);
        else
            Wake();
        return loads;
    }

    // The file's note, and its load where the picture is kept and checked lately enough to be shown without asking.
    private (Kept? Kept, PictureLoad? Load) ReadKept(string file)
    {
        var kept = Read(file);
        return (kept, kept is not null && BodyOf(kept) is { } body && _time.GetUtcNow() - kept.CheckedAt < CheckAge
            ? new(PictureOutcome.Shown, body) : null);
    }

    private void Wake()
    {
        if (_wake.CurrentCount == 0)
            _wake.Release();
    }

    private (int Tier, long Seq) Rank(Queued queued) =>
        _open.TryGetValue(queued.Picture.File, out var at) ? ((int)Tier.Open, at) : ((int)queued.Tier, queued.Seq);

    private bool Waits(Queued queued) => _paused && queued.Tier >= Tier.Active && !_open.ContainsKey(queued.Picture.File);

    // The one worker: the first picture by rank, its batch's imageinfo first where it has none yet, then its download.
    private async Task WorkAsync()
    {
        while (true)
        {
            Queued? next;
            List<Queued>? batch = null;
            lock (_gate)
            {
                if (Refused)
                    foreach (var queued in _queue.Values.ToList())
                        Finish(queued, Fallback(queued, PictureOutcome.Failed));
                var ready = _queue.Values.Where(q => !Waits(q)).OrderBy(Rank).ToList();
                next = ready.FirstOrDefault();
                if (next is { Checked: false })
                {
                    batch = ready.Where(q => !q.Checked).Take(Batch).ToList();
                    foreach (var queued in batch)
                        queued.Checked = true;
                }
            }
            if (next is null)
            {
                await _wake.WaitAsync();
                continue;
            }
            try
            {
                if (batch is not null)
                    await CheckAsync(batch);
                else
                    await FetchAsync(next);
            }
            catch (Exception e)
            {
                // Nothing of a picture's own trouble stops the queue.
                Finish(next, Fallback(next, Network(e) ? PictureOutcome.Offline : PictureOutcome.Failed));
            }
        }
    }

    private async Task CheckAsync(List<Queued> batch)
    {
        Dictionary<string, Info>? infos = null;
        var failure = PictureOutcome.Failed;
        try
        {
            if (!Refused)
            {
                await WaitTurnAsync(_lastApi + MinGap);
                infos = await ImageInfoAsync(batch.Select(b => b.Picture.File).ToList());
            }
        }
        catch (Exception e) when (Network(e))
        {
            failure = PictureOutcome.Offline;
        }
        catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException)
        {
        }
        foreach (var queued in batch)
        {
            if (infos is null || !infos.TryGetValue(queued.Picture.File, out var info))
                Finish(queued, Fallback(queued, infos is null ? failure : PictureOutcome.Failed));
            else if (queued.Kept is { } kept && BodyOf(kept) is { } body && kept.Sha1 == info.Sha1)
            {
                Write(kept with { Thumb = info.Thumb.ToString(), CheckedAt = _time.GetUtcNow() });
                Finish(queued, new(PictureOutcome.Shown, body));
            }
            else
                queued.Info = info;
        }
        if (failure == PictureOutcome.Offline)
            GiveUpBackground();
    }

    private async Task FetchAsync(Queued queued)
    {
        var body = queued.Kept is { } kept ? BodyOf(kept) : null;
        if (queued.Info is not { } info)
        {
            Finish(queued, Fallback(queued, PictureOutcome.Failed));
            return;
        }
        try
        {
            await WaitTurnAsync(_lastPicture + PictureGap);
            Finish(queued, await DownloadAsync(queued.Picture, info, body));
        }
        catch (Exception e) when (Network(e))
        {
            Finish(queued, Fallback(queued, PictureOutcome.Offline));
            GiveUpBackground();
        }
    }

    // Without a connection the background's pictures are not asked in this run; the open quest's still are.
    private void GiveUpBackground()
    {
        lock (_gate)
            foreach (var queued in _queue.Values.Where(q => q.Tier >= Tier.Active && !_open.ContainsKey(q.Picture.File)).ToList())
                Finish(queued, Fallback(queued, PictureOutcome.Offline));
    }

    private async Task WaitTurnAsync(DateTimeOffset after)
    {
        var wait = (after > _notBefore ? after : _notBefore) - _time.GetUtcNow();
        if (wait > TimeSpan.Zero)
            await Task.Delay(wait, _time);
    }

    private PictureLoad Fallback(Queued queued, PictureOutcome failure) =>
        queued.Kept is { } kept && BodyOf(kept) is { } body ? new(PictureOutcome.Shown, body) : new(failure);

    private void Finish(Queued queued, PictureLoad load)
    {
        lock (_gate)
            _queue.Remove(queued.Picture.File);
        queued.Done.TrySetResult(load);
    }

    private async Task<Dictionary<string, Info>> ImageInfoAsync(IReadOnlyList<string> files)
    {
        var query = string.Join("&", new Dictionary<string, string>
        {
            ["action"] = "query", ["prop"] = "imageinfo", ["iiprop"] = "url|sha1|mime",
            ["iiurlwidth"] = Width.ToString(System.Globalization.CultureInfo.InvariantCulture),
            ["titles"] = string.Join("|", files), ["format"] = "json", ["formatversion"] = "2",
        }.Select(p => p.Key + "=" + Uri.EscapeDataString(p.Value)));
        using var response = await SendAsync(new HttpRequestMessage(HttpMethod.Get, new Uri(Api, "?" + query)));
        return ReadInfo(JsonNode.Parse(await response.Content.ReadAsStringAsync()), files);
    }

    // Each asked title through the wiki's normalisation and redirects to its file's imageinfo; only thumbnails on the
    // wiki's own image folder count.
    private static Dictionary<string, Info> ReadInfo(JsonNode? json, IEnumerable<string> asked)
    {
        var query = json?["query"];
        var renamed = new Dictionary<string, string>();
        foreach (var key in new[] { "normalized", "redirects" })
            foreach (var r in query?[key]?.AsArray() ?? [])
                if (r?["from"]?.GetValue<string>() is { } from && r["to"]?.GetValue<string>() is { } to)
                    renamed[from] = to;
        var pages = (query?["pages"]?.AsArray() ?? []).OfType<JsonNode>()
            .Where(p => p["imageinfo"]?.AsArray().Count > 0 && p["title"] is not null)
            .ToDictionary(p => p["title"]!.GetValue<string>());
        var found = new Dictionary<string, Info>(StringComparer.Ordinal);
        foreach (var title in asked)
        {
            var t = title;
            for (var hops = 0; hops < 3 && renamed.TryGetValue(t, out var next); hops++)
                t = next;
            if (!pages.TryGetValue(t, out var page))
                continue;
            var info = page["imageinfo"]![0]!;
            if (Uri.TryCreate(info["thumburl"]?.GetValue<string>(), UriKind.Absolute, out var thumb) && IsWikiPicture(thumb)
                && info["sha1"]?.GetValue<string>() is { Length: > 0 } sha1
                && info["mime"]?.GetValue<string>() is { } mime && mime.StartsWith("image/", StringComparison.Ordinal))
                found[title] = new Info(sha1, thumb);
        }
        return found;
    }

    private async Task<PictureLoad> DownloadAsync(QuestPicture picture, Info info, string? body)
    {
        if (Refused)
            return body is not null ? new(PictureOutcome.Shown, body) : new(PictureOutcome.Failed);
        var request = new HttpRequestMessage(HttpMethod.Get, info.Thumb);
        request.Headers.Referrer = QuestWiki.PageUrl(picture.Page);
        using var response = await SendAsync(request);
        var bytes = await response.Content.ReadAsByteArrayAsync();
        SKEncodedImageFormat format;
        using (var codec = SKCodec.Create(new SKMemoryStream(bytes)))
        {
            if (codec is null)
                return body is not null ? new(PictureOutcome.Shown, body) : new(PictureOutcome.Failed);
            format = codec.EncodedFormat;
        }
        // Kept as served: PNG, JPEG, and WebP where this PC shows it; anything else as JPEG, which every image control
        // shows (a PNG copy of a 1600 px WebP is ten times its size).
        var extension = format switch
        {
            SKEncodedImageFormat.Png => ".png",
            SKEncodedImageFormat.Jpeg => ".jpg",
            SKEncodedImageFormat.Webp when await _showsWebP.Value => ".webp",
            _ => null,
        };
        if (extension is null)
        {
            using var bitmap = SKBitmap.Decode(bytes);
            using var image = SKImage.FromBitmap(bitmap);
            using var jpeg = image.Encode(SKEncodedImageFormat.Jpeg, JpegQuality);
            bytes = jpeg.ToArray();
            extension = ".jpg";
        }
        Directory.CreateDirectory(folder);
        var key = KeyOf(picture.File);
        var path = Path.Combine(folder, key + extension);
        var temp = CachedHttp.TempFor(path);
        try
        {
            await File.WriteAllBytesAsync(temp, bytes);
            await CachedHttp.ReplaceAsync(temp, path);
        }
        finally
        {
            CachedHttp.TryDelete(temp);
        }
        Write(new Kept(picture.File, info.Sha1, info.Thumb.ToString(), key + extension, _time.GetUtcNow()));
        Interlocked.Increment(ref _downloaded);
        Interlocked.Add(ref _bytes, bytes.Length);
        if (body is not null && !string.Equals(body, path, StringComparison.OrdinalIgnoreCase))
            CachedHttp.TryDelete(body);
        return new(PictureOutcome.Shown, path);
    }

    // One request; a refusal stops the run's requests, an answer other than 200 (a redirect included) fails it. Its end
    // starts its host's gap; a Retry-After holds every request until it has passed.
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        if (Refused)
            throw new RefusedException("The wiki refused an earlier request");
        Interlocked.Increment(ref _requests);
        var api = IsApi(request.RequestUri);
        HttpResponseMessage response;
        try
        {
            using (request)
                response = await wiki.SendAsync(request);
        }
        catch (Exception e) when (Network(e))
        {
            Offline = true;
            throw;
        }
        finally
        {
            if (api)
                _lastApi = _time.GetUtcNow();
            else
                _lastPicture = _time.GetUtcNow();
        }
        Offline = false;
        if (response.Headers.RetryAfter is { } retry && (retry.Delta ?? retry.Date - _time.GetUtcNow()) is { } hold && hold > TimeSpan.Zero)
            _notBefore = _time.GetUtcNow() + hold;
        if (response.StatusCode is HttpStatusCode.Forbidden or HttpStatusCode.TooManyRequests || response.Headers.Contains("cf-mitigated"))
        {
            response.Dispose();
            Refused = true;
            log?.Invoke($"The wiki answered {(int)response.StatusCode} for {request.RequestUri?.AbsolutePath}: no more wiki pictures are asked in this run");
            throw new RefusedException($"The wiki answered {(int)response.StatusCode}");
        }
        if (response.StatusCode != HttpStatusCode.OK)
        {
            response.Dispose();
            throw new HttpRequestException($"{request.RequestUri} answered {(int)response.StatusCode}", null, response.StatusCode);
        }
        return response;
    }

    private static bool Network(Exception e) =>
        e is HttpRequestException { StatusCode: null } and not RefusedException || e is TaskCanceledException or TimeoutException or IOException;

    /// <summary>A file's name in the cache: the SHA-1 of its title.</summary>
    private static string KeyOf(string file) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(file)));

    private string? BodyOf(Kept kept)
    {
        var path = Path.Combine(folder, kept.Body);
        return File.Exists(path) ? path : null;
    }

    private Kept? Read(string file)
    {
        try
        {
            var path = Path.Combine(folder, KeyOf(file) + ".json");
            return File.Exists(path) && JsonSerializer.Deserialize<Kept>(File.ReadAllText(path)) is { } kept && kept.File == file
                && Path.GetFileName(kept.Body) == kept.Body ? kept : null;
        }
        catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    // A note that can't be written only means the file is asked about again.
    private void Write(Kept kept)
    {
        var path = Path.Combine(folder, KeyOf(kept.File) + ".json");
        var temp = CachedHttp.TempFor(path);
        try
        {
            Directory.CreateDirectory(folder);
            File.WriteAllText(temp, JsonSerializer.Serialize(kept));
            CachedHttp.Replace(temp, path);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
        }
        finally
        {
            CachedHttp.TryDelete(temp);
        }
    }
}
