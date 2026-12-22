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
    public async Task One_file_under_several_objectives_has_one_download_and_one_cached_path()
    {
        var wiki = new FakeWiki();
        var fetcher = Fetcher(wiki);
        var first = Picture();
        var second = first with { Objective = "aaaaaaaaaaaaaaaaaaaa0003" };
        var loads = await Task.WhenAll(fetcher.GetAsync(first), fetcher.GetAsync(second));
        Assert.All(loads, l => Assert.Equal(PictureOutcome.Shown, l.Outcome));
        Assert.Equal(loads[0].Path, loads[1].Path);
        Assert.Equal((1, 1), (wiki.Infos, wiki.Pictures));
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
        _ = fetcher.Prefetch(pictures);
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

    private static byte[] Encoded(SKEncodedImageFormat format)
    {
        using var bitmap = new SKBitmap(16, 9);
        bitmap.Erase(SKColors.Teal);
        using var image = SKImage.FromBitmap(bitmap);
        return image.Encode(format, 80).ToArray();
    }

    private static Func<HttpRequestMessage, HttpResponseMessage?> Serves(byte[] bytes, string mime) => _ =>
    {
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType = new(mime);
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
    };

    private static SKEncodedImageFormat FormatOf(string path)
    {
        using var codec = SKCodec.Create(path)!;
        return codec.EncodedFormat;
    }

    [Fact]
    public async Task A_webp_is_kept_as_served_where_windows_shows_webp_asked_once()
    {
        var webp = Encoded(SKEncodedImageFormat.Webp);
        var wiki = new FakeWiki { Picture = Serves(webp, "image/webp") };
        var asked = 0;
        var fetcher = new QuestPictureFetcher(QuestPictureFetcher.CreateClient(wiki), _folder, showsWebP: () => { asked++; return Task.FromResult(true); });
        var one = await fetcher.GetAsync(Picture("Made up one.png"));
        var two = await fetcher.GetAsync(Picture("Made up two.png"));
        Assert.Equal(".webp", Path.GetExtension(one.Path));
        Assert.Equal(webp, File.ReadAllBytes(one.Path!));
        Assert.Equal(webp, File.ReadAllBytes(two.Path!));
        Assert.Equal(1, asked);
        Assert.Equal(2L * webp.Length, fetcher.Bytes);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(null)]
    public async Task A_webp_is_kept_as_jpeg_where_windows_shows_no_webp(bool? shows)
    {
        var wiki = new FakeWiki { Picture = Serves(Encoded(SKEncodedImageFormat.Webp), "image/webp") };
        var fetcher = new QuestPictureFetcher(QuestPictureFetcher.CreateClient(wiki), _folder,
            showsWebP: shows is { } s ? () => Task.FromResult(s) : null);
        var load = await fetcher.GetAsync(Picture());
        Assert.Equal(".jpg", Path.GetExtension(load.Path));
        Assert.Equal(SKEncodedImageFormat.Jpeg, FormatOf(load.Path!));
    }

    [Fact]
    public async Task Jpeg_and_png_are_kept_as_served_whatever_the_answers_type()
    {
        var jpeg = Encoded(SKEncodedImageFormat.Jpeg);
        var wiki = new FakeWiki { Picture = Serves(jpeg, "application/octet-stream") };
        var load = await Fetcher(wiki).GetAsync(Picture("Made up one.png"));
        Assert.Equal(".jpg", Path.GetExtension(load.Path));
        Assert.Equal(jpeg, File.ReadAllBytes(load.Path!));

        var png = Encoded(SKEncodedImageFormat.Png);
        wiki.Picture = Serves(png, "image/png");
        load = await Fetcher(wiki).GetAsync(Picture("Made up two.png"));
        Assert.Equal(".png", Path.GetExtension(load.Path));
        Assert.Equal(png, File.ReadAllBytes(load.Path!));
    }

    [Fact]
    public async Task A_png_kept_from_a_webp_stays_until_its_file_changes_then_the_webp_takes_its_place()
    {
        // An earlier build's PNG copy of a WebP: shown, its file's SHA-1 asked as before, nothing downloaded.
        var wiki = new FakeWiki();
        var old = (await Fetcher(wiki).GetAsync(Picture())).Path!;
        Assert.Equal(".png", Path.GetExtension(old));
        var webp = Encoded(SKEncodedImageFormat.Webp);
        wiki.Picture = Serves(webp, "image/webp");
        QuestPictureFetcher Shows() => new(QuestPictureFetcher.CreateClient(wiki), _folder, showsWebP: () => Task.FromResult(true));
        Age(QuestPictureFetcher.CheckAge);
        Assert.Equal(old, (await Shows().GetAsync(Picture())).Path);
        Assert.Equal((2, 1), (wiki.Infos, wiki.Pictures));

        Age(QuestPictureFetcher.CheckAge);
        wiki.Sha1["File:Made up one.png"] = "sha1-two";
        var load = await Shows().GetAsync(Picture());
        Assert.Equal(".webp", Path.GetExtension(load.Path));
        Assert.Equal(webp, File.ReadAllBytes(load.Path!));
        Assert.False(File.Exists(old));
        Assert.Equal(load.Path, Shows().Cached(Picture()));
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

    // The start reads every kept picture in the background; a card or the details asking for one meanwhile, on the window's
    // thread, must not wait for all of them.
    [Fact]
    public async Task A_picture_asked_for_never_waits_for_the_backgrounds_reading_of_the_kept_ones()
    {
        var (background, asked) = (Picture("Made up one.png"), Picture("Made up two.png"));
        await Task.WhenAll(Fetcher(new FakeWiki()).GetAsync(background), Fetcher(new FakeWiki()).GetAsync(asked));
        using var clock = new HeldClock();
        var fetcher = new QuestPictureFetcher(QuestPictureFetcher.CreateClient(new FakeWiki()), _folder, null, clock);
        var reading = Task.Run(() => fetcher.Prefetch([background], rest: true));
        Assert.True(clock.Reading.Wait(TimeSpan.FromSeconds(10)));
        try
        {
            var load = await Task.Run(() => fetcher.GetAsync(asked)).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(PictureOutcome.Shown, load.Outcome);
        }
        finally
        {
            clock.GoOn.Set();
        }
        Assert.Equal(PictureOutcome.Shown, Assert.Single(await reading).Outcome);
    }

    // Holds the first reading of a kept picture where it looks at the picture's age.
    private sealed class HeldClock : TimeProvider, IDisposable
    {
        private int _asked;

        public ManualResetEventSlim Reading { get; } = new();

        public ManualResetEventSlim GoOn { get; } = new();

        public override DateTimeOffset GetUtcNow()
        {
            if (Interlocked.Increment(ref _asked) == 1)
            {
                Reading.Set();
                GoOn.Wait(TimeSpan.FromSeconds(30));
            }
            return base.GetUtcNow();
        }

        public void Dispose()
        {
            Reading.Dispose();
            GoOn.Dispose();
        }
    }

    // A clock that jumps ahead by every wait, so the gaps can be counted without waiting them out.
    private sealed class FakeClock : TimeProvider
    {
        private long _ticks = DateTimeOffset.UtcNow.UtcTicks;

        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref _ticks), TimeSpan.Zero);

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (dueTime != Timeout.InfiniteTimeSpan)
            {
                Interlocked.Add(ref _ticks, dueTime.Ticks);
                ThreadPool.QueueUserWorkItem(_ => callback(state));
            }
            return new Still();
        }

        private sealed class Still : ITimer
        {
            public bool Change(TimeSpan dueTime, TimeSpan period) => true;

            public void Dispose()
            {
            }

            public ValueTask DisposeAsync() => ValueTask.CompletedTask;
        }
    }

    // The made-up wiki on the fake clock: when each request started, and how many were under way at once.
    private sealed class TimedWiki(FakeClock clock) : DelegatingHandler(new FakeWiki())
    {
        public FakeWiki Wiki => (FakeWiki)InnerHandler!;
        public List<(DateTimeOffset At, Uri Uri)> Sent { get; } = [];
        public Action<HttpRequestMessage>? Before { get; set; }
        public int Most { get; private set; }
        private int _now;

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Most = Math.Max(Most, Interlocked.Increment(ref _now));
            try
            {
                lock (Sent)
                    Sent.Add((clock.GetUtcNow(), request.RequestUri!));
                Before?.Invoke(request);
                await Task.Delay(2, ct);
                return await base.SendAsync(request, ct);
            }
            finally
            {
                Interlocked.Decrement(ref _now);
            }
        }

        public List<(DateTimeOffset At, Uri Uri)> Api => Sent.Where(s => s.Uri.AbsolutePath == "/api.php").ToList();
        public List<(DateTimeOffset At, Uri Uri)> Pictures => Sent.Where(s => s.Uri.Host == QuestPictureFetcher.ImageHost).ToList();

        /// <summary>The made-up pictures' names in the order they were downloaded.</summary>
        public List<string> Order => Pictures.Select(p => Path.GetFileNameWithoutExtension(Uri.UnescapeDataString(p.Uri.AbsolutePath.Split('/')[3]))).ToList();
    }

    private static QuestPicture[] Named(string prefix, int count) => [.. Enumerable.Range(1, count).Select(i => Picture($"{prefix} {i}.png"))];

    private (QuestPictureFetcher Fetcher, TimedWiki Wiki) Clocked(List<string>? log = null)
    {
        var clock = new FakeClock();
        var wiki = new TimedWiki(clock);
        return (new QuestPictureFetcher(QuestPictureFetcher.CreateClient(wiki), _folder, log is null ? null : log.Add, clock), wiki);
    }

    [Fact]
    public async Task Everything_goes_one_request_at_a_time_the_api_1_1_s_apart_and_pictures_0_25_s_apart()
    {
        var (fetcher, wiki) = Clocked();
        var loads = await fetcher.Prefetch(Named("Made up", 120), rest: true);
        Assert.All(loads, l => Assert.Equal(PictureOutcome.Shown, l.Outcome));
        Assert.Equal((3, 120), (wiki.Api.Count, wiki.Pictures.Count));
        Assert.Equal(1, wiki.Most);
        Assert.All(wiki.Api.Zip(wiki.Api.Skip(1)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(1.1)));
        Assert.All(wiki.Pictures.Zip(wiki.Pictures.Skip(1)), p => Assert.True(p.Second.At - p.First.At >= TimeSpan.FromSeconds(0.25)));
        Assert.Equal((TimeSpan.FromSeconds(1.1), TimeSpan.FromSeconds(0.25)), (QuestPictureFetcher.MinGap, QuestPictureFetcher.PictureGap));
    }

    [Fact]
    public async Task The_open_quest_goes_first_then_the_active_quests_then_the_rest()
    {
        var (fetcher, wiki) = Clocked();
        var opened = false;
        var open = Named("Open", 2);
        Task<PictureLoad>[] openLoads = [];
        wiki.Before = r =>
        {
            // The player opens a quest while the second of the rest's pictures downloads.
            if (!opened && r.RequestUri!.AbsolutePath.Contains("Rest%202", StringComparison.Ordinal))
            {
                opened = true;
                fetcher.Open(open);
                openLoads = [.. open.Reverse().Select(fetcher.GetAsync)];
            }
        };
        // Queued together, the active quests' before the rest's.
        fetcher.Paused = true;
        var rest = fetcher.Prefetch(Named("Rest", 4), rest: true);
        var active = fetcher.Prefetch(Named("Active", 2));
        fetcher.Paused = false;
        await Task.WhenAll(rest, active);
        await Task.WhenAll(openLoads);
        Assert.Equal(["Active 1", "Active 2", "Rest 1", "Rest 2", "Open 1", "Open 2", "Rest 3", "Rest 4"], wiki.Order);
    }

    [Fact]
    public async Task In_a_raid_only_the_open_quests_pictures_load_and_the_rest_after_it()
    {
        var (fetcher, wiki) = Clocked();
        fetcher.Paused = true;
        var background = fetcher.Prefetch(Named("Rest", 3), rest: true);
        var open = Named("Open", 1);
        fetcher.Open(open);
        Assert.Equal(PictureOutcome.Shown, (await fetcher.GetAsync(open[0])).Outcome);
        await Task.Delay(100, TestContext.Current.CancellationToken);
        Assert.False(background.IsCompleted);
        Assert.Equal(["Open 1"], wiki.Order);

        fetcher.Paused = false;
        Assert.All(await background, l => Assert.Equal(PictureOutcome.Shown, l.Outcome));
        Assert.Equal(["Open 1", "Rest 1", "Rest 2", "Rest 3"], wiki.Order);
    }

    [Fact]
    public async Task A_kept_picture_is_not_fetched_again_and_a_weeks_check_goes_50_files_a_request()
    {
        var (first, _) = Clocked();
        await first.Prefetch(Named("Made up", 120), rest: true);
        var (again, wiki) = Clocked();
        Assert.All(await again.Prefetch(Named("Made up", 120), rest: true), l => Assert.Equal(PictureOutcome.Shown, l.Outcome));
        Assert.Empty(wiki.Sent);

        Age(QuestPictureFetcher.CheckAge);
        var (checker, checks) = Clocked();
        Assert.All(await checker.Prefetch(Named("Made up", 120), rest: true), l => Assert.Equal(PictureOutcome.Shown, l.Outcome));
        Assert.Equal((3, 0), (checks.Api.Count, checks.Pictures.Count));
    }

    [Fact]
    public async Task A_refusal_in_the_background_stops_the_rest_of_the_run()
    {
        var log = new List<string>();
        var (fetcher, wiki) = Clocked(log);
        wiki.Wiki.Picture = _ => new HttpResponseMessage(HttpStatusCode.Forbidden);
        var loads = await fetcher.Prefetch(Named("Made up", 60), rest: true);
        Assert.All(loads, l => Assert.Equal(PictureOutcome.Failed, l.Outcome));
        Assert.Equal((1, 1), (wiki.Api.Count, wiki.Pictures.Count));
        Assert.Single(log);
    }

    [Fact]
    public async Task A_retry_after_holds_the_next_request_until_it_has_passed()
    {
        var (fetcher, wiki) = Clocked();
        var first = true;
        wiki.Wiki.Picture = _ =>
        {
            if (!first)
                return null;
            first = false;
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { Headers = { RetryAfter = new(TimeSpan.FromSeconds(30)) } };
        };
        var loads = await fetcher.Prefetch(Named("Made up", 2), rest: true);
        Assert.Equal([PictureOutcome.Failed, PictureOutcome.Shown], loads.Select(l => l.Outcome));
        Assert.True(wiki.Pictures[1].At - wiki.Pictures[0].At >= TimeSpan.FromSeconds(30));
    }
}
