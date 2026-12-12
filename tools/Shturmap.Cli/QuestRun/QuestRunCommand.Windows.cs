using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;
using Shturmap.Session;

namespace Shturmap.Cli.QuestRun;

internal static class QuestRunCommand
{
    public static async Task RunAsync(IReadOnlyList<string> args)
    {
        if (args.Contains("--help"))
        {
            Console.WriteLine("Usage: quest-run [--offline] [--data <folder outside the repository>]");
            return;
        }
        if (args.Any(a => a != "--offline"))
        {
            Console.WriteLine("Usage: quest-run [--offline] [--data <folder outside the repository>]");
            Environment.ExitCode = 1;
            return;
        }
        var paths = AppPaths.Default;
        if (WikiCheckPlan.InsideRepository(Path.Combine(paths.Root, "quest-run")))
        {
            Console.WriteLine("The data folder is inside the repository; give another with --data.");
            Environment.ExitCode = 1;
            return;
        }
        using var transport = new RequestCounter(new SocketsHttpHandler { AutomaticDecompression = System.Net.DecompressionMethods.All });
        using var dataClient = CachedHttp.CreateClient(transport);
        using var wikiClient = WikiApi.CreateClient(CachedHttp.UserAgent);
        var loader = new GameDataLoader(new CachedHttp(dataClient, paths.DataCache));
        async Task<int> Refresh()
        {
            var start = transport.Requests;
            await loader.LoadAsync(GameMode.Pve, "en");
            await loader.LoadAsync(GameMode.Pvp, "en");
            return transport.Requests - start;
        }
        // Construct paths directly: AppPaths.For(Release) can migrate old data, which a read-only audit must not do.
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var databases = new Dictionary<string, string>
        {
            ["release"] = Path.Combine(local, "Shturmap", "shturmap.db"),
            ["dev"] = Path.Combine(local, "Shturmap-dev", "shturmap.db"),
        };
        var reader = new QuestRunReader(paths.Root, paths.DataCache, new WikiApi(wikiClient, Path.Combine(paths.CacheRoot, "wiki")),
            Refresh, ZonesCommand.ReadForQuestRun, databases);
        await reader.RunAsync(args.Contains("--offline"));
        Console.Write(File.ReadAllText(Path.Combine(paths.Root, "quest-run", "summary.txt")));
    }

    private sealed class RequestCounter(HttpMessageHandler inner) : DelegatingHandler(inner)
    {
        private int _requests;
        public int Requests => _requests;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Interlocked.Increment(ref _requests);
            return base.SendAsync(request, ct);
        }
    }
}
