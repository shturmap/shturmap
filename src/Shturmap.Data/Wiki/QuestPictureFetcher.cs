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
/// (owner, 2026-12-11 to 2026-12-18; docs/DESIGN.md §3, docs/QUESTVIEW.md §10, §11). Each picture is asked at the address
/// the wiki's API gives for it <see cref="Width"/> px wide (imageinfo's thumbnail, never an address built here), naming
/// the quest page it is shown on (the Referer) and Shturmap by its User-Agent; one request at a time, <see cref="MinGap"/>
/// apart, no redirect followed. A file is downloaded once and kept until it changes (its SHA-1), which is asked at most
/// every <see cref="CheckAge"/>, <see cref="Batch"/> files a request. A picture is tried once per run: a failure is not
/// tried again until the next start. A refusal (a challenge, 403 or 429) stops every further request of the run.
/// </summary>
/// <param name="log">Where the refusal is said (the app log).</param>
public sealed class QuestPictureFetcher(HttpClient wiki, string folder, Action<string>? log = null)
{
    public static readonly Uri Api = new("https://escapefromtarkov.fandom.com/api.php");

    /// <summary>Where imageinfo's thumbnails are: Fandom's image host, under the wiki's own folder.</summary>
    public const string ImageHost = "static.wikia.nocookie.net";

    public const string ImageFolder = "/escapefromtarkov_gamepedia/";

    /// <summary>The width asked for (owner, 2026-12-18, in place of 640 px).</summary>
    public const int Width = 1600;

    /// <summary>The API takes up to 50 titles a request.</summary>
    public const int Batch = 50;

    /// <summary>The least time between the end of one request and the start of the next.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromSeconds(1.1);

    /// <summary>How long a kept picture is shown without asking whether its file changed.</summary>
    public static readonly TimeSpan CheckAge = TimeSpan.FromDays(7);

    private sealed record Kept(string File, string Sha1, string Thumb, string Body, DateTimeOffset CheckedAt);

    private sealed record Info(string Sha1, Uri Thumb);

    private sealed class RefusedException(string message) : HttpRequestException(message);

    private readonly ConcurrentDictionary<string, Task<PictureLoad>> _loads = new(StringComparer.Ordinal);

    /// <summary>The last request failed for want of a connection (until one succeeds again).</summary>
    public bool Offline { get; private set; }

    /// <summary>The wiki refused a request: nothing more is asked in this run.</summary>
    public bool Refused { get; private set; }

    /// <summary>The requests sent.</summary>
    public int Requests => _requests;

    private int _requests;

