using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Core.Logs;

namespace Shturmap.Data.TarkovDev;

/// <summary>Format 1 quest facts, overlaid after loading tasks. No wiki text is carried here.</summary>
public static class QuestCorrections
{
    public sealed record Document(int Run, IReadOnlyList<JsonObject> Facts);
    public sealed record Done(JsonObject Entry, string Status, bool SourcesDiffer = false, JsonNode? Other = null);
    public sealed record Result(IReadOnlyDictionary<string, ApiTask> Tasks, IReadOnlyList<Done> Done, int? Run = null, LoadProblem? Problem = null);

    public static Document Parse(string json)
    {
        try
        {
            var root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
            if (root["format"]?.GetValue<int>() != 1 || root["run"]?.GetValue<int>() is not { } run
                || root["facts"] is not JsonArray facts || root["quests"] is not JsonArray { Count: 0 }
                || root["retired"] is not JsonArray { Count: 0 })
                throw new JsonException("Unsupported quest corrections format.");
            // Added quests and retired quest ids belong to slice 7; zones belong to slice 5.
            var entries = new List<JsonObject>();
            foreach (var node in facts)
            {
                var entry = node as JsonObject ?? throw new JsonException();
                if (string.IsNullOrEmpty(entry["quest"]?.GetValue<string>())
                    || entry["by"]?.GetValue<string>() is not ("wiki" or "shturmap"))
                    throw new JsonException("Invalid quest correction.");
                var kind = entry["kind"]?.GetValue<string>();
                var mark = entry["mark"]?.GetValue<bool>() == true;
                if (entry["objective"] is { } objective)
                    _ = objective.GetValue<string>();
                if (entry["line"] is { } line)
                    _ = line.GetValue<string>();
                // A hand-over only the wiki has is one mark with its item, count and found in raid together.
                if (kind is not ("minLevel" or "unlockedBy" or "neededKeys" or "count" or "foundInRaid" or "maps" or "handOverItem")
                    || kind == "handOverItem" && !mark
                    || (kind is "count" or "foundInRaid") && entry["objective"] is null
                    || !mark && kind == "maps" && entry["objective"] is null)
                    throw new JsonException("Unsupported quest correction kind or target.");
                Validate(kind!, entry[mark ? "other" : "value"]);
                if (entry["modes"] is { } modes && (modes is not JsonArray array
                    || array.Any(m => m?.GetValue<string>() is not ("pve" or "regular"))))
                    throw new JsonException("Unsupported quest correction mode.");
                entries.Add(entry);
            }
            return new(run, entries);
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            throw new JsonException("Invalid quest corrections.", e);
        }
    }

    private static void Validate(string kind, JsonNode? value)
    {
        if (value is null)
            throw new JsonException("Missing quest correction value.");
        if (kind is "minLevel" or "count")
            _ = value.GetValue<int>();
        else if (kind == "foundInRaid")
            _ = value.GetValue<bool>();
        else if (kind == "handOverItem")
        {
            if (value is not JsonObject handOver || handOver["items"] is not JsonArray { Count: > 0 } items)
                throw new JsonException("Expected a hand-over.");
            foreach (var item in items)
                if (item?.GetValue<string>() is null)
                    throw new JsonException("Invalid fact id.");
            if (handOver["count"] is { } count)
                _ = count.GetValue<int>();
            if (handOver["foundInRaid"] is { } fir)
                _ = fir.GetValue<bool>();
        }
        else if (value is not JsonArray array)
            throw new JsonException("Expected a fact list.");
        else if (kind == "unlockedBy")
        {
            foreach (var pair in array)
                if (pair is not JsonArray { Count: 2 } p || p[0]?.GetValue<string>() is null
                    || p[1]?.GetValue<string>() is not ("started" or "completed" or "failed"))
                    throw new JsonException("Invalid prerequisite.");
        }
        else
            foreach (var item in array)
                if (item?.GetValue<string>() is null)
                    throw new JsonException("Invalid fact id.");
    }

