using System.Net;
using System.Text.Json.Nodes;
using SkiaSharp;
using Shturmap.Data.Http;
using Shturmap.Data.Wiki;

namespace Shturmap.Data.Tests;

// The quest view's wiki pictures against a made-up wiki: no network, generated placeholder pictures, invented titles.
public sealed class QuestPictureFetcherTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("shturmap-wikipics-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private const string Thumbs = "https://static.wikia.nocookie.net/escapefromtarkov_gamepedia/images/";

    private sealed class FakeWiki : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];
        public Dictionary<string, string> Sha1 { get; } = new(StringComparer.Ordinal);
        public Func<HttpRequestMessage, HttpResponseMessage?>? Picture { get; set; }
        public string? ThumbOverride { get; set; }
        public Exception? Fail { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Requests.Add(request);
            if (Fail is { } fail)
                return Task.FromException<HttpResponseMessage>(fail);
            var uri = request.RequestUri!;
            if (uri.AbsolutePath == "/api.php")
            {
                var titles = Uri.UnescapeDataString(uri.Query.Split('&').First(p => p.StartsWith("titles=", StringComparison.Ordinal))[7..]).Split('|');
                var pages = new JsonArray([.. titles.Select(t => (JsonNode)new JsonObject
                {
                    ["title"] = t,
                    ["imageinfo"] = new JsonArray(new JsonObject
                    {
                        ["thumburl"] = ThumbOverride ?? Thumbs + Uri.EscapeDataString(t[5..]) + "/revision/latest/scale-to-width-down/1600",
                        ["sha1"] = Sha1.GetValueOrDefault(t, "sha1-one"), ["mime"] = "image/png",
                    }),
                })]);
                return Task.FromResult(Json(new JsonObject { ["query"] = new JsonObject { ["pages"] = pages } }.ToJsonString()));
            }
            return Task.FromResult(Picture?.Invoke(request) ?? new HttpResponseMessage(HttpStatusCode.OK) { Content = Png() });
        }

        public int Pictures => Requests.Count(r => r.RequestUri!.Host == QuestPictureFetcher.ImageHost);
        public int Infos => Requests.Count(r => r.RequestUri!.AbsolutePath == "/api.php");
    }

    private static HttpResponseMessage Json(string body) => new(HttpStatusCode.OK) { Content = new StringContent(body) };

    private static ByteArrayContent Png()
    {
        using var bitmap = new SKBitmap(16, 9);
        bitmap.Erase(SKColors.Teal);
        using var image = SKImage.FromBitmap(bitmap);
        var content = new ByteArrayContent(image.Encode(SKEncodedImageFormat.Png, 100).ToArray());
        content.Headers.ContentType = new("image/png");
        return content;
    }

    private static QuestPicture Picture(string name = "Made up one.png") => new("aaaaaaaaaaaaaaaaaaaa0001", "aaaaaaaaaaaaaaaaaaaa0002", "zone_a",
        "Test Alpha", "File:" + name, new Uri("https://escapefromtarkov.fandom.com/wiki/File:" + name.Replace(' ', '_')), "Made-up author", "Test licence", null);

    private QuestPictureFetcher Fetcher(FakeWiki wiki, List<string>? log = null) =>
        new(QuestPictureFetcher.CreateClient(wiki), _folder, log is null ? null : log.Add);

    private void Age(TimeSpan by)
    {
        foreach (var sidecar in Directory.EnumerateFiles(_folder, "*.json"))
        {
            var kept = JsonNode.Parse(File.ReadAllText(sidecar))!;
            kept["CheckedAt"] = (DateTimeOffset.UtcNow - by).ToString("O");
            File.WriteAllText(sidecar, kept.ToJsonString());
        }
    }

    [Fact]
    public async Task Asks_the_apis_1600_px_address_naming_the_quest_page_and_shturmap_then_keeps_it()
    {
        var wiki = new FakeWiki();
        var fetcher = Fetcher(wiki);
        var load = await fetcher.GetAsync(Picture());
        Assert.Equal(PictureOutcome.Shown, load.Outcome);
        Assert.True(File.Exists(load.Path));
        var info = wiki.Requests[0];
        Assert.Equal(HttpMethod.Get, info.Method);
        Assert.Contains("iiurlwidth=1600", info.RequestUri!.Query, StringComparison.Ordinal);
        Assert.Contains("titles=File%3AMade%20up%20one.png", info.RequestUri.Query, StringComparison.Ordinal);
        var picture = wiki.Requests[1];
        Assert.StartsWith(Thumbs, picture.RequestUri!.AbsoluteUri, StringComparison.Ordinal);
        Assert.Equal("https://escapefromtarkov.fandom.com/wiki/Test_Alpha", picture.Headers.Referrer!.AbsoluteUri);
        Assert.Equal(CachedHttp.UserAgent, string.Join(" ", picture.Headers.UserAgent));
        Assert.Equal(2, wiki.Requests.Count);

        // Once per run, and kept for the next.
        Assert.Equal(load, await fetcher.GetAsync(Picture()));
        var next = Fetcher(wiki);
        Assert.Equal(load.Path, next.Cached(Picture()));
        Assert.Equal(load.Path, (await next.GetAsync(Picture())).Path);
        Assert.Equal(2, wiki.Requests.Count);
    }

    [Fact]
    public async Task Prefetching_asks_one_imageinfo_for_all_files_and_each_picture_once()
    {
        var wiki = new FakeWiki();
        var fetcher = Fetcher(wiki);
        QuestPicture[] pictures = [Picture("Made up one.png"), Picture("Made up two.png"), Picture("Made up three.png"), Picture("Made up one.png")];
        fetcher.Prefetch(pictures);
        var loads = await Task.WhenAll(pictures.Select(fetcher.GetAsync));
        Assert.All(loads, l => Assert.Equal(PictureOutcome.Shown, l.Outcome));
        Assert.Equal((1, 3), (wiki.Infos, wiki.Pictures));
    }

    [Fact]
    public async Task An_old_copy_is_downloaded_again_only_when_its_file_changed()
    {
        var wiki = new FakeWiki();
        var first = await Fetcher(wiki).GetAsync(Picture());
        Age(QuestPictureFetcher.CheckAge);
        Assert.Equal(first.Path, (await Fetcher(wiki).GetAsync(Picture())).Path);
        Assert.Equal((2, 1), (wiki.Infos, wiki.Pictures));
        // Checked just now: no request.
        await Fetcher(wiki).GetAsync(Picture());
        Assert.Equal(2, wiki.Infos);

        Age(QuestPictureFetcher.CheckAge);
        wiki.Sha1["File:Made up one.png"] = "sha1-two";
        Assert.Equal(PictureOutcome.Shown, (await Fetcher(wiki).GetAsync(Picture())).Outcome);
        Assert.Equal((3, 2), (wiki.Infos, wiki.Pictures));
    }

    [Fact]
    public async Task A_refusal_stops_every_further_request_of_the_run()
    {
        var wiki = new FakeWiki { Picture = _ => new HttpResponseMessage(HttpStatusCode.Forbidden) };
        var log = new List<string>();
        var fetcher = Fetcher(wiki, log);
        Assert.Equal(PictureOutcome.Failed, (await fetcher.GetAsync(Picture("Made up one.png"))).Outcome);
        Assert.True(fetcher.Refused);
        Assert.Single(log);
        Assert.Equal(PictureOutcome.Failed, (await fetcher.GetAsync(Picture("Made up two.png"))).Outcome);
        Assert.Equal(2, wiki.Requests.Count);
    }

    [Fact]
    public async Task A_challenge_counts_as_a_refusal()
    {
        var wiki = new FakeWiki { Picture = _ => new HttpResponseMessage(HttpStatusCode.OK) { Headers = { { "cf-mitigated", "challenge" } }, Content = new StringContent("<html>") } };
        var fetcher = Fetcher(wiki);
        Assert.Equal(PictureOutcome.Failed, (await fetcher.GetAsync(Picture())).Outcome);
        Assert.True(fetcher.Refused);
    }

    [Fact]
    public async Task A_redirect_is_not_followed_and_a_page_is_no_picture()
    {
        var wiki = new FakeWiki
        {
            Picture = r => r.RequestUri!.AbsolutePath.Contains("one", StringComparison.Ordinal)
                ? new HttpResponseMessage(HttpStatusCode.Found) { Headers = { Location = new Uri("https://example.com/elsewhere.png") } }
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("<html>not a picture</html>") },
        };
        var fetcher = Fetcher(wiki);
        Assert.Equal(PictureOutcome.Failed, (await fetcher.GetAsync(Picture("Made up one.png"))).Outcome);
        Assert.Equal(PictureOutcome.Failed, (await fetcher.GetAsync(Picture("Made up two.png"))).Outcome);
        Assert.DoesNotContain(wiki.Requests, r => r.RequestUri!.Host == "example.com");
        Assert.Empty(Directory.EnumerateFiles(_folder));
        // Failed once, not asked again in this run.
        await fetcher.GetAsync(Picture("Made up one.png"));
        Assert.Equal(4, wiki.Requests.Count);
    }

    [Fact]
    public async Task Only_a_thumbnail_on_the_wikis_image_folder_is_asked()
    {
        var wiki = new FakeWiki { ThumbOverride = "https://static.wikia.nocookie.net/another_wiki/images/x.png" };
        Assert.Equal(PictureOutcome.Failed, (await Fetcher(wiki).GetAsync(Picture())).Outcome);
        Assert.Single(wiki.Requests);
    }

    [Fact]
    public async Task Offline_a_kept_picture_still_shows_and_a_new_one_is_offline()
    {
        var wiki = new FakeWiki();
        var kept = await Fetcher(wiki).GetAsync(Picture("Made up one.png"));
        Age(QuestPictureFetcher.CheckAge);
        wiki.Fail = new HttpRequestException("no connection");
        var fetcher = Fetcher(wiki);
        Assert.Equal(kept, await fetcher.GetAsync(Picture("Made up one.png")));
        Assert.Equal(new PictureLoad(PictureOutcome.Offline), await fetcher.GetAsync(Picture("Made up two.png")));
        Assert.True(fetcher.Offline);
    }

    [Theory]
    [InlineData("GET", "https://example.com/x.png")]
    [InlineData("GET", "http://escapefromtarkov.fandom.com/api.php")]
    [InlineData("GET", "https://escapefromtarkov.fandom.com/wiki/Test_Alpha")]
    [InlineData("GET", "https://static.wikia.nocookie.net/another_wiki/images/x.png")]
    [InlineData("POST", "https://escapefromtarkov.fandom.com/api.php")]
    public async Task The_client_asks_nothing_but_the_wikis_api_and_pictures(string method, string address)
    {
        var wiki = new FakeWiki();
        using var client = QuestPictureFetcher.CreateClient(wiki);
        await Assert.ThrowsAnyAsync<HttpRequestException>(() => client.SendAsync(new HttpRequestMessage(new HttpMethod(method), address), TestContext.Current.CancellationToken));
        Assert.Empty(wiki.Requests);
    }

    [Fact]
    public async Task Requests_go_one_at_a_time_with_the_gap_between()
    {
        var wiki = new FakeWiki();
        var gap = TimeSpan.FromMilliseconds(150);
        var fetcher = new QuestPictureFetcher(QuestPictureFetcher.CreateClient(wiki, gap), _folder);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        await fetcher.GetAsync(Picture());
        Assert.True(watch.Elapsed >= gap, $"{watch.Elapsed.TotalMilliseconds} ms");
        Assert.Equal(TimeSpan.FromSeconds(1.1), QuestPictureFetcher.MinGap);
    }
}
