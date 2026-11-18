using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shturmap.Cli.Wiki;

/// <summary>A page's current revision as the wiki's API gives it: the title asked for (as tarkov.dev's wikiLink spells
/// it), the title it resolved to (after the wiki's own spelling and redirects), the page and revision ids, the
/// revision before it, and when it was saved.</summary>
internal sealed record WikiRevision(string Asked, string Title, long PageId, long RevId, long ParentId, DateTimeOffset Timestamp);

/// <summary>A revision's source as kept in the cache, with when it was read from the wiki.</summary>
internal sealed record WikiPageSource(string Title, long PageId, long RevId, long ParentId, DateTimeOffset Timestamp, DateTimeOffset ReadAt, string Content);

/// <summary>
/// The developer's wiki-check asks the Escape from Tarkov wiki's MediaWiki API, and nothing else. This is the only
/// code that contacts the wiki, and it lives in the developer CLI only (tools\Shturmap.Cli): the app's own client
/// (Shturmap.Data's CachedHttp) keeps refusing the wiki (AllowedHostsTests). Requests go in batches of
/// <see cref="Batch"/> titles and carry the app's User-Agent; a page's source is kept in the shared cache's wiki
/// folder as &lt;pageid&gt;-&lt;revid&gt;.json, so a revision is downloaded once and old ones stay for later diffs.
/// </summary>
internal sealed class WikiApi(HttpClient http, string cacheFolder)
{
    public static readonly Uri Endpoint = new("https://escapefromtarkov.fandom.com/api.php");

    /// <summary>The API takes up to 50 titles or revision ids per request.</summary>
    public const int Batch = 50;

    /// <summary>The number of requests this instance has sent.</summary>
    public int Requests { get; private set; }

    /// <summary>Where the API's imageinfo puts the wiki's pictures and their thumbnails: Fandom's image host, under the
    /// wiki's own folder.</summary>
    public const string ImageHost = "static.wikia.nocookie.net";

    public const string ImageFolder = "/escapefromtarkov_gamepedia/";

    /// <summary>Only the wiki's API endpoint and the wiki's pictures on its image host, over https.</summary>
    public static bool Allows(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps
        && ((uri.IdnHost == Endpoint.IdnHost && uri.AbsolutePath == Endpoint.AbsolutePath)
            || (uri.IdnHost == ImageHost && uri.AbsolutePath.StartsWith(ImageFolder, StringComparison.Ordinal)));

    /// <summary>A client that sends only where <see cref="Allows"/> lets it, with the given User-Agent.</summary>
    public static HttpClient CreateClient(string userAgent, HttpMessageHandler? transport = null)
    {
        var client = new HttpClient(new WikiOnly(transport ?? new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All }))
        {
            Timeout = TimeSpan.FromSeconds(60),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        return client;
    }

    private sealed class WikiOnly(HttpMessageHandler transport) : DelegatingHandler(transport)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Allows(request.RequestUri)
                ? base.SendAsync(request, ct)
                : Task.FromException<HttpResponseMessage>(new HttpRequestException($"Not asked: {request.RequestUri?.Host} is not the wiki's API or its pictures"));
    }

    /// <summary>The current revision of each title, ids and time only (no content): the cheap ask a later re-check
    /// uses to list the pages that changed since the revisions kept. Titles the wiki has no page for are left out.</summary>
    public async Task<List<WikiRevision>> RevisionIdsAsync(IReadOnlyList<string> titles, CancellationToken ct = default)
    {
        var found = new List<WikiRevision>();
        foreach (var batch in titles.Distinct().Chunk(Batch))
        {
            var json = await QueryAsync(new()
            {
                ["action"] = "query", ["prop"] = "revisions", ["rvprop"] = "ids|timestamp", ["redirects"] = "1",
                ["titles"] = string.Join("|", batch), ["format"] = "json", ["formatversion"] = "2",
            }, ct);
            found.AddRange(Revisions(json, batch));
        }
        return found;
    }

