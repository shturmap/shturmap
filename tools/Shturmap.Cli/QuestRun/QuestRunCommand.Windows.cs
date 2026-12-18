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
        if (args.Count > 0 && args[0] == "publish" && !args.Contains("--help"))
        {
            if (args.Count != 1 && !(args.Count == 3 && args[1] == "--to"))
            {
                Console.WriteLine("Usage: quest-run publish [--to <path>] [--data <folder>]");
                Environment.ExitCode = 1;
                return;
            }
            try
            {
                var destination = args.Count == 3 ? args[2] : Path.Combine(QuestRunCorrections.RepositoryRoot()
                    ?? throw new InvalidOperationException("Repository root not found; give a destination with --to."), "data", "quest-corrections.json");
                Console.WriteLine(QuestRunCorrections.Summary(QuestRunCorrections.Publish(AppPaths.Default.Root, destination)));
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException or System.Text.Json.JsonException or IOException or UnauthorizedAccessException)
            {
                Console.WriteLine(e.Message.Split(['\r', '\n'])[0]);
                Environment.ExitCode = 1;
            }
            return;
        }
        if (args.Count > 0 && args[0] == "answer" && !args.Contains("--help"))
        {
            if (args.Count != 3)
            {
                Console.WriteLine("Usage: quest-run answer <fact> <tarkovDev|wiki|skip|literal value> [--data <folder>]");
                Environment.ExitCode = 1;
                return;
            }
            try
            {
                var path = QuestRunAnswer.Append(AppPaths.Default.Root, args[1], args[2]);
                Console.WriteLine($"Wrote {args[2]} for {args[1]} to {path}. Run quest-run again to update the report.");
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException)
            {
                Console.WriteLine(e.Message);
                Environment.ExitCode = 1;
            }
            return;
        }
        if (args.Contains("--help"))
        {
            Console.WriteLine("Usage: quest-run [--offline [--as-of <run>]] [--data <folder outside the repository>]");
            Console.WriteLine("Writes quest-run/report/index.html and each run's corrections draft and diff.");
            Console.WriteLine("       quest-run publish [--to <path>] [--data <folder>]");
            Console.WriteLine("Copies the newest finished run's draft to data/quest-corrections.json or --to, and prints its summary.");
            Console.WriteLine("       quest-run answer <fact> <tarkovDev|wiki|skip|literal value> [--data <folder>]");
            Console.WriteLine("Appends a review-window answer; any other nonempty value is a fixed literal (except undo and do-not-ship).");
            return;
        }
        int? asOf = null;
        var valid = true;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == "--offline")
                continue;
            if (args[i] == "--as-of" && i + 1 < args.Count && int.TryParse(args[++i], out var number) && number > 0 && asOf is null)
                asOf = number;
            else
                valid = false;
        }
        if (!valid || asOf is not null && !args.Contains("--offline"))
        {
            Console.WriteLine("Usage: quest-run [--offline [--as-of <run>]] [--data <folder outside the repository>]");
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
        // SPT's templates are a GitHub LFS file on GitHub's media host, which the app's own client does not ask.
        using var sptClient = new HttpClient(transport, disposeHandler: false) { Timeout = TimeSpan.FromMinutes(5) };
        sptClient.DefaultRequestHeaders.UserAgent.ParseAdd(CachedHttp.UserAgent);
        var loader = new GameDataLoader(new CachedHttp(dataClient, paths.DataCache));
        async Task<int> Refresh()
        {
            var start = transport.Requests;
            await loader.LoadAsync(GameMode.Pve, "en");
            await loader.LoadAsync(GameMode.Pvp, "en");
            await loader.LoadAsync(GameMode.Seasonal, "en");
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
            Refresh, ZonesCommand.ReadForQuestRun, databases, QuestRunSyncWindows.Locate, QuestRunSyncWindows.Read,
            offline => QuestRunSpt.FetchAsync(sptClient, paths.CacheRoot, offline));
        await reader.RunAsync(args.Contains("--offline"), asOf);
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
