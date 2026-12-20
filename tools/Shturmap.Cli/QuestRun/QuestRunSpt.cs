using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Core.Quests;

namespace Shturmap.Cli.QuestRun;

/// <summary>The quest templates file of a pinned commit, as kept in the shared cache; Path is null when none is there.</summary>
internal sealed record SptFile(string? Path, string Commit, string Hash, DateTimeOffset FetchedAt, int Requests, string Note);

/// <summary>An objective of a story step: one of the step's conditions for finishing, typed by Shturmap's words for
/// objectives where one fits, else <c>condition</c> with SPT's condition type as its kind. Ids, numbers and yes or no
/// only. Maps are the condition's own; Location is its step's map, where the step names one. Text is the condition's
/// English words, held in memory to match the wiki's lines (<see cref="QuestRunStory.TextMatches"/>) and fingerprint
/// the objective for the picture reader, never written as readable objective text.
/// A condition the app words itself carries its facts: Target (a quest, a trader, a skill's key or a hideout area's
/// number), Value (the level or standing), Above (more than Value, not at least) and States (a quest's accepted states).</summary>
internal sealed record SptObjective(string Id, string Kind, string Type, int? Count, IReadOnlyList<string> Items, bool FoundInRaid,
    IReadOnlyList<string> Maps, IReadOnlyList<string> Zones, string? Parent, string? Location = null, string? Text = null,
    string? Target = null, double? Value = null, bool Above = false, IReadOnlyList<string>? States = null);

/// <summary>A story chapter (Chapter null, Steps in play order) or one of its steps (Chapter set, Objectives in order).</summary>
internal sealed record SptQuest(string Id, string? Name, string? Trader, string? Chapter, int? MinLevel,
    IReadOnlyList<(string Quest, string State)> UnlockedBy, IReadOnlyList<string> Steps, IReadOnlyList<SptObjective> Objectives);

/// <summary>The chapters, their steps by id, and what the templates hold that the story leaves out, counted.</summary>
internal sealed record SptStory(IReadOnlyList<SptQuest> Chapters, IReadOnlyDictionary<string, SptQuest> Steps,
    int MissingSteps, int StartConditionsLeftOut, IReadOnlyList<string> UnknownLocations);

/// <summary>
/// Single Player Tarkov's quest templates (CC BY-NC-SA 4.0) at a pinned commit of SP-Tushonka/server-csharp, the fork
/// whose data follows the live game (owner, 2026-12-18: the story chapters' objectives come from them). The file is
/// asked for from GitHub's raw host, and from its LFS media host where the raw host answers with an LFS pointer; it is
/// kept per commit in the shared cache and asked for only while none with the pinned SHA-256 is there. Ids, numbers and
/// yes or no are read from it, and a short English name; of its texts only the English objective texts, to match the
/// wiki's lines and produce word hashes in memory, never written as readable objective text (DESIGN.md §3).
/// </summary>
internal static partial class QuestRunSpt
{
    public const string Commit = "f68f2a53d3c5d12bfb8d548afae56fc33db1b8a1";
    public const string Sha256 = "b0f430ba592508cb3f9d8f2191ffc980b94cd497f36770502bb7957b0b969ea8";
    public const string Key = "quests";

    private const string FilePath = "SP-Tushonka/server-csharp/{0}/Libraries/SPTushonka.Server.Assets/SPT_Data/database/templates/quests.json";

    public static IReadOnlyList<Uri> Sources(string commit) =>
    [
        new("https://raw.githubusercontent.com/" + string.Format(System.Globalization.CultureInfo.InvariantCulture, FilePath, commit)),
        new("https://media.githubusercontent.com/media/" + string.Format(System.Globalization.CultureInfo.InvariantCulture, FilePath, commit)),
    ];

    public static string PathIn(string cacheRoot, string commit = Commit) => Path.Combine(cacheRoot, "spt", $"quests.{commit[..12]}.json");

    public static string Hash(byte[] bytes) => Convert.ToHexStringLower(SHA256.HashData(bytes));