    public static bool IsWikiPicture(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == ImageHost
        && uri.AbsolutePath.StartsWith(ImageFolder, StringComparison.Ordinal);

    private static bool IsApi(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == Api.IdnHost && uri.AbsolutePath == Api.AbsolutePath;

    /// <summary>A client that GETs only the wiki's API and its pictures, with Shturmap's User-Agent, one request at a time
    /// and <paramref name="gap"/> apart: <see cref="MinGap"/> on the network, none on a test's transport unless given.
    /// Redirects are not followed.</summary>
    public static HttpClient CreateClient(HttpMessageHandler? transport = null, TimeSpan? gap = null)
    {
        var paced = new Paced(transport ?? new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.All, AllowAutoRedirect = false },
            gap ?? (transport is null ? MinGap : TimeSpan.Zero));
        var client = new HttpClient(new WikiOnly(paced)) { Timeout = TimeSpan.FromSeconds(60) };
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

    // Sequential, with the gap between one answer's end and the next request's start.
    private sealed class Paced(HttpMessageHandler transport, TimeSpan gap) : DelegatingHandler(transport)
    {
        private readonly SemaphoreSlim _one = new(1, 1);
        private DateTimeOffset _last = DateTimeOffset.MinValue;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            await _one.WaitAsync(ct);
            try
            {
                var wait = _last + gap - DateTimeOffset.UtcNow;
                if (wait > TimeSpan.Zero)
                    await Task.Delay(wait, ct);
                var response = await base.SendAsync(request, ct);
                await response.Content.LoadIntoBufferAsync(ct);
                return response;
            }
            finally
            {
                _last = DateTimeOffset.UtcNow;
                _one.Release();
            }
        }
    }

    /// <summary>The kept picture of the file, whatever its age, or null: what can be shown without a connection.</summary>
    public string? Cached(QuestPicture picture) => Read(picture.File) is { } kept ? BodyOf(kept) : null;

    /// <summary>The picture, from the cache or the wiki; asked once per run.</summary>
    public Task<PictureLoad> GetAsync(QuestPicture picture) => Load([picture])[0];

    /// <summary>Fetches the pictures not kept yet, in the background: an active quest's, at the start and when it becomes
    /// active (owner, 2026-12-11).</summary>
    public void Prefetch(IEnumerable<QuestPicture> pictures) => _ = Load(pictures.DistinctBy(p => p.File).ToList());

    private IReadOnlyList<Task<PictureLoad>> Load(IReadOnlyList<QuestPicture> pictures)
    {
        var mine = new List<(QuestPicture Picture, TaskCompletionSource<PictureLoad> Done)>();
        var loads = pictures.Select(p =>
        {
            var done = new TaskCompletionSource<PictureLoad>(TaskCreationOptions.RunContinuationsAsynchronously);
            var load = _loads.GetOrAdd(p.File, done.Task);
            if (load == done.Task)
                mine.Add((p, done));
            return load;
        }).ToList();
        if (mine.Count > 0)
            _ = Task.Run(() => RunAsync(mine));
        return loads;
    }

    private async Task RunAsync(List<(QuestPicture Picture, TaskCompletionSource<PictureLoad> Done)> work)
    {
        var check = new List<(QuestPicture Picture, TaskCompletionSource<PictureLoad> Done, Kept? Kept)>();
        foreach (var (picture, done) in work)
        {
            var kept = Read(picture.File);
            if (kept is not null && BodyOf(kept) is { } body && DateTimeOffset.UtcNow - kept.CheckedAt < CheckAge)
                done.TrySetResult(new(PictureOutcome.Shown, body));
            else
                check.Add((picture, done, kept));
        }
        foreach (var batch in check.Chunk(Batch))
        {
            Dictionary<string, Info>? infos = null;
            var failure = PictureOutcome.Failed;
            try
            {
                if (!Refused)
                    infos = await ImageInfoAsync(batch.Select(b => b.Picture.File).ToList());
            }
            catch (Exception e) when (Network(e))
            {
                failure = PictureOutcome.Offline;
            }
            catch (Exception e) when (e is HttpRequestException or JsonException or InvalidOperationException)
            {
            }
            foreach (var (picture, done, kept) in batch)
            {
                var body = kept is null ? null : BodyOf(kept);
                try
                {
                    if (infos is null || !infos.TryGetValue(picture.File, out var info))
                        done.TrySetResult(body is not null ? new(PictureOutcome.Shown, body) : new(infos is null ? failure : PictureOutcome.Failed));
                    else if (body is not null && kept!.Sha1 == info.Sha1)
                    {
                        Write(kept with { Thumb = info.Thumb.ToString(), CheckedAt = DateTimeOffset.UtcNow });
                        done.TrySetResult(new(PictureOutcome.Shown, body));
                    }
                    else
                        done.TrySetResult(await DownloadAsync(picture, info, body));
                }
                catch (Exception e)
                {
                    done.TrySetResult(body is not null ? new(PictureOutcome.Shown, body) : new(Network(e) ? PictureOutcome.Offline : PictureOutcome.Failed));
                }
            }
        }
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
        var mime = response.Content.Headers.ContentType?.MediaType;
        using (var codec = SKCodec.Create(new SKMemoryStream(bytes)))
            if (codec is null)
                return body is not null ? new(PictureOutcome.Shown, body) : new(PictureOutcome.Failed);
        // PNG and JPEG are kept as they came; anything else (WebP) as PNG, which every image control shows.
        var extension = mime switch { "image/png" => ".png", "image/jpeg" => ".jpg", _ => null };
        if (extension is null)
        {
            using var bitmap = SKBitmap.Decode(bytes);
            using var image = SKImage.FromBitmap(bitmap);
            using var png = image.Encode(SKEncodedImageFormat.Png, 100);
            bytes = png.ToArray();
            extension = ".png";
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
        Write(new Kept(picture.File, info.Sha1, info.Thumb.ToString(), key + extension, DateTimeOffset.UtcNow));
        if (body is not null && !string.Equals(body, path, StringComparison.OrdinalIgnoreCase))
            CachedHttp.TryDelete(body);
        return new(PictureOutcome.Shown, path);
    }

    // One request; a refusal stops the run's requests, an answer other than 200 (a redirect included) fails it.
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        if (Refused)
            throw new RefusedException("The wiki refused an earlier request");
        Interlocked.Increment(ref _requests);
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
        Offline = false;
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
