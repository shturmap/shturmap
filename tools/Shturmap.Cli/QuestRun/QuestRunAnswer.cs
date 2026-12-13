using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;

namespace Shturmap.Cli.QuestRun;

internal static class QuestRunAnswer
{
    // These are ReviewAnswer's spellings. Any other nonempty value is a fixed, literal display value.
    public static string Append(string dataRoot, string factId, string value, DateTimeOffset? at = null)
    {
        if (string.IsNullOrWhiteSpace(value) || value is "undo" or "do-not-ship")
            throw new ArgumentException("Use tarkovDev, wiki, skip, or a literal value. Pin and undo in the review window.");
        var root = Path.Combine(dataRoot, "quest-run");
        if (WikiCheckPlan.InsideRepository(root))
            throw new InvalidOperationException("The data folder is inside the repository; give another with --data.");
        var fact = QuestRunFacts.ReadFacts(Path.Combine(root, "facts.jsonl")).SingleOrDefault(f => f.Fact == factId)
            ?? throw new ArgumentException("Unknown fact: " + factId);
        var runs = Path.Combine(root, "runs");
        var manifestPath = Directory.Exists(runs) ? Directory.GetFiles(runs, "manifest.json", SearchOption.AllDirectories)
            .OrderByDescending(p => int.TryParse(Path.GetFileName(Path.GetDirectoryName(p)), out var n) ? n : 0).FirstOrDefault() : null;
        var manifest = manifestPath is null ? null : JsonSerializer.Deserialize<QuestRunManifest>(File.ReadAllText(manifestPath), QuestRunReader.Json);
        var sourcesPath = Path.Combine(root, "sources.jsonl");
        var sources = (manifest?.Items ?? []).Concat(File.Exists(sourcesPath)
            ? File.ReadLines(sourcesPath).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<SourceItem>(l, QuestRunReader.Json)!).ToList() : []).ToList();
        var wiki = sources.FirstOrDefault(i => i.Source == "wiki" && i.Key == "page:" + fact.Values.Wiki?.From["page"]
            && i.Revision == fact.Values.Wiki?.From["rev"]?.ToString());
        var dev = sources.FirstOrDefault(i => i.Source == "tarkov.dev" && i.Key == fact.Values.TarkovDev?.From["file"]?.GetValue<string>()
            && (fact.Values.TarkovDev?.From["sha"] is not { } sha || i.Hash == sha.GetValue<string>()));
        var choice = value is "tarkovDev" or "wiki" or "skip" ? value : "fixed";
        var line = new JsonObject
        {
            ["questId"] = fact.Quest, ["questName"] = fact.QuestName, ["factKind"] = fact.Kind, ["factIndex"] = fact.FactIndex,
            ["answer"] = choice,
            ["value"] = choice == "skip" ? null : choice == "wiki" ? Text(fact.Values.Wiki) : choice == "tarkovDev" ? Text(fact.Values.TarkovDev) : value,
            ["group"] = null, ["answeredAt"] = (at ?? DateTimeOffset.UtcNow).ToString("O"),
            ["wikiTitle"] = wiki?.Title ?? "", ["wikiRevId"] = fact.Values.Wiki?.From["rev"]?.GetValue<long>() ?? 0,
            ["wikiRevTimestamp"] = wiki?.RevisedAt?.ToString("O"),
            ["tarkovDevFile"] = new JsonObject
            {
                ["name"] = dev is null ? "" : QuestRunFiles.All.First(f => f.Key == dev.Key).CacheName,
                ["downloadedAt"] = dev?.FetchedAt.ToString("O"), ["etag"] = dev?.ETag,
            },
            ["tarkovDevQuestFingerprint"] = fact.Values.TarkovDev?.From["fingerprint"]?.GetValue<string>() ?? "",
            ["settledBy"] = fact.Rule, ["tarkovDevValue"] = Text(fact.Values.TarkovDev), ["wikiValue"] = Text(fact.Values.Wiki),
        };
        var path = Path.Combine(dataRoot, WikiCheckPlan.RunsFolder, "answers.jsonl");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllLines(path, [line.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping })], new UTF8Encoding(false));
        return path;
    }

    private static string Text(FactSource? source) => source?.Display ?? source?.Value?.ToJsonString() ?? "";
}