    /// <summary>The cached file when its SHA-256 is the pinned one (no request); else, online, the first download of
    /// <see cref="Sources"/> whose SHA-256 is the pinned one.</summary>
    public static async Task<SptFile> FetchAsync(HttpClient? client, string cacheRoot, bool offline, string commit = Commit, string sha = Sha256)
    {
        var path = PathIn(cacheRoot, commit);
        var meta = path + ".meta.json";
        if (File.Exists(path) && Hash(await File.ReadAllBytesAsync(path)) == sha)
        {
            var at = File.Exists(meta) && JsonNode.Parse(await File.ReadAllTextAsync(meta))?["fetchedAt"]?.GetValue<DateTimeOffset>() is { } t
                ? t : File.GetLastWriteTimeUtc(path);
            return new(path, commit, sha, at, 0, $"spt: quests.json of {commit[..12]} reused from the cache");
        }
        if (offline || client is null)
            return new(null, commit, sha, DateTimeOffset.UtcNow, 0, $"spt: quests.json of {commit[..12]} not cached{(offline ? "; offline" : "")}");
        byte[]? bytes = null;
        Uri? from = null;
        var requests = 0;
        var other = false;
        foreach (var uri in Sources(commit))
        {
            requests++;
            try
            {
                var body = await client.GetByteArrayAsync(uri);
                if (Hash(body) == sha)
                {
                    (bytes, from) = (body, uri);
                    break;
                }
                other = true;
            }
            catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
            {
                // The next host may have it.
            }
        }
        if (bytes is null)
            return new(null, commit, sha, DateTimeOffset.UtcNow, requests, $"spt: quests.json of {commit[..12]} "
                + (other ? "fetched with another SHA-256; not kept" : "could not be fetched"));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        await File.WriteAllBytesAsync(path + ".part", bytes);
        File.Move(path + ".part", path, overwrite: true);
        var now = DateTimeOffset.UtcNow;
        await File.WriteAllTextAsync(meta, new JsonObject
        {
            ["commit"] = commit, ["sha256"] = sha, ["url"] = from!.ToString(), ["fetchedAt"] = now,
        }.ToJsonString(), new UTF8Encoding(false));
        return new(path, commit, sha, now, requests, $"spt: quests.json of {commit[..12]} fetched");
    }

    private static readonly Dictionary<string, SptStory> Parsed = [];

    /// <summary>The story of a cached file, parsed once per file and map list.</summary>
    public static SptStory Read(string path, string hash, IReadOnlyDictionary<string, string> mapIds)
    {
        var key = hash + "|" + string.Join(",", mapIds.OrderBy(m => m.Key, StringComparer.Ordinal).Select(m => m.Key + "=" + m.Value));
        lock (Parsed)
        {
            if (!Parsed.TryGetValue(key, out var story))
                Parsed[key] = story = Parse(File.ReadAllText(path), mapIds);
            return story;
        }
    }

    [GeneratedRegex("^[0-9a-f]{24}$")]
    private static partial Regex GameId();

    /// <summary>A short English name only: at most 60 characters, no sentence.</summary>
    private static string? ShortName(string? name) =>
        name is { Length: > 0 and <= 60 } && !name.Any(c => c is '.' or '!' or '?' or '\n') ? name.Trim() : null;

