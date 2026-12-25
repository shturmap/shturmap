using System.Net;
using System.Text.Json.Nodes;
using Shturmap.Core.Logs;
using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Data.Tests;

// The corrections file fetched at runtime from the repository, with the build's copy beside it (owner, 2026-12-12;
// docs/DESIGN.md §3). tarkov.dev in miniature, every payload empty; made-up runs and briefs.
public sealed class CorrectionsDownloadTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("shturmap-corrections-").FullName;

    public void Dispose() => Directory.Delete(_folder, true);

    private sealed class FakeServers(string? corrections, string? itemTexts = null) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var uri = request.RequestUri!;
            Requests.Add(uri);
            var name = uri.AbsolutePath[(uri.AbsolutePath.LastIndexOf('/') + 1)..];
            var body = uri == GameDataLoader.CorrectionsUri ? corrections : name switch
            {
                "maps.json" => "[]",
                "maps" => """{ "data": { "maps": {}, "mobs": {} } }""",
                "tasks" => """{ "data": { "tasks": {}, "questItems": {} } }""",
                "items_en" when itemTexts is not null => itemTexts,
                "traders" => """{ "data": {} }""",
                _ => """{ "data": {} }""",
            };
            return Task.FromResult(body is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) });
        }

        public int Asked => Requests.Count(r => r == GameDataLoader.CorrectionsUri);
    }

    private static string File(int run, string language = "en", int format = 1) => new JsonObject
    {
        ["format"] = format, ["run"] = run, ["facts"] = new JsonArray(), ["quests"] = new JsonArray(), ["retired"] = new JsonArray(),
        ["briefs"] = new JsonArray(QuestWikiTests.Brief(language)), ["pictures"] = new JsonArray(),
    }.ToJsonString();

    private async Task<(GameData Data, FakeServers Servers)> LoadAsync(string? downloaded, string? build, FakeServers? servers = null)
    {
        servers ??= new FakeServers(downloaded);
        var bundled = Path.Combine(_folder, "bundled.json");
        if (build is not null)
            await System.IO.File.WriteAllTextAsync(bundled, build, TestContext.Current.CancellationToken);
        var loader = new GameDataLoader(new CachedHttp(new HttpClient(servers), Path.Combine(_folder, "cache")), bundled);
        return (await loader.LoadAsync(GameMode.Pve, "en", TestContext.Current.CancellationToken), servers);
    }

    [Fact]
    public async Task The_downloaded_file_applies_and_carries_its_briefs()
    {
        var (data, servers) = await LoadAsync(File(4), null);
        Assert.Equal(("downloaded", 4), (data.QuestCorrections!.Source, data.QuestCorrections.Run));
        Assert.NotNull(data.RaidBrief(QuestCorrectionsTests.Quest, "en"));
        Assert.False(data.Offline);
        Assert.Equal(1, servers.Asked);
    }

    [Fact]
    public async Task A_wiki_name_stands_in_only_while_tarkov_dev_has_none()
    {
        const string charm = "aaaaaaaaaaaaaaaaaaaa0901", lamp = "aaaaaaaaaaaaaaaaaaaa0902";
        var file = JsonNode.Parse(File(4))!.AsObject();
        file["itemNames"] = new JsonArray(new[] { charm, lamp }.Select(i =>
            (JsonNode)new JsonObject { ["item"] = i, ["name"] = "From the wiki", ["page"] = 7001, ["rev"] = 7101 }).ToArray());
        var (data, _) = await LoadAsync(file.ToJsonString(), null, new FakeServers(file.ToJsonString(), $$"""{ "data": { "{{lamp}} Name": "Made-up Lamp" } }"""));
        Assert.Equal(("From the wiki", "Made-up Lamp"), (data.ItemName(charm), data.ItemName(lamp)));
    }

    [Fact]
    public async Task None_published_leaves_the_builds_copy_and_is_not_asked_again_within_the_hour()
    {
        var servers = new FakeServers(null);
        var (data, _) = await LoadAsync(null, File(2, "de"), servers);
        Assert.Equal(("build", 2), (data.QuestCorrections!.Source, data.QuestCorrections.Run));
        Assert.Equal("de", data.RaidBrief(QuestCorrectionsTests.Quest, "de")!.Language);
        await LoadAsync(null, File(2), servers);
        Assert.Equal(1, servers.Asked);
    }

    [Fact]
    public async Task A_format_this_build_cannot_read_gives_way_to_the_builds_copy()
    {
        var (data, _) = await LoadAsync(File(9, format: 2), File(2));
        Assert.Equal(("build", 2), (data.QuestCorrections!.Source, data.QuestCorrections.Run));
        Assert.Null(data.QuestCorrections.Problem);
    }

    // A fault nobody foresaw, not only a file in a format of its own (0.9.0-beta.2 loaded no data at all in Seasonal).
    [Fact]
    public async Task A_fault_in_the_builds_copy_leaves_the_data_loaded_without_corrections()
    {
        var twice = File(2)[..^1] + ",\"run\":3}";
        Assert.False(Record.Exception(() => QuestCorrections.Apply(new Dictionary<string, ApiTask>(), twice, GameMode.Pve)) is null or System.Text.Json.JsonException);
        var (data, _) = await LoadAsync(null, twice);
        Assert.Equal("build", data.QuestCorrections!.Source);
        Assert.NotNull(data.QuestCorrections.Problem);
        Directory.Delete(Path.Combine(_folder, "cache"), true);
        Assert.Equal("downloaded", (await LoadAsync(File(1), twice)).Data.QuestCorrections!.Source);
    }

    [Fact]
    public async Task The_later_run_wins()
    {
        Assert.Equal("build", (await LoadAsync(File(3), File(5))).Data.QuestCorrections!.Source);
        Directory.Delete(Path.Combine(_folder, "cache"), true);
        Assert.Equal("downloaded", (await LoadAsync(File(6), File(5))).Data.QuestCorrections!.Source);
    }

    [Fact]
    public async Task Without_either_file_there_are_no_corrections()
    {
        var (data, _) = await LoadAsync(null, null);
        Assert.Null(data.QuestCorrections);
        Assert.Empty(data.PictureSets(QuestCorrectionsTests.Quest));
    }
}
