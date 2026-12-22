using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shturmap.Cli.Wiki;

/// <summary>A page's current revision as the wiki's API gives it: the title asked for (as tarkov.dev's wikiLink spells
/// it), the title it resolved to (after the wiki's own spelling and redirects), the page and revision ids, the
/// revision before it, and when it was saved.</summary>
internal sealed record WikiRevision(string Asked, string Title, long PageId, long RevId, long ParentId, DateTimeOffset Timestamp);

/// <summary>A member of a wiki category: an article, or a subcategory ("Category:…").</summary>
internal sealed record WikiMember(long PageId, string Title, bool Subcategory);

/// <summary>A revision's source as kept in the cache, with when it was read from the wiki.</summary>
internal sealed record WikiPageSource(string Title, long PageId, long RevId, long ParentId, DateTimeOffset Timestamp, DateTimeOffset ReadAt, string Content);

/// <summary>
/// The developer's wiki-check asks the Escape from Tarkov wiki's MediaWiki API, and nothing else. It lives in the
/// developer CLI only (tools\Shturmap.Cli); the app asks the wiki only for the quest view's pictures, with a client of
/// its own (Shturmap.Data's QuestPictureFetcher), and its CachedHttp keeps refusing the wiki (AllowedHostsTests). Requests go in batches of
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
    /// wiki's own folder. The review window's browser view loads the pictures there (owner, 2026-11-18); the check run
    /// downloads the thumbnails imageinfo names, each asked with the page it belongs to (owner, 2026-12-13 and
    /// 2026-12-18; <see cref="PictureAsync"/>).</summary>
    public const string ImageHost = "static.wikia.nocookie.net";

    public const string ImageFolder = "/escapefromtarkov_gamepedia/";

    /// <summary>Only the wiki's API endpoint, over https.</summary>
    public static bool Allows(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == Endpoint.IdnHost && uri.AbsolutePath == Endpoint.AbsolutePath;

    /// <summary>A picture of the wiki's own on its image host, over https: the only thumbnail address a sidecar keeps.</summary>
    public static bool IsWikiPicture(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && uri.IdnHost == ImageHost
        && uri.AbsolutePath.StartsWith(ImageFolder, StringComparison.Ordinal);

    /// <summary>The least time between the end of one request to the wiki and the start of the next.</summary>
    public static readonly TimeSpan MinGap = TimeSpan.FromSeconds(1.1);

    /// <summary>A client that sends only where <see cref="Allows"/> lets it (and GETs of the wiki's pictures), with the
    /// given User-Agent, one request at a time and <paramref name="gap"/> apart: by default <see cref="MinGap"/> on the
    /// network and none on a given transport (a test's). Redirects are not followed, so no answer leads elsewhere.</summary>
    public static HttpClient CreateClient(string userAgent, HttpMessageHandler? transport = null, TimeSpan? gap = null)
    {
        var paced = new Paced(transport ?? new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All, AllowAutoRedirect = false },
            gap ?? (transport is null ? MinGap : TimeSpan.Zero));
        var client = new HttpClient(new WikiOnly(paced))
        {
            Timeout = TimeSpan.FromSeconds(60),
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd(userAgent);
        return client;
    }

    private sealed class WikiOnly(HttpMessageHandler transport) : DelegatingHandler(transport)
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Allows(request.RequestUri) || request.Method == HttpMethod.Get && IsWikiPicture(request.RequestUri)
                ? base.SendAsync(request, ct)
                : Task.FromException<HttpResponseMessage>(new HttpRequestException($"Not asked: {request.RequestUri?.Host} is not the wiki's API"));
    }

    // Sequential, and the gap between one answer's end and the next request's start.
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
                // The whole answer is read before the next request starts.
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

    /// <summary>The wiki page's own address, the Referer a picture request names (the page the picture belongs to).</summary>
    public static Uri PageUrl(string title) =>
        new("https://escapefromtarkov.fandom.com/wiki/" + Uri.EscapeDataString(title.Replace(' ', '_')).Replace("%2F", "/", StringComparison.Ordinal)
            .Replace("%3A", ":", StringComparison.Ordinal));

    /// <summary>The image host refused (a challenge, 403 or 429): no further picture is asked in this run.</summary>
    public sealed class Refused(string message) : HttpRequestException(message);

    /// <summary>
    /// A picture's bytes from the address imageinfo gave (never one built here), asked with the Referer of the wiki page
    /// it belongs to and Shturmap's own User-Agent. A challenge, 403 or 429 throws <see cref="Refused"/>.
    /// </summary>
    public async Task<(byte[] Bytes, string Mime)> PictureAsync(Uri thumb, string pageTitle, CancellationToken ct = default)
    {
        if (!IsWikiPicture(thumb))
            throw new ArgumentException("Not one of the wiki's pictures: " + thumb.Host);
        Requests++;
        using var request = new HttpRequestMessage(HttpMethod.Get, thumb);
        request.Headers.Referrer = PageUrl(pageTitle);
        using var response = await http.SendAsync(request, ct);
        if (response.StatusCode is System.Net.HttpStatusCode.Forbidden or System.Net.HttpStatusCode.TooManyRequests
            || response.Headers.Contains("cf-mitigated"))
            throw new Refused($"the image host answered {(int)response.StatusCode} for {thumb.AbsolutePath}");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadAsByteArrayAsync(ct), response.Content.Headers.ContentType?.MediaType ?? "");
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

    /// <summary>The current revision of each page by its id, ids and time only: what the story check compares the
    /// revisions it read with. A page the wiki no longer has is left out.</summary>
    public async Task<Dictionary<long, WikiRevision>> PageRevisionsAsync(IReadOnlyList<long> pages, CancellationToken ct = default)
    {
        var found = new Dictionary<long, WikiRevision>();
        foreach (var batch in pages.Distinct().Chunk(Batch))
        {
            var json = await QueryAsync(new()
            {
                ["action"] = "query", ["prop"] = "revisions", ["rvprop"] = "ids|timestamp",
                ["pageids"] = string.Join("|", batch), ["format"] = "json", ["formatversion"] = "2",
            }, ct);
            var titles = (json?["query"]?["pages"]?.AsArray() ?? []).OfType<JsonNode>().Select(p => p["title"]?.GetValue<string>()).OfType<string>();
            foreach (var revision in Revisions(json, titles.ToList()))
                found[revision.PageId] = revision;
        }
        return found;
    }

    /// <summary>The API's list=categorymembers takes up to 500 members per request.</summary>
    public const int MembersBatch = 500;

    /// <summary>The articles and subcategories of a category ("Category:Quests"), with their page ids, every page of
    /// the answer followed (cmcontinue).</summary>
    public async Task<List<WikiMember>> CategoryMembersAsync(string category, CancellationToken ct = default)
    {
        var found = new List<WikiMember>();
        string? next = null;
        do
        {
            var query = new Dictionary<string, string>
            {
                ["action"] = "query", ["list"] = "categorymembers", ["cmtitle"] = category, ["cmtype"] = "page|subcat", ["cmnamespace"] = "0|14",
                ["cmprop"] = "ids|title|type", ["cmlimit"] = MembersBatch.ToString(System.Globalization.CultureInfo.InvariantCulture), ["format"] = "json", ["formatversion"] = "2",
            };
            if (next is not null)
                query["cmcontinue"] = next;
            var json = await QueryAsync(query, ct);
            found.AddRange(Members(json));
            next = json?["continue"]?["cmcontinue"]?.GetValue<string>();
        }
        while (next is not null);
        return found;
    }

    /// <summary>Reads a categorymembers answer: articles (namespace 0) and subcategories (14).</summary>
    internal static IEnumerable<WikiMember> Members(JsonNode? json) =>
        (json?["query"]?["categorymembers"]?.AsArray() ?? []).OfType<JsonNode>()
            .Where(m => m["ns"]?.GetValue<int>() is 0 or 14 && m["title"] is not null && m["pageid"] is not null)
            .Select(m => new WikiMember(m["pageid"]!.GetValue<long>(), m["title"]!.GetValue<string>(), m["ns"]!.GetValue<int>() == 14));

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

    /// <summary>Each file's picture as the API's imageinfo gives it: the thumbnail <paramref name="width"/> px wide
    /// (<see cref="ThumbWidth"/> unless given), its
    /// original size and type, and the licence and author where the file page gives them. Titles are asked as
    /// "File:Name.png", <see cref="Batch"/> a request; files the wiki hasn't got are left out.</summary>
    public async Task<List<WikiImageInfo>> ImageInfoAsync(IReadOnlyList<string> fileTitles, CancellationToken ct = default, int width = ThumbWidth)
    {
        var found = new List<WikiImageInfo>();
        foreach (var batch in fileTitles.Distinct().Chunk(Batch))
        {
            var json = await QueryAsync(new()
            {
                ["action"] = "query", ["prop"] = "imageinfo", ["iiprop"] = "url|size|mime|sha1|extmetadata", ["iiurlwidth"] = width.ToString(System.Globalization.CultureInfo.InvariantCulture),
                ["titles"] = string.Join("|", batch), ["format"] = "json", ["formatversion"] = "2",
            }, ct);
            found.AddRange(WikiImageInfo.Read(json, batch));
        }
        return found;
    }

    /// <summary>A file page as the credits need it: its source (the licensing template, an author where the page names
    /// one) and the file's uploader and SHA-1, from imageinfo.</summary>
    public sealed record FilePage(string Asked, string Title, string Content, string? Uploader, string? Sha1, string? Url);

    /// <summary>The file pages of these titles ("File:Name.png"), <see cref="Batch"/> a request: their source and the
    /// uploader of the current file. Files the wiki hasn't got are left out.</summary>
    public async Task<List<FilePage>> FilePagesAsync(IReadOnlyList<string> fileTitles, CancellationToken ct = default)
    {
        var found = new List<FilePage>();
        foreach (var batch in fileTitles.Distinct().Chunk(Batch))
        {
            var json = await QueryAsync(new()
            {
                ["action"] = "query", ["prop"] = "revisions|imageinfo", ["rvprop"] = "content", ["rvslots"] = "main", ["iiprop"] = "user|sha1|url",
                ["titles"] = string.Join("|", batch), ["format"] = "json", ["formatversion"] = "2",
            }, ct);
            var query = json?["query"];
            var renamed = new Dictionary<string, string>();
            foreach (var r in query?["normalized"]?.AsArray() ?? [])
                if (r?["from"]?.GetValue<string>() is { } from && r["to"]?.GetValue<string>() is { } to)
                    renamed[from] = to;
            var pages = (query?["pages"]?.AsArray() ?? []).OfType<JsonNode>().Where(p => p["missing"] is null && p["title"] is not null)
                .ToDictionary(p => p["title"]!.GetValue<string>());
            foreach (var asked in batch)
            {
                if (!pages.TryGetValue(renamed.GetValueOrDefault(asked, asked), out var page))
                    continue;
                var info = page["imageinfo"]?[0];
                found.Add(new FilePage(asked, page["title"]!.GetValue<string>(),
                    page["revisions"]?[0]?["slots"]?["main"]?["content"]?.GetValue<string>() ?? "",
                    info?["user"]?.GetValue<string>(), info?["sha1"]?.GetValue<string>(), info?["descriptionurl"]?.GetValue<string>()));
            }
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