    /// <summary>Reads the ids answer: each asked title through the wiki's normalisation and redirects to its page.</summary>
    internal static IEnumerable<WikiRevision> Revisions(JsonNode? json, IEnumerable<string> asked)
    {
        var query = json?["query"];
        var renamed = new Dictionary<string, string>();
        foreach (var key in new[] { "normalized", "redirects" })
            foreach (var r in query?[key]?.AsArray() ?? [])
                if (r?["from"]?.GetValue<string>() is { } from && r["to"]?.GetValue<string>() is { } to)
                    renamed[from] = to;
        var pages = (query?["pages"]?.AsArray() ?? []).OfType<JsonNode>()
            .Where(p => p["missing"] is null && p["revisions"]?.AsArray().Count > 0)
            .ToDictionary(p => p["title"]!.GetValue<string>());
        foreach (var title in asked)
        {
            var t = title;
            for (var hops = 0; hops < 3 && renamed.TryGetValue(t, out var next); hops++)
                t = next;
            if (!pages.TryGetValue(t, out var page))
                continue;
            var rev = page["revisions"]![0]!;
            yield return new WikiRevision(title, t, page["pageid"]!.GetValue<long>(), rev["revid"]!.GetValue<long>(),
                rev["parentid"]?.GetValue<long>() ?? 0, DateTimeOffset.Parse(rev["timestamp"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    /// <summary>The source of each revision: from the cache where it is kept, else from the wiki (by revision id, so
    /// what comes is the revision the ids named) and then kept.</summary>
    public async Task<List<WikiPageSource>> SourcesAsync(IReadOnlyList<WikiRevision> revisions, CancellationToken ct = default)
    {
        var sources = new List<WikiPageSource>();
        var missing = new List<WikiRevision>();
        foreach (var r in revisions.DistinctBy(r => r.RevId))
        {
            if (Kept(r.PageId, r.RevId) is { } kept)
                sources.Add(kept);
            else
                missing.Add(r);
        }
        foreach (var batch in missing.Chunk(Batch))
        {
            var json = await QueryAsync(new()
            {
                ["action"] = "query", ["prop"] = "revisions", ["rvprop"] = "ids|timestamp|content", ["rvslots"] = "main",
                ["revids"] = string.Join("|", batch.Select(r => r.RevId)), ["format"] = "json", ["formatversion"] = "2",
            }, ct);
            var readAt = DateTimeOffset.UtcNow;
            foreach (var page in (json?["query"]?["pages"]?.AsArray() ?? []).OfType<JsonNode>())
                foreach (var rev in (page["revisions"]?.AsArray() ?? []).OfType<JsonNode>())
                {
                    if (rev["slots"]?["main"]?["content"]?.GetValue<string>() is not { } content)
                        continue;
                    var source = new WikiPageSource(page["title"]!.GetValue<string>(), page["pageid"]!.GetValue<long>(), rev["revid"]!.GetValue<long>(),
                        rev["parentid"]?.GetValue<long>() ?? 0,
                        DateTimeOffset.Parse(rev["timestamp"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture), readAt, content);
                    Keep(source);
                    sources.Add(source);
                }
        }
        return sources;
    }

    /// <summary>Each file's picture as the API's imageinfo gives it: the thumbnail <see cref="ThumbWidth"/> px wide, its
    /// original size and type, and the licence and author where the file page gives them. Titles are asked as
    /// "File:Name.png", <see cref="Batch"/> a request; files the wiki hasn't got are left out.</summary>
    public async Task<List<WikiImageInfo>> ImageInfoAsync(IReadOnlyList<string> fileTitles, CancellationToken ct = default)
    {
        var found = new List<WikiImageInfo>();
        foreach (var batch in fileTitles.Distinct().Chunk(Batch))
        {
            var json = await QueryAsync(new()
            {
                ["action"] = "query", ["prop"] = "imageinfo", ["iiprop"] = "url|size|mime|extmetadata", ["iiurlwidth"] = ThumbWidth.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["titles"] = string.Join("|", batch), ["format"] = "json", ["formatversion"] = "2",
            }, ct);
            found.AddRange(WikiImageInfo.Read(json, batch));
        }
        return found;
    }

    /// <summary>The width of the thumbnails asked for.</summary>
    public const int ThumbWidth = 640;

    /// <summary>The site's licence (siteinfo's rightsinfo): its name and address.</summary>
    public async Task<(string Text, string Url)> SiteLicenceAsync(CancellationToken ct = default)
    {
        var json = await QueryAsync(new() { ["action"] = "query", ["meta"] = "siteinfo", ["siprop"] = "rightsinfo", ["format"] = "json", ["formatversion"] = "2" }, ct);
        var rights = json?["query"]?["rightsinfo"];
        return (rights?["text"]?.GetValue<string>() ?? "", rights?["url"]?.GetValue<string>() ?? "");
    }

    /// <summary>A picture's bytes and type from the image host, or the status it answered with instead; only an image
    /// is taken.</summary>
    public async Task<(byte[]? Bytes, string Mime, System.Net.HttpStatusCode Status)> PictureAsync(Uri url, CancellationToken ct = default)
    {
        Downloads++;
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        // JPEG, PNG or GIF: what the app's image decoder reads everywhere (the host would send WebP to a client that takes it).
        request.Headers.Accept.ParseAdd("image/jpeg,image/png,image/gif;q=0.9");
        using var response = await http.SendAsync(request, ct);
        var mime = response.Content.Headers.ContentType?.MediaType ?? "";
        if (!response.IsSuccessStatusCode || !mime.StartsWith("image/", StringComparison.Ordinal))
            return (null, mime, response.StatusCode);
        return (await response.Content.ReadAsByteArrayAsync(ct), mime, response.StatusCode);
    }

    /// <summary>The number of pictures this instance has downloaded.</summary>
    public int Downloads { get; private set; }

    public string PathOf(long pageId, long revId) => Path.Combine(cacheFolder, $"{pageId}-{revId}.json");

    public WikiPageSource? Kept(long pageId, long revId)
    {
        var path = PathOf(pageId, revId);
        try
        {
            return File.Exists(path) ? JsonSerializer.Deserialize<WikiPageSource>(File.ReadAllText(path)) : null;
        }
        catch (Exception e) when (e is JsonException or IOException)
        {
            return null;
        }
    }

    private void Keep(WikiPageSource source)
    {
        Directory.CreateDirectory(cacheFolder);
        var path = PathOf(source.PageId, source.RevId);
        var temp = path + $".{Environment.ProcessId}.tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(source));
        File.Move(temp, path, overwrite: true);
    }

    private async Task<JsonNode?> QueryAsync(Dictionary<string, string> query, CancellationToken ct)
    {
        Requests++;
        // POST keeps 50 titles out of the address; the API reads a form as it reads a query string.
        using var form = new FormUrlEncodedContent(query);
        using var response = await http.PostAsync(Endpoint, form, ct);
        response.EnsureSuccessStatusCode();
        return JsonNode.Parse(await response.Content.ReadAsStringAsync(ct));
    }
}
