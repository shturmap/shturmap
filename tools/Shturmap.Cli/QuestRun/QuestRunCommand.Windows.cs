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
        if (args.Count > 0 && args[0] == "judge" && !args.Contains("--help"))
        {
            Judge(args);
            return;
        }
        if (args.Count > 0 && args[0] is "story-review" or "story-check" or "wiki-review" or "wiki-left-out" && !args.Contains("--help"))
        {
            await StoryAsync(args);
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
            Console.WriteLine(StoryUsage);
            Console.WriteLine("Writes maps read in the wiki's guides into data/quest-corrections.json; or lists the story objectives without a map or an item's name");
            Console.WriteLine("and the chapter pages changed since they were read (one request a 50 pages; exit 2 when there are any).");
            Console.WriteLine(JudgeUsage);
            Console.WriteLine("Writes prompt files for the pending judgements, imports a model's answers, or scores a model on the known answers.");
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
            offline => QuestRunSpt.FetchAsync(sptClient, paths.CacheRoot, offline),
            new QuestRunMaps(new WikiApi(wikiClient, Path.Combine(paths.CacheRoot, "wiki")), paths.CacheRoot),
            new QuestRunPictures(new WikiApi(wikiClient, Path.Combine(paths.CacheRoot, "wiki")), paths.CacheRoot));
        var manifest = await reader.RunAsync(args.Contains("--offline"), asOf);
        Console.Write(File.ReadAllText(Path.Combine(paths.Root, "quest-run", "summary.txt")));
        // Design §1: exit 2 while judgements wait for a model.
        if (asOf is null && manifest.JudgementsAsked > 0)
        {
            Console.WriteLine($"{manifest.JudgementsAsked} judgements pending: quest-run judge export");
            Environment.ExitCode = 2;
        }
    }

    private const string StoryUsage = "       quest-run story-review <file of JSON lines> | quest-run story-check | quest-run wiki-review <file of JSON lines> | quest-run wiki-left-out [--offline | --list | --sections <page id>]";

    private static async Task StoryAsync(IReadOnlyList<string> args)
    {
        try
        {
            var path = Path.Combine(QuestRunCorrections.RepositoryRoot() ?? throw new InvalidOperationException("Repository root not found."),
                "data", "quest-corrections.json");
            if (args[0] == "story-review" && args.Count == 2)
            {
                var (json, changed) = QuestRunStoryReview.Apply(File.ReadAllText(path), File.ReadAllLines(args[1]));
                File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
                Console.WriteLine($"{changed} reviews applied; run {QuestCorrections.Parse(json).Run}.");
            }
            else if (args[0] == "wiki-review" && args.Count == 2)
            {
                var manifest = QuestRunWikiLeftOut.Newest(Path.Combine(AppPaths.Default.Root, "quest-run"));
                var pages = QuestRunWikiLeftOut.Pages(manifest, QuestRunPictures.Quests(manifest)).ToDictionary(p => p.Page, p => (p.Rev, p.Sections));
                var (json, changed) = QuestRunWikiRead.Apply(File.ReadAllText(path), File.ReadAllLines(args[1]), pages);
                File.WriteAllText(path, json, new System.Text.UTF8Encoding(false));
                Console.WriteLine($"{changed} reviews applied; run {QuestCorrections.Parse(json).Run}.");
            }
            else if (args[0] == "wiki-left-out" && args.Count == 3 && args[1] == "--sections" && long.TryParse(args[2], out var one))
            {
                var manifest = QuestRunWikiLeftOut.Newest(Path.Combine(AppPaths.Default.Root, "quest-run"));
                Console.Write(QuestRunWikiLeftOut.Sections(manifest, File.ReadAllText(path), one));
            }
            else if (args[0] == "wiki-left-out" && args.Count == 2 && args[1] == "--list")
            {
                var manifest = QuestRunWikiLeftOut.Newest(Path.Combine(AppPaths.Default.Root, "quest-run"));
                foreach (var unit in QuestRunWikiLeftOut.Run(manifest, File.ReadAllText(path)))
                    Console.WriteLine(System.Text.Json.JsonSerializer.Serialize(unit));
            }
            else if (args[0] == "wiki-left-out" && (args.Count == 1 || args.Count == 2 && args[1] == "--offline"))
            {
                var manifest = QuestRunWikiLeftOut.Newest(Path.Combine(AppPaths.Default.Root, "quest-run"));
                var units = QuestRunWikiLeftOut.Run(manifest, File.ReadAllText(path));
                var moved = new List<string>();
                if (args.Count == 1)
                {
                    using var client = WikiApi.CreateClient(CachedHttp.UserAgent);
                    moved = await QuestRunWikiLeftOut.MovedAsync(manifest, new WikiApi(client, Path.Combine(AppPaths.Default.CacheRoot, "wiki")));
                }
                Console.Write(QuestRunWikiLeftOut.Report(units, moved));
                if (moved.Count > 0 || units.Any(u => u.Became is null))
                    Environment.ExitCode = 2;
            }
            else if (args[0] == "story-check" && args.Count == 1)
            {
                var document = QuestCorrections.Parse(File.ReadAllText(path));
                using var dataClient = CachedHttp.CreateClient();
                var data = await new GameDataLoader(new CachedHttp(dataClient, AppPaths.Default.DataCache), path).LoadAsync(GameMode.Pve, "en");
                using var client = WikiApi.CreateClient(CachedHttp.UserAgent);
                var open = QuestRunStoryReview.Open(document.Quests.Concat(document.WikiParts));
                var unnamed = QuestRunStoryReview.Unnamed(document.Quests.Concat(document.WikiParts), data.ItemNames.Keys.Concat(document.ItemNames.Select(i => i["item"]!.GetValue<string>())).ToHashSet());
                var unplaced = QuestRunStoryEndings.Unplaced(document.StoryEndings, [.. document.Quests, .. document.WikiParts]);
                var moved = await QuestRunStoryReview.MovedAsync(document, new WikiApi(client, Path.Combine(AppPaths.Default.CacheRoot, "wiki")));
                Console.Write(QuestRunStoryReview.Report(open, unnamed, moved, unplaced));
                if (open.Count + unnamed.Count + moved.Count + unplaced.Count > 0)
                    Environment.ExitCode = 2;
            }
            else
            {
                Console.WriteLine("Usage:" + StoryUsage[6..]);
                Environment.ExitCode = 1;
            }
        }
        catch (Exception e) when (e is InvalidOperationException or System.Text.Json.JsonException or IOException or UnauthorizedAccessException or HttpRequestException
            or TaskCanceledException)
        {
            Console.WriteLine(e is TaskCanceledException ? "The wiki didn't answer in time; try again." : e.Message.Split(['\r', '\n'])[0]);
            Environment.ExitCode = 1;
        }
    }

    private const string JudgeUsage = "       quest-run judge export [--batch <n>] [--type <name|list|objective|zone|match|brief|picture|place>] [--reask] | judge import <file> --model <name> "
        + "| judge check <file> --model <name> | judge supersede --model <name> --type <type> | judge reask <key>... [--why <reason>] [--data <folder>]";

    private static void Judge(IReadOnlyList<string> args)
    {
        var root = Path.Combine(AppPaths.Default.Root, "quest-run");
        string? Option(string name) => args.Select((a, i) => (a, i)).FirstOrDefault(x => x.a == name).i is var at and > 0 && at + 1 < args.Count ? args[at + 1] : null;
        try
        {
            if (WikiCheckPlan.InsideRepository(root))
                throw new InvalidOperationException("The data folder is inside the repository; give another with --data.");
            switch (args.ElementAtOrDefault(1))
            {
                case "export" when args.Skip(2).Where(a => a != "--reask").ToList() is var options && options.Count % 2 == 0
                    && options.Where((_, i) => i % 2 == 0).All(o => o is "--batch" or "--type"):
                {
                    var batch = Option("--batch") is { } b ? int.TryParse(b, out var n) && n > 0 ? n : throw new ArgumentException("--batch takes a positive number.") : 20;
                    var type = Option("--type");
                    if (type is not null && !QuestRunJudge.Types.Contains(type))
                        throw new ArgumentException("--type is one of " + string.Join(", ", QuestRunJudge.Types) + ".");
                    var (files, bytes) = QuestRunJudge.Export(root, batch, type, args.Contains("--reask"));
                    Console.WriteLine($"Wrote {files.Count} prompt files ({bytes} bytes) to {QuestRunJudge.PromptsFolder(root)}.");
                    return;
                }
                case "import" when args.Count == 5 && Option("--model") is { } model && args[3] == "--model":
                {
                    var count = QuestRunJudge.Import(root, args[2], model);
                    Console.WriteLine($"Imported {count} answers by {model} to {QuestRunJudge.AnswersPath(root)}. Run quest-run --offline to apply them.");
                    return;
                }
                case "check" when args.Count == 5 && Option("--model") is { } model && args[3] == "--model":
                {
                    var scores = QuestRunJudge.Check(root, args[2], model);
                    foreach (var (type, right, total, wrong) in scores)
                    {
                        var passes = QuestRunJudge.Passes(right, total);
                        Console.WriteLine($"{model}, {type}: {right} of {total} known answers right; {(passes ? "passes" : "fails")} (needs {QuestRunJudge.Needed(total)}).");
                        foreach (var line in wrong)
                            Console.WriteLine("wrong: " + line);
                    }
                    // Exit 1 where any type fails: the model's answers count only for the types it passed.
                    if (scores.Any(c => !QuestRunJudge.Passes(c.Right, c.Total)))
                        Environment.ExitCode = 1;
                    return;
                }
                case "supersede" when args.Count == 6 && Option("--model") is { } model && Option("--type") is { } type:
                {
                    QuestRunJudge.Supersede(root, model, type);
                    Console.WriteLine($"{model}'s {type} answers no longer count; run quest-run --offline and export to ask the next model.");
                    return;
                }
                case "reask" when args.Count > 2 && args.ToList().IndexOf("--why") is var why && (why < 0 || why == args.Count - 2) && why != 2:
                {
                    var keys = args.Skip(2).TakeWhile(a => a != "--why").ToList();
                    var count = QuestRunJudge.Reask(root, keys, Option("--why"));
                    Console.WriteLine($"{keys.Count} keys doubted ({count} lines in {QuestRunJudge.AnswersPath(root)}); run quest-run --offline and judge export --reask to ask again.");
                    return;
                }
                default:
                    Console.WriteLine("Usage:" + JudgeUsage[6..]);
                    Environment.ExitCode = 1;
                    return;
            }
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException or IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
        {
            Console.WriteLine(e.Message.Split(['\r', '\n'])[0]);
            Environment.ExitCode = 1;
        }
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