    /// <summary>
    /// The chapters and steps of the templates marked <c>isStoryQuest</c>. A chapter is a story template that no other
    /// template finishes on: its conditions for finishing are its steps (Quest conditions, in their index order). A
    /// step's prerequisites are its Quest conditions for starting; its objectives its other conditions for finishing.
    /// Parts are then ordered along the chapter's unlock chain, outside roots last, with list order breaking ties.
    /// Map names in counters ("bigmap") become map ids through <paramref name="mapIds"/> (tarkov.dev's nameId, case
    /// ignored).
    /// </summary>
    public static SptStory Parse(string json, IReadOnlyDictionary<string, string> mapIds)
    {
        var byName = new Dictionary<string, string>(mapIds, StringComparer.OrdinalIgnoreCase);
        var unknown = new SortedSet<string>(StringComparer.Ordinal);
        var root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException("Expected the quest templates.");
        var templates = root["data"] is JsonObject data ? data : root;
        var all = templates.Where(kv => kv.Value is JsonObject).ToDictionary(kv => kv.Key, kv => (JsonObject)kv.Value!, StringComparer.Ordinal);
        var story = all.Where(kv => kv.Value["isStoryQuest"]?.GetValue<bool>() == true).Select(kv => kv.Key).ToHashSet(StringComparer.Ordinal);
        IEnumerable<JsonObject> Conditions(JsonObject t, string section) =>
            (t["conditions"]?[section] as JsonArray ?? []).OfType<JsonObject>();
        static string Type(JsonObject c) => c["conditionType"]?.GetValue<string>() ?? "";
        var finishedOn = story.SelectMany(id => Conditions(all[id], "AvailableForFinish").Where(c => Type(c) == "Quest"))
            .Select(c => c["target"]?.GetValue<string>()).OfType<string>().ToHashSet(StringComparer.Ordinal);
        var chapters = new List<SptQuest>();
        var steps = new Dictionary<string, SptQuest>(StringComparer.Ordinal);
        int missing = 0, leftOut = 0;
        foreach (var id in story.Where(id => !finishedOn.Contains(id)).Order(StringComparer.Ordinal))
        {
            var chapter = all[id];
            var stepIds = Conditions(chapter, "AvailableForFinish").Where(c => Type(c) == "Quest")
                .OrderBy(c => c["index"]?.GetValue<int>() ?? 0).Select(c => c["target"]?.GetValue<string>()).OfType<string>()
                .Distinct().ToList();
            if (stepIds.Count == 0)
                continue;
            var present = stepIds.Where(all.ContainsKey).ToList();
            missing += stepIds.Count - present.Count;
            leftOut += Conditions(chapter, "AvailableForStart").Count(c => Type(c) is not ("Quest" or "Level"));
            chapters.Add(new SptQuest(id, Name(chapter, id), null, null, Level(chapter), Prerequisites(chapter), present, []));
            foreach (var stepId in present.Where(s => !steps.ContainsKey(s)))
            {
                var step = all[stepId];
                leftOut += Conditions(step, "AvailableForStart").Count(c => Type(c) is not ("Quest" or "Level"));
                var location = step["location"]?.GetValue<string>() is { } l && GameId().IsMatch(l) ? l : null;
                steps[stepId] = new SptQuest(stepId, Name(step, stepId), step["traderId"]?.GetValue<string>(), id, Level(step),
                    Prerequisites(step), [], Conditions(step, "AvailableForFinish").Select(c => Objective(c, location, step)).OfType<SptObjective>().ToList());
            }
        }
        chapters = chapters.Select(c => c with
        {
            Steps = StoryPartOrder.Order(c.Id, c.Steps, id => steps[id].UnlockedBy.Select(u => u.Quest)),
        }).ToList();
        return new(chapters, steps, missing, leftOut, unknown.ToList());

        string? Name(JsonObject t, string id) => ShortName(t["localization"]?["en"]?[id + " name"]?.GetValue<string>());

        int? Level(JsonObject t) => Conditions(t, "AvailableForStart").FirstOrDefault(c => Type(c) == "Level")?["value"] is JsonValue v
            && v.TryGetValue<double>(out var n) ? (int)n : null;

        List<(string, string)> Prerequisites(JsonObject t) => Conditions(t, "AvailableForStart").Where(c => Type(c) == "Quest")
            .SelectMany(c => States(c).Select(s => (c["target"]?.GetValue<string>() ?? "", s))).Where(p => p.Item1.Length > 0)
            .Distinct().ToList();

        SptObjective? Objective(JsonObject c, string? location, JsonObject step)
        {
            var kind = Type(c);
            if (c["id"]?.GetValue<string>() is not { Length: > 0 } id)
                return null;
            var counters = (c["counter"]?["conditions"] as JsonArray ?? []).OfType<JsonObject>().ToList();
            var counterTypes = counters.Select(Type).ToHashSet(StringComparer.Ordinal);
            var type = kind switch
            {
                "HandoverItem" => "giveItem",
                "FindItem" or "HasItem" => "findItem",
                "LeaveItemAtLocation" => "plantItem",
                "VisitPlace" or "LocationTrigger" => "visit",
                "CounterCreator" when counterTypes.Contains("Kills") => "shoot",
                "CounterCreator" when counterTypes.Contains("VisitPlace") => "visit",
                "CounterCreator" when counterTypes.Contains("ExitStatus") || counterTypes.Contains("ExitName") => "extract",
                "CounterCreator" when counterTypes.Contains("LaunchFlare") => "useItem",
                _ => "condition",
            };
            var items = type == "condition" && kind != "CompletableItem" ? [] : Strings(c["target"]).Where(s => GameId().IsMatch(s)).ToList();
            var maps = new List<string>();
            foreach (var name in counters.Where(x => Type(x) == "Location").SelectMany(x => Strings(x["target"])))
            {
                if (byName.TryGetValue(name, out var mapId))
                    maps.Add(mapId);
                else
                    unknown.Add(name);
            }
            var zones = (kind switch
            {
                "VisitPlace" or "LocationTrigger" => Strings(c["target"]),
                "LeaveItemAtLocation" => Strings(c["zoneIds"]),
                _ => counters.SelectMany(x => Type(x) switch
                {
                    "VisitPlace" => Strings(x["target"]),
                    "InZone" => Strings(x["zoneIds"]),
                    _ => [],
                }),
            }).Where(z => z.Length > 0).Distinct(StringComparer.Ordinal).ToList();
            int? count = type != "condition" && c["value"] is JsonValue value && value.TryGetValue<double>(out var number)
                && number == Math.Floor(number) && number is >= 0 and <= int.MaxValue ? (int)number : null;
            var parent = c["parentId"]?.GetValue<string>() is { Length: > 0 } p ? p : null;
            // The facts a condition is worded from in the app: whose, which and how much; ids and numbers only.
            var worded = type == "condition" && kind is "Quest" or "TraderLoyalty" or "TraderStanding" or "Skill" or "HideoutArea";
            var target = !worded ? null : kind == "HideoutArea"
                ? c["areaType"] is JsonValue area && area.TryGetValue<int>(out var n) ? n.ToString(System.Globalization.CultureInfo.InvariantCulture) : null
                : c["target"] is JsonValue t && t.TryGetValue<string>(out var s) && s.Length > 0 ? s : null;
            double? amount = worded && kind != "Quest" && c["value"] is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;
            var above = worded && c["compareMethod"]?.GetValue<string>() is ">";
            IReadOnlyList<string>? states = worded && kind == "Quest" ? States(c).ToList() : null;
            return new SptObjective(id, kind, type, count, items.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
                c["onlyFoundInRaid"]?.GetValue<bool>() == true, maps.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList(),
                zones, parent, location, step["localization"]?["en"]?[id]?.GetValue<string>() is { Length: > 0 } text ? text : null,
                target, amount, above, states);
        }
    }

    private static IEnumerable<string> States(JsonObject condition)
    {
        var codes = (condition["status"] as JsonArray ?? []).Select(s => s is JsonValue v && v.TryGetValue<int>(out var n) ? n : -1).ToHashSet();
        // QuestStatus: 2 started, 4 success, 5 fail. Started includes completed, as tarkov.dev's "active, complete".
        if (codes.Contains(2))
            yield return "started";
        else if (codes.Contains(4))
            yield return "completed";
        if (codes.Contains(5))
            yield return "failed";
    }

    private static IEnumerable<string> Strings(JsonNode? node) => node switch
    {
        JsonArray a => a.Select(n => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null).OfType<string>(),
        JsonValue v when v.TryGetValue<string>(out var s) => [s],
        _ => [],
    };
}
