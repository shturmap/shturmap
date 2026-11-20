using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli;

/// <summary>
/// <c>shturmap-cli wiki-check --trader &lt;name&gt; | all [--out &lt;folder&gt;]</c>: a developer's comparison of tarkov.dev's
/// PvE quest data with the Escape from Tarkov wiki, fact by fact, for one trader's quests or every trader's. tarkov.dev's
/// data comes from the shared cache by the loader's own rules; the wiki's pages from its API (two requests for the
/// revision ids, up to two more for sources not kept yet), kept in the shared cache's wiki folder by revision. Writes
/// claims.jsonl (one claim per line, with where each side's value came from) and summary.txt to the out folder, by
/// default the data folder's wiki-check\&lt;trader&gt; (WikiCheckPlan), which the developer view's review window reads;
/// it must lie outside the repository: page sources and claims are the wiki's and tarkov.dev's data, never committed.
/// For the quests with an open claim it lists the pictures their pages' Objectives and Guide sections show, with their
/// credits, without downloading them (WikiPictures), and keeps the site's licence once. The quest history is read from the data folder's shturmap.db, opened
/// read only. With "all" it also writes, to the out folder's missing folder, the wiki's quest pages and story chapters
/// no tarkov.dev quest points to and the tarkov.dev quests without a wiki page (WikiMissing).
/// </summary>
internal static class WikiCheckCommand
{
    public static async Task RunAsync(IReadOnlyList<string> args)
    {
        string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
        if (Arg("--trader") is not { } traderArg)
        {
            Console.WriteLine("Usage: wiki-check --trader <name> | all [--out <folder outside the repository>] [--data <folder>]");
            return;
        }
        var paths = Shturmap.Session.AppPaths.Default;
        var traders = WikiCheckPlan.Traders(traderArg);
        var outs = traders.Select(t => WikiCheckPlan.OutFolder(Arg("--out"), paths.Root, t, traders.Count > 1)).ToList();
        if (outs.Any(WikiCheckPlan.InsideRepository))
        {
            Console.WriteLine("The out folder is inside the repository; give one outside it.");
            return;
        }

        var loader = new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), paths.DataCache));
        var data = await loader.LoadAsync(GameMode.Pve, "en");
        var sources = await loader.LoadSourcesAsync(GameMode.Pve, "en");
        var tasksFile = Path.Combine(paths.DataCache, "pve_tasks.json");
        var raw = JsonNode.Parse(File.ReadAllText(tasksFile))!["data"]!["tasks"]!.AsObject();
        var meta = File.Exists(tasksFile + ".meta.json") ? JsonNode.Parse(File.ReadAllText(tasksFile + ".meta.json")) : null;
        var tarkovDevFile = new JsonObject
        {
            ["name"] = Path.GetFileName(tasksFile),
            ["downloadedAt"] = meta?["FetchedAt"]?.GetValue<string>(),
            ["etag"] = meta?["ETag"]?.GetValue<string>(),
        };

        var quests = raw.Where(kv => kv.Value is JsonObject)
            .Select(kv => data.Tasks.TryGetValue(kv.Key, out var t)
                ? TdQuest.FromJson(kv.Value!.AsObject(), t.Name, (t.Objectives ?? []).Where(o => o.Description is not null).DistinctBy(o => o.Id).ToDictionary(o => o.Id, o => o.Description!))
                : TdQuest.FromJson(kv.Value!.AsObject(), kv.Key)).ToList();
        var items = data.ItemNames.Select(kv =>
        {
            var api = sources.Items.GetValueOrDefault(kv.Key);
            return new TdItem(kv.Key, kv.Value, data.ItemShortNames.GetValueOrDefault(kv.Key), TdQuest.WikiTitleOf(api?.WikiLink),
                api?.Types?.Contains("keys") == true);
        });
        var maps = data.Maps.Values.ToDictionary(m => m.Id, m => TdQuest.WikiTitleOf(m.Wiki) ?? m.Name);
        var cat = new Catalogue(quests, items, maps, data.Traders.Values.ToDictionary(t => t.Id, t => t.Name));

        // The site's licence, once, for the review window's credit line.
        var wikiCache = Path.Combine(paths.CacheRoot, "wiki");
        var siteInfo = Path.Combine(wikiCache, "siteinfo.json");
        if (!File.Exists(siteInfo))
        {
            var (text, url) = await new WikiApi(WikiApi.CreateClient(CachedHttp.UserAgent), wikiCache).SiteLicenceAsync();
            Directory.CreateDirectory(wikiCache);
            await File.WriteAllTextAsync(siteInfo, new JsonObject { ["licence"] = text, ["url"] = url, ["readAt"] = DateTimeOffset.UtcNow.ToString("O") }.ToJsonString(),
                new UTF8Encoding(false));
        }

        // One for the whole run, so a host that refuses is asked once.
        var pictures = new WikiPictures(new WikiApi(WikiApi.CreateClient(CachedHttp.UserAgent), wikiCache), Path.Combine(wikiCache, "images"));
        for (var i = 0; i < traders.Count; i++)
        {
            if (traders.Count > 1)
                Console.WriteLine($"== {traders[i]}");
            await RunTraderAsync(traders[i], outs[i], paths, data, quests, cat, tarkovDevFile, pictures);
        }
        if (traders.Count > 1)
        {
            Console.WriteLine("== wiki pages tarkov.dev lacks");
            await RunMissingAsync(WikiCheckPlan.OutFolder(Arg("--out"), paths.Root, WikiMissing.Folder, true), paths, quests, cat, tarkovDevFile);
        }
    }

    // A line of claims.jsonl: the claim with where each side's value came from.
    private static JsonObject ClaimLine(Claim c, string trader, WikiPageSource? source, JsonObject tarkovDevFile, string fingerprint) => new()
    {
        ["questId"] = c.QuestId, ["questName"] = c.QuestName, ["trader"] = trader, ["factKind"] = c.FactKind,
        ["tarkovDevValue"] = c.TarkovDevValue, ["wikiValue"] = c.WikiValue, ["verdict"] = c.Verdict, ["settledBy"] = c.SettledBy,
        ["wikiTitle"] = source?.Title ?? "", ["wikiPageId"] = source?.PageId ?? 0, ["wikiRevId"] = source?.RevId ?? 0,
        ["wikiRevTimestamp"] = source?.Timestamp.ToString("O"), ["wikiReadAt"] = source?.ReadAt.ToString("O"),
        ["tarkovDevFile"] = tarkovDevFile.DeepClone(), ["tarkovDevQuestFingerprint"] = fingerprint,
        ["parseNotes"] = new JsonArray([.. c.Notes.Select(n => (JsonNode)n)]),
    };

    // The other direction (WikiMissing): the wiki's quest pages and story chapters no tarkov.dev quest points to, and
    // the tarkov.dev quests the wiki has no page for. Asks the wiki for category members and revisions only.
    private static async Task RunMissingAsync(string outFolder, Shturmap.Session.AppPaths paths, List<TdQuest> quests, Catalogue cat, JsonObject tarkovDevFile)
    {
        var wiki = new WikiApi(WikiApi.CreateClient(CachedHttp.UserAgent), Path.Combine(paths.CacheRoot, "wiki"));
        var listed = await wiki.CategoryMembersAsync(WikiMissing.QuestsCategory);
        foreach (var sub in listed.Where(m => m.Subcategory).ToList())
            listed.AddRange(await wiki.CategoryMembersAsync(sub.Title));
        var story = await wiki.CategoryMembersAsync(WikiMissing.StoryCategory);
        var inStory = story.Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet();
        var members = listed.Concat(story).Where(m => !m.Subcategory).DistinctBy(m => m.PageId).ToList();

        // tarkov.dev's pages, through the wiki's redirects, so a member is matched by page id.
        var tdRevisions = await wiki.RevisionIdsAsync(quests.Select(q => q.WikiTitle).OfType<string>().ToList());
        var covered = tdRevisions.Select(r => r.PageId).ToHashSet();
        var unmatched = WikiMissing.Unmatched(members, covered, cat);
        var revisions = await wiki.RevisionIdsAsync(unmatched.Select(m => m.Title).ToList());
        var sources = (await wiki.SourcesAsync(revisions)).ToDictionary(s => s.PageId);

        var traders = cat.TraderNames.Values.ToList();
        var counts = new Dictionary<string, int> { [WikiMissing.Covered] = members.Count - unmatched.Count };
        var byClass = new Dictionary<string, List<string>>();
        var claims = new List<Claim>();
        Directory.CreateDirectory(outFolder);
        // Since when each missing quest has been seen missing: carried from the run before, else this run's time.
        var claimsFile = Path.Combine(outFolder, "claims.jsonl");
        var since = WikiMissing.SinceOf(File.Exists(claimsFile) ? File.ReadAllLines(claimsFile) : []);
        var now = DateTimeOffset.Now.ToString("O");
        var json = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        await using (var lines = new StreamWriter(claimsFile, false, new UTF8Encoding(false)))
        {
            foreach (var m in unmatched.OrderBy(m => m.Title, StringComparer.Ordinal))
            {
                var source = sources.GetValueOrDefault(m.PageId);
                var page = source is null ? null : WikiText.Read(source.Content);
                var kind = WikiMissing.Classify(m.Title, source?.Content, inStory.Contains(m.PageId), traders);
                counts[kind] = counts.GetValueOrDefault(kind) + 1;
                (byClass.TryGetValue(kind, out var titles) ? titles : byClass[kind] = []).Add(m.Title);
                var (found, trader) = kind switch
                {
                    WikiMissing.MissingInTarkovDev => (WikiMissing.MissingClaims(m.PageId, m.Title, page!, cat, WikiMissing.GivenBy(page!, traders)!), WikiMissing.GivenBy(page!, traders)!),
                    WikiMissing.StoryChapter when source is not null => ([WikiMissing.StoryClaim(m.PageId, m.Title, source.Content)], ""),
                    _ => (new List<Claim>(), ""),
                };
                foreach (var c in found)
                {
                    claims.Add(c);
                    var line = ClaimLine(c, trader, source, tarkovDevFile, "");
                    if (kind == WikiMissing.MissingInTarkovDev)
                        line["missingSince"] = since.GetValueOrDefault(c.QuestId, now);
                    await lines.WriteLineAsync(line.ToJsonString(json));
                }
            }
            var asked = tdRevisions.Select(r => r.Asked).ToHashSet();
            foreach (var q in quests.Where(q => q.WikiTitle is null || !asked.Contains(q.WikiTitle)).OrderBy(q => q.Name, StringComparer.Ordinal))
            {
                var c = WikiMissing.WikiGap(q);
                counts[WikiMissing.MissingOnWiki] = counts.GetValueOrDefault(WikiMissing.MissingOnWiki) + 1;
                (byClass.TryGetValue(WikiMissing.MissingOnWiki, out var titles) ? titles : byClass[WikiMissing.MissingOnWiki] = []).Add(q.Name);
                claims.Add(c);
                await lines.WriteLineAsync(ClaimLine(c, q.TraderId is { } t ? cat.TraderNames.GetValueOrDefault(t, t) : "", null, tarkovDevFile, q.Fingerprint).ToJsonString(json));
            }
        }

        var summary = new StringBuilder();
        summary.AppendLine($"wiki-check, wiki pages tarkov.dev lacks: {members.Count} pages in {WikiMissing.QuestsCategory} (with {listed.Count(m => m.Subcategory)} subcategories) "
                           + $"and {WikiMissing.StoryCategory}, {quests.Count} tarkov.dev quests, {wiki.Requests} wiki requests (category members and revisions)");
        summary.AppendLine($"tarkov.dev: {tarkovDevFile["name"]}, downloaded {tarkovDevFile["downloadedAt"]}, ETag {tarkovDevFile["etag"]}");
        summary.AppendLine($"claims: {claims.Count}");
        summary.AppendLine();
        summary.AppendLine("By class:");
        foreach (var line in WikiMissing.CountLines(counts))
            summary.AppendLine(line);
        summary.AppendLine();
        var missing = byClass.GetValueOrDefault(WikiMissing.MissingInTarkovDev) ?? [];
        summary.AppendLine($"Missing in tarkov.dev ({missing.Count}{(missing.Count > 30 ? ", the first 30" : "")}): {string.Join("; ", missing.Take(30))}");
        summary.AppendLine($"Story chapters ({byClass.GetValueOrDefault(WikiMissing.StoryChapter)?.Count ?? 0}): {string.Join("; ", byClass.GetValueOrDefault(WikiMissing.StoryChapter) ?? [])}");
        await File.WriteAllTextAsync(Path.Combine(outFolder, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        Console.Write(summary.ToString());
        Console.WriteLine($"Written: {Path.Combine(outFolder, "claims.jsonl")}, summary.txt");
    }

    private static async Task RunTraderAsync(string traderName, string outFolder, Shturmap.Session.AppPaths paths, GameData data, List<TdQuest> quests,
        Catalogue cat, JsonObject tarkovDevFile, WikiPictures pictures)
    {
        var trader = data.Traders.Values.FirstOrDefault(t => string.Equals(t.Name, traderName, StringComparison.OrdinalIgnoreCase)
                                                             || string.Equals(t.NormalizedName, traderName, StringComparison.OrdinalIgnoreCase));
        if (trader is null)
        {
            Console.WriteLine($"No trader {traderName} in tarkov.dev's data.");
            return;
        }
        var selected = quests.Where(q => q.TraderId == trader.Id).OrderBy(q => q.Name, StringComparer.Ordinal).ToList();

        var wiki = new WikiApi(WikiApi.CreateClient(CachedHttp.UserAgent), Path.Combine(paths.CacheRoot, "wiki"));
        var revisions = await wiki.RevisionIdsAsync(selected.Select(q => q.WikiTitle).OfType<string>().ToList());
        var pageSources = (await wiki.SourcesAsync(revisions)).ToDictionary(s => s.RevId);

        QuestHistory? history = null;
        string historyNote;
        try
        {
            history = QuestHistory.Open(paths.Database, GameMode.Pve.ToString());
            historyNote = history is null ? "no database in the data folder" : "read (read only)";
        }
        catch (Exception e) when (e is Microsoft.Data.Sqlite.SqliteException or IOException)
        {
            historyNote = $"could not be read: {e.GetType().Name}";
        }

        Directory.CreateDirectory(outFolder);
        var json = new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };
        var problems = new List<string>();
        var historical = new List<string>();
        var claims = new List<Claim>();
        var parsed = new List<(TdQuest, WikiQuestPage?)>();
        await using (var lines = new StreamWriter(Path.Combine(outFolder, "claims.jsonl"), false, new UTF8Encoding(false)))
        {
            foreach (var q in selected)
            {
                var rev = revisions.FirstOrDefault(r => r.Asked == q.WikiTitle);
                if (q.WikiTitle is null || rev is null || !pageSources.TryGetValue(rev.RevId, out var source))
                {
                    problems.Add($"{q.Name}: {(q.WikiTitle is null ? "no wikiLink" : "no wiki page for " + q.WikiTitle)}");
                    parsed.Add((q, null));
                    continue;
                }
                var page = WikiText.Read(source.Content);
                parsed.Add((q, page));
                problems.AddRange(page.Problems.Select(p => $"{q.Name}: {p}"));
                if (page.Historical)
                    historical.Add(q.Name);
                foreach (var c in WikiCompare.Compare(q, page, cat, history))
                {
                    claims.Add(c);
                    await lines.WriteLineAsync(ClaimLine(c, trader.Name, source, tarkovDevFile, q.Fingerprint).ToJsonString(json));
                }
            }
        }

        // The pictures of the pages of quests with an open claim (their Objectives and Guide sections), for the review
        // window: a sidecar per picture in the shared cache's wiki\images folder, with its thumbnail's address and credit.
        var (knownBefore, listedBefore, missingBefore, requestsBefore) = (pictures.Known, pictures.Listed, pictures.Missing, pictures.Requests);
        var openQuests = claims.Where(c => c.SettledBy == WikiCompare.Open).Select(c => c.QuestId).ToHashSet();
        var files = selected.Where(q => openQuests.Contains(q.Id))
            .Select(q => revisions.FirstOrDefault(r => r.Asked == q.WikiTitle) is { } r && pageSources.TryGetValue(r.RevId, out var src) ? src : null)
            .OfType<WikiPageSource>()
            .SelectMany(src => WikiText.FileRefs(WikiText.Section(src.Content, "Objectives")).Concat(WikiText.FileRefs(WikiText.Section(src.Content, "Guide")))
                .Select(f => (f, src.Title, src.RevId)))
            .ToList();
        await pictures.ListAsync(files);

        var variables = WikiCompare.VariableTable(parsed);
        var summary = new StringBuilder();
        summary.AppendLine($"wiki-check {trader.Name}: {selected.Count} quests, {revisions.Count} wiki pages, {wiki.Requests} wiki requests");
        summary.AppendLine($"tarkov.dev: {tarkovDevFile["name"]}, downloaded {tarkovDevFile["downloadedAt"]}, ETag {tarkovDevFile["etag"]}");
        summary.AppendLine($"claims: {claims.Count}");
        summary.AppendLine(WikiCheckPlan.PicturesLine(files.DistinctBy(f => f.f).Count(), pictures.Listed - listedBefore, pictures.Known - knownBefore,
            pictures.Missing - missingBefore, pictures.Requests - requestsBefore));
        summary.AppendLine();
        summary.AppendLine("By verdict:");
        foreach (var g in claims.GroupBy(c => c.Verdict).OrderByDescending(g => g.Count()))
            summary.AppendLine($"  {g.Key,-18} {g.Count(),4}");
        summary.AppendLine("By rule that settled it:");
        foreach (var g in claims.GroupBy(c => c.SettledBy).OrderByDescending(g => g.Count()))
            summary.AppendLine($"  {g.Key,-18} {g.Count(),4}");
        summary.AppendLine();
        summary.AppendLine("Fact kind x verdict x settled by:");
        foreach (var g in claims.GroupBy(c => (c.FactKind, c.Verdict, c.SettledBy)).OrderBy(g => g.Key.FactKind).ThenBy(g => g.Key.Verdict).ThenBy(g => g.Key.SettledBy))
            summary.AppendLine($"  {g.Key.FactKind,-24} {g.Key.Verdict,-18} {g.Key.SettledBy,-18} {g.Count(),4}");
        summary.AppendLine();
        summary.AppendLine($"Global variables against \"one variable = one trader and loyalty level, value = LL quests\": {variables.Variables} variables, "
                           + $"{variables.Consistent} consistent, {variables.Contradicted} contradicted, {variables.Unconfirmed} unconfirmed");
        summary.Append(variables.Text);
        summary.AppendLine();
        summary.AppendLine($"Quest history: {historyNote}" + (history is null ? "" :
            $"; {history.Quests} quests observed in the logs ({history.StartedCount} seen started, {history.CompletedCount} seen completed), with each observation's time; claims it settled: {claims.Count(c => c.SettledBy == WikiCompare.ByHistory)}, claims it noted: {claims.Count(c => c.Notes.Any(n => n.StartsWith("history:", StringComparison.Ordinal)))}"));
        if (history is not null)
        {
            // Every prerequisite tarkov.dev gives for these quests, agreed or not, against the history.
            var needs = selected.SelectMany(q => q.Requires.Select(r => (q.Id, r.QuestId, r.State))).ToList();
            var judged = needs.Where(n => history.CanJudge(n.Item1, n.QuestId)).ToList();
            var ruledOut = judged.Select(n => history.Disproves(n.Item1, n.QuestId, n.State, cat.QuestName)).OfType<string>().ToList();
            summary.AppendLine($"  tarkov.dev's prerequisites of these quests: {needs.Count}; the history can judge {judged.Count}, rules out {ruledOut.Count}");
            foreach (var r in ruledOut)
                summary.AppendLine("    " + r);
        }
        summary.AppendLine();
        summary.AppendLine($"Pages marked historical content on the wiki ({historical.Count}): {string.Join("; ", historical)}");
        summary.AppendLine($"Parse failures ({problems.Count}):");
        foreach (var p in problems)
            summary.AppendLine("  " + p);
        await File.WriteAllTextAsync(Path.Combine(outFolder, "summary.txt"), summary.ToString(), new UTF8Encoding(false));
        Console.Write(summary.ToString());
        Console.WriteLine($"Written: {Path.Combine(outFolder, "claims.jsonl")}, summary.txt");
    }
}