    public static Result Apply(IReadOnlyDictionary<string, ApiTask> tasks, string file, GameMode mode)
    {
        Document document;
        try { document = Parse(file); }
        catch (JsonException e) { return new(tasks, [], Problem: LoadProblem.Explain(e)); }
        var result = tasks.ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
        var done = new List<Done>();
        foreach (var entry in document.Facts)
        {
            if (entry["modes"] is JsonArray modes && !modes.Any(m => m!.GetValue<string>() == GameData.Slug(mode)))
                continue;
            var id = entry["quest"]!.GetValue<string>();
            var objective = entry["objective"]?.GetValue<string>();
            var kind = entry["kind"]!.GetValue<string>();
            if (!result.TryGetValue(id, out var task) || objective is not null && !(task.Objectives ?? []).Any(o => o.Id == objective))
            {
                done.Add(new(entry, "skipped"));
                continue;
            }
            var current = ValueOf(task, kind, objective);
            var mark = entry["mark"]?.GetValue<bool>() == true;
            var value = entry[mark ? "other" : "value"];
            if (Same(current, value))
            {
                done.Add(new(entry, "no longer needed"));
                continue;
            }
            if (mark)
            {
                done.Add(new(entry, "mark only", true, value?.DeepClone()));
                continue;
            }
            result[id] = kind switch
            {
                "minLevel" => task with { MinPlayerLevel = value!.GetValue<int>() },
                "unlockedBy" => task with { TaskRequirements = value!.AsArray().GroupBy(p => p![0]!.GetValue<string>())
                    .Select(g => new ApiTaskRequirement(g.Key, g.SelectMany(p => States(p![1]!.GetValue<string>())).Distinct().ToList())).ToList() },
                "neededKeys" => task with { NeededKeys = Keys(task, Strings(value)) },
                _ => task with { Objectives = task.Objectives!.Select(o => o.Id != objective ? o : kind switch
                {
                    "count" => o with { Count = value!.GetValue<int>() },
                    "foundInRaid" => o with { FoundInRaid = value!.GetValue<bool>() },
                    "maps" => o with { Maps = Strings(value) },
                    _ => o,
                }).ToList() },
            };
            done.Add(new(entry, "applied", Gives(current), current?.DeepClone()));
        }
        return new(result, done, document.Run);
    }

    private static string[] States(string state) => state switch
    {
        "started" => ["active", "complete"], "completed" => ["complete"], _ => [state],
    };

    private static IEnumerable<string> FactStates(List<string>? states) => states is null or { Count: 0 } ? [""]
        : states.Where(s => s != "complete" || !states.Contains("active")).Select(s => s switch
        {
            "active" => "started", "complete" => "completed", _ => s,
        }).Distinct();

    // Keep known keys' map associations; keys absent from the source have no known map association.
    private static List<ApiNeededKeys> Keys(ApiTask task, List<string> keys)
    {
        var kept = (task.NeededKeys ?? []).Select(k => k with { Keys = (k.Keys ?? []).Where(keys.Contains).ToList() })
            .Where(k => k.Keys!.Count > 0).ToList();
        var added = keys.Except(kept.SelectMany(k => k.Keys!)).ToList();
        if (added.Count > 0)
            kept.Add(new(null, added));
        return kept;
    }

    /// <summary>The loaded value in the corrections file's vocabulary, also used by S9 for retirement.</summary>
    public static JsonNode? ValueOf(ApiTask task, string kind, string? objective = null)
    {
        var target = task.Objectives?.FirstOrDefault(o => o.Id == objective);
        return kind switch
        {
            "minLevel" => task.MinPlayerLevel is > 0 ? JsonValue.Create(task.MinPlayerLevel.Value) : null,
            "unlockedBy" => new JsonArray([.. (task.TaskRequirements ?? []).SelectMany(r => FactStates(r.Status)
                .Select(s => (JsonNode)new JsonArray(r.Task, s)))]),
            "neededKeys" => Set((task.NeededKeys ?? []).SelectMany(k => k.Keys ?? [])),
            "count" => target?.Count is { } count ? JsonValue.Create(count) : null,
            "foundInRaid" => target is not null ? JsonValue.Create(target.FoundInRaid) : null,
            "maps" => Set(target is not null ? Maps(target) : (task.Objectives ?? []).SelectMany(Maps)),
            "handOverItem" => target is null ? null : Set(target.Items ?? (target.QuestItem is { } item ? [item] : [])),
            _ => null,
        };
        static IEnumerable<string> Maps(ApiObjective o) => o.Maps is { Count: >= 10 } ? [] : o.Maps ?? [];
    }

    private static List<string> Strings(JsonNode? value) => value!.AsArray().Select(v => v!.GetValue<string>()).ToList();
    private static JsonArray Set(IEnumerable<string> values) => new([.. values.Distinct().Order(StringComparer.Ordinal).Select(v => (JsonNode)JsonValue.Create(v)!)]);
    private static bool Gives(JsonNode? value) => value is not null && value is not JsonArray { Count: 0 };

    public static bool Same(JsonNode? a, JsonNode? b) => Canonical(a) == Canonical(b);
    private static string Canonical(JsonNode? node) => node is JsonArray array
        ? "[" + string.Join(",", array.Select(Canonical).Distinct().Order(StringComparer.Ordinal)) + "]" : node?.ToJsonString() ?? "null";
}
