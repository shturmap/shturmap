using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Core.Logs;
using Shturmap.Data.Wiki;

namespace Shturmap.Data.TarkovDev;

/// <summary>Format 1 quest facts, overlaid after loading tasks; and the raid briefs and picture associations, the only
/// wiki-derived text and picture records, carried as they are (<see cref="QuestWiki"/>; docs/QUESTVIEW.md §9 to §11).</summary>
public static class QuestCorrections
{
    /// <summary>What the id of a story part only the wiki tells of starts with, and its objectives' ids: never a game id,
    /// which is 24 hexadecimal digits.</summary>
    public const string WikiIdHead = "wiki:";

    public sealed record Document(int Run, IReadOnlyList<JsonObject> Facts)
    {
        /// <summary>Added quests: the story chapters and their steps, which tarkov.dev leaves out.</summary>
        public IReadOnlyList<JsonObject> Quests { get; init; } = [];

        public IReadOnlyList<RaidBrief> Briefs { get; init; } = [];

        public IReadOnlyList<QuestPicture> Pictures { get; init; } = [];

        /// <summary>Quest items tarkov.dev has no name for, named as the wiki does: item, name, and the page and revision
        /// read.</summary>
        public IReadOnlyList<JsonObject> ItemNames { get; init; } = [];

        /// <summary>Story parts the game's data lacks and the wiki tells of: like <see cref="Quests"/>, with ids of our own,
        /// the modes they stand in and their raid brief. A section of its own, so a build that doesn't know it shows none
        /// of them rather than all of them unmarked.</summary>
        public IReadOnlyList<JsonObject> WikiParts { get; init; } = [];

        /// <summary>The story chapters' endings, forks and ways (<see cref="TarkovDev.StoryEndings"/>), in a section of their own too.</summary>
        public IReadOnlyList<JsonObject> StoryEndings { get; init; } = [];
    }
    public sealed record Done(JsonObject Entry, string Status, bool SourcesDiffer = false, JsonNode? Other = null);
    public sealed record Result(IReadOnlyDictionary<string, ApiTask> Tasks, IReadOnlyList<Done> Done, int? Run = null, LoadProblem? Problem = null)
    {
        public IReadOnlyList<RaidBrief> Briefs { get; init; } = [];

        public IReadOnlyList<QuestPicture> Pictures { get; init; } = [];

        /// <summary>Item names by id, for items tarkov.dev has none for.</summary>
        public IReadOnlyDictionary<string, string> ItemNames { get; init; } = new Dictionary<string, string>();

        /// <summary>The story chapters' endings, for the mode.</summary>
        public IReadOnlyList<StoryEndings> StoryEndings { get; init; } = [];

        /// <summary>Where the file came from: "downloaded" (the repository's, at runtime) or "build" (the copy the build
        /// carries).</summary>
        public string? Source { get; init; }
    }

    /// <summary>The file's section with the facts of the kind "keys".</summary>
    public const string ObjectiveKeys = "objectiveKeys";

    /// <summary>The section with the pictures of where a story chapter starts, on its first part: none of its objectives'
    /// places, and in a section an older app reads past (build ruling, 2026-12-22).</summary>
    public const string StartPictures = "startPictures";

    public static Document Parse(string json)
    {
        try
        {
            var root = JsonNode.Parse(json) as JsonObject ?? throw new JsonException();
            if (root["format"]?.GetValue<int>() != 1 || root["run"]?.GetValue<int>() is not { } run
                || root["facts"] is not JsonArray facts || root["quests"] is not JsonArray quests
                || root["retired"] is not JsonArray { Count: 0 })
                throw new JsonException("Unsupported quest corrections format.");
            // Added trader quests and retired quest ids belong to slice 7; zones belong to slice 5.
            var entries = new List<JsonObject>();
            // An objective's keys stand in a section of their own: 0.9.0-beta.1 refuses the whole file for a kind of fact it
            // doesn't know, and reads past a section it doesn't know (build ruling, 2026-12-22).
            var objectiveKeys = (root[ObjectiveKeys] as JsonArray ?? []).ToHashSet();
            foreach (var node in facts.Concat(objectiveKeys))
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
                if (kind is not ("minLevel" or "unlockedBy" or "neededKeys" or "count" or "foundInRaid" or "maps" or "handOverItem" or "keys")
                    || kind == "keys" != objectiveKeys.Contains(node)
                    || kind == "handOverItem" && !mark
                    || (kind is "count" or "foundInRaid" or "keys") && entry["objective"] is null
                    || !mark && kind == "maps" && entry["objective"] is null)
                    throw new JsonException("Unsupported quest correction kind or target.");
                Validate(kind!, entry[mark ? "other" : "value"]);
                if (entry["modes"] is { } modes && (modes is not JsonArray array
                    || array.Any(m => m?.GetValue<string>() is not ("pve" or "regular"))))
                    throw new JsonException("Unsupported quest correction mode.");
                entries.Add(entry);
            }
            return new(run, entries)
            {
                Quests = quests.Select(ValidateQuest).ToList(),
                Briefs = QuestWiki.ReadBriefs(root["briefs"]),
                Pictures = [.. QuestWiki.ReadPictures(root[StartPictures], start: true), .. QuestWiki.ReadPictures(root["pictures"])],
                ItemNames = (root["itemNames"] as JsonArray ?? []).Select(ValidateItemName).ToList(),
                WikiParts = (root["wikiParts"] as JsonArray ?? []).Select(ValidateWikiPart).ToList(),
                StoryEndings = (root["storyEndings"] as JsonArray ?? []).Select(ValidateEndings).ToList(),
            };
        }
        catch (Exception e) when (e is InvalidOperationException or FormatException)
        {
            throw new JsonException("Invalid quest corrections.", e);
        }
    }

    private static JsonObject ValidateItemName(JsonNode? node) =>
        node is JsonObject item && !string.IsNullOrEmpty(item["item"]?.GetValue<string>()) && item["name"]?.GetValue<string>() is { Length: > 0 and <= 80 }
            && item["page"]?.GetValue<long>() is > 0 && item["rev"]?.GetValue<long>() is > 0 ? item : throw new JsonException("Invalid item name.");

    private static JsonObject ValidateEndings(JsonNode? node)
    {
        _ = StoryEndings.Read(node, null);
        return (JsonObject)node!;
    }

    private static JsonObject ValidateWikiPart(JsonNode? node)
    {
        var part = ValidateQuest(node);
        if (!OurId(part["id"]) || part["chapter"] is null || part["steps"] is not null || part["wiki"]?["licence"]?.GetValue<string>() is not { Length: > 0 }
            || part["objectives"] is not JsonArray { Count: > 0 } objectives || objectives.Any(o => !OurId(o!["id"])))
            throw new JsonException("Invalid story part from the wiki.");
        if (part["modes"] is { } modes && (modes is not JsonArray { Count: > 0 } array || array.Any(m => m?.GetValue<string>() is not ("pve" or "regular"))))
            throw new JsonException("Unsupported quest correction mode.");
        return part;

        static bool OurId(JsonNode? id) => id?.GetValue<string>().StartsWith(WikiIdHead, StringComparison.Ordinal) == true;
    }

    // A story chapter or step: ids, numbers, yes or no, and a short name; the app words its objectives itself.
    private static JsonObject ValidateQuest(JsonNode? node)
    {
        var quest = node as JsonObject ?? throw new JsonException("Invalid added quest.");
        if (string.IsNullOrEmpty(quest["id"]?.GetValue<string>()) || quest["story"]?.GetValue<bool>() != true)
            throw new JsonException("Unsupported added quest.");
        _ = quest["name"]?.GetValue<string>();
        _ = quest["trader"]?.GetValue<string>();
        _ = quest["chapter"]?.GetValue<string>();
        _ = quest["minLevel"]?.GetValue<int>();
        if (quest["wiki"] is { } source)
        {
            if (source is not JsonObject wiki || wiki["page"]?.GetValue<long>() is not > 0 || wiki["rev"]?.GetValue<long>() is not > 0)
                throw new JsonException("Invalid story wiki source.");
            _ = wiki["anchor"]?.GetValue<string>();
        }
        Validate("unlockedBy", quest["unlockedBy"] ?? new JsonArray());
        Ids(quest["steps"]);
        foreach (var o in quest["objectives"] as JsonArray ?? [])
        {
            if (o is not JsonObject objective || string.IsNullOrEmpty(objective["id"]?.GetValue<string>())
                || string.IsNullOrEmpty(objective["type"]?.GetValue<string>()))
                throw new JsonException("Invalid added objective.");
            _ = objective["kind"]?.GetValue<string>();
            _ = objective["count"]?.GetValue<int>();
            _ = objective["foundInRaid"]?.GetValue<bool>();
            _ = objective["optional"]?.GetValue<bool>();
            _ = objective["target"]?.GetValue<string>();
            _ = objective["value"]?.GetValue<double>();
            _ = objective["above"]?.GetValue<bool>();
            Ids(objective["states"]);
            Ids(objective["items"]);
            Ids(objective["maps"]);
            Ids(objective["zones"]);
            Ids(objective["wordHashes"]);
            foreach (var set in objective["keys"] as JsonArray ?? [])
                Ids(set as JsonArray ?? throw new JsonException("Expected a list of keys."));
            // Read in a review of the wiki's guide: the page and revision, and why there is no map. A reason this build
            // doesn't know is no error: a newer file must still load.
            if (objective["review"] is { } reviewed)
            {
                if (reviewed is not JsonObject review || review["page"]?.GetValue<long>() is not > 0 || review["rev"]?.GetValue<long>() is not > 0)
                    throw new JsonException("Invalid story review.");
                _ = review["reason"]?.GetValue<string>();
                Ids(review["by"]);
            }
            if (objective["possibleLocations"] is { } locations)
            {
                if (locations is not JsonArray list)
                    throw new JsonException("Invalid item places.");
                foreach (var location in list)
                {
                    if (location is not JsonObject l || l["map"]?.GetValue<string>() is not { Length: > 0 }
                        || l["positions"] is not JsonArray { Count: > 0 } positions)
                        throw new JsonException("Invalid item place.");
                    foreach (var position in positions)
                    {
                        if (position is not JsonObject p || p["x"] is null || p["y"] is null || p["z"] is null)
                            throw new JsonException("Invalid item position.");
                        foreach (var axis in new[] { "x", "y", "z" })
                            if (!double.IsFinite(p[axis]!.GetValue<double>()))
                                throw new JsonException("Invalid item position.");
                    }
                }
            }
            if (objective["wordHashes"] is JsonArray hashes && hashes.Any(h =>
                h!.GetValue<string>() is not { Length: 8 } hash || hash.Any(c => c is not (>= '0' and <= '9' or >= 'a' and <= 'f'))))
                throw new JsonException("Invalid story objective fingerprint.");
            if (objective["place"] is JsonObject place && (place["map"]?.GetValue<string>() is null || place["zone"]?.GetValue<string>() is null
                || place["center"] is { } center && (center is not JsonArray { Count: 3 } xyz || xyz.Any(c => c is null))))
                throw new JsonException("Invalid place.");
            if (objective["place"] is JsonObject at && at["center"] is JsonArray c3)
                foreach (var c in c3)
                    _ = c!.GetValue<double>();
        }
        return quest;
    }

    private static void Ids(JsonNode? list)
    {
        if (list is null)
            return;
        if (list is not JsonArray array)
            throw new JsonException("Expected an id list.");
        foreach (var item in array)
            if (item?.GetValue<string>() is null)
                throw new JsonException("Invalid fact id.");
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
        else if (kind == "keys")
        {
            // Sets of keys: one of each opens the way.
            foreach (var set in array)
                if (set is not JsonArray { Count: > 0 } any || any.Any(k => k?.GetValue<string>() is null))
                    throw new JsonException("Invalid key set.");
        }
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

    /// <summary>The file's word for a mode, for everything in it that holds for one: it knows PvE and PvP, and Seasonal is
    /// played as PvP (tarkov.dev's quests of the two carry the same facts; 2026-12-25).</summary>
    public static string ModeOf(GameMode mode) => mode == GameMode.Pve ? "pve" : "regular";

    public static Result Apply(IReadOnlyDictionary<string, ApiTask> tasks, string file, GameMode mode)
    {
        Document document;
        try { document = Parse(file); }
        catch (JsonException e) { return new(tasks, [], Problem: LoadProblem.Explain(e)); }
        var result = tasks.ToDictionary(t => t.Key, t => t.Value, StringComparer.Ordinal);
        var done = new List<Done>();
        foreach (var entry in document.Facts)
        {
            if (entry["modes"] is JsonArray modes && !modes.Any(m => m!.GetValue<string>() == ModeOf(mode)))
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
            // An empty prerequisite list is the wiki's silence, never evidence that a quest needs none (the check run's own
            // rule, QuestRunFacts.ConflictingPages): it clears no loaded needs. Applied, it emptied Kappa's quest's needs
            // and with them Kappa's 1.0 set (docs/QUESTVIEW.md §6).
            if (!mark && kind == "unlockedBy" && value is JsonArray { Count: 0 })
            {
                done.Add(new(entry, "skipped"));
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
                "unlockedBy" => task with { TaskRequirements = Requirements(value!.AsArray()) },
                "neededKeys" => task with { NeededKeys = Keys(task, Strings(value)) },
                _ => task with { Objectives = task.Objectives!.Select(o => o.Id != objective ? o : kind switch
                {
                    "count" => o with { Count = value!.GetValue<int>() },
                    "foundInRaid" => o with { FoundInRaid = value!.GetValue<bool>() },
                    "maps" => o with { Maps = Strings(value) },
                    "keys" => o with { RequiredKeys = value!.AsArray().Select(Strings).ToList() },
                    _ => o,
                }).ToList() },
            };
            done.Add(new(entry, "applied", Gives(current), current?.DeepClone()));
        }
        // Added quests, for every mode: dropped once tarkov.dev's tasks carry the id. Their state comes from the logs
        // alone, as any quest's; nothing here sets it.
        foreach (var quest in document.Quests)
        {
            var id = quest["id"]!.GetValue<string>();
            if (tasks.ContainsKey(id))
            {
                done.Add(new(quest, "no longer needed"));
                continue;
            }
            result[id] = Task(quest, quest["wiki"] as JsonObject
                ?? document.Quests.FirstOrDefault(q => q["id"]?.GetValue<string>() == quest["chapter"]?.GetValue<string>())?["wiki"] as JsonObject);
            done.Add(new(quest, "added"));
        }
        var briefs = document.Briefs.ToList();
        foreach (var part in document.WikiParts)
        {
            if (part["modes"] is JsonArray only && !only.Any(m => m!.GetValue<string>() == ModeOf(mode)))
                continue;
            var id = part["id"]!.GetValue<string>();
            var chapter = part["chapter"]!.GetValue<string>();
            if (result.ContainsKey(id) || !result.TryGetValue(chapter, out var head) || head.Story is not { Chapter: null } story)
            {
                done.Add(new(part, "skipped"));
                continue;
            }
            result[id] = Task(part, part["wiki"] as JsonObject);
            result[chapter] = head with { Story = story with { Steps = [.. story.Steps ?? [], id] } };
            briefs.AddRange(QuestWiki.ReadBriefs(part["brief"] is { } brief ? new JsonArray(brief.DeepClone()) : null));
            done.Add(new(part, "added"));
        }
        return new(result, done, document.Run)
        {
            Briefs = briefs, Pictures = document.Pictures,
            StoryEndings = document.StoryEndings.Select(e => StoryEndings.Read(e, ModeOf(mode))).ToList(),
            ItemNames = document.ItemNames.GroupBy(i => i["item"]!.GetValue<string>()).ToDictionary(g => g.Key, g => g.First()["name"]!.GetValue<string>(), StringComparer.Ordinal),
        };
    }

    private static ApiTask Task(JsonObject quest, JsonObject? wiki) => new(
        quest["id"]!.GetValue<string>(), quest["name"]?.GetValue<string>() ?? "", null, quest["trader"]?.GetValue<string>(), null,
        quest["minLevel"]?.GetValue<int>(), quest["kappa"]?.GetValue<bool>() == true, false, WikiLink(wiki), null, null, false,
        Requirements(quest["unlockedBy"] as JsonArray ?? []),
        (quest["objectives"] as JsonArray ?? []).OfType<JsonObject>().Select(Objective).ToList(), null,
        new ApiStory(quest["chapter"]?.GetValue<string>(), quest["steps"] is JsonArray steps ? Strings(steps) : null,
            quest["wiki"]?["licence"]?.GetValue<string>()));

    private static string? WikiLink(JsonObject? wiki) => wiki?["page"]?.GetValue<long>() is { } page
        ? "https://escapefromtarkov.fandom.com/?curid=" + page.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + (wiki["anchor"]?.GetValue<string>() is { Length: > 0 } anchor ? "#" + Uri.EscapeDataString(anchor.Replace(' ', '_')) : "")
        : null;

    private static List<ApiTaskRequirement> Requirements(JsonArray pairs) => pairs.GroupBy(p => p![0]!.GetValue<string>())
        .Select(g => new ApiTaskRequirement(g.Key, g.SelectMany(p => States(p![1]!.GetValue<string>())).Distinct().ToList())).ToList();

    // A place from the game's files becomes the objective's zone, at its center; a place without one has no zone.
    private static ApiObjective Objective(JsonObject o)
    {
        var place = o["place"] as JsonObject;
        var zones = place?["center"] is JsonArray c
            ? new List<ApiZone> { new(place["zone"]!.GetValue<string>(), null, place["map"]!.GetValue<string>(),
                new ApiPosition(c[0]!.GetValue<double>(), c[1]!.GetValue<double>(), c[2]!.GetValue<double>()), null, null, null) }
            : null;
        return new ApiObjective(o["id"]!.GetValue<string>(), o["type"]!.GetValue<string>(), null, o["optional"]?.GetValue<bool>() == true,
            o["maps"] is JsonArray maps ? Strings(maps) : null, zones,
            (o["possibleLocations"] as JsonArray)?.OfType<JsonObject>().Select(l => new ApiPossibleLocation(l["map"]!.GetValue<string>(),
                l["positions"]!.AsArray().OfType<JsonObject>().Select(p => new ApiPosition(p["x"]!.GetValue<double>(), p["y"]!.GetValue<double>(), p["z"]!.GetValue<double>())).ToList())).ToList(),
            o["count"]?.GetValue<int>(), null,
            o["items"] is JsonArray items ? Strings(items) : null, null, null,
            (o["keys"] as JsonArray)?.OfType<JsonArray>().Select(set => Strings(set)).ToList(), o["foundInRaid"]?.GetValue<bool>() == true,
            Condition: o["kind"]?.GetValue<string>(),
            ConditionFacts: o["target"] is null && o["value"] is null ? null : new ApiConditionFacts(o["target"]?.GetValue<string>(),
                o["value"]?.GetValue<double>(), o["above"]?.GetValue<bool>() == true, o["states"] is JsonArray states ? Strings(states) : []),
            WordHashes: o["wordHashes"] is JsonArray hashes ? Strings(hashes) : [],
            NoMap: (o["review"] as JsonObject)?["reason"]?.GetValue<string>());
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
            "keys" => new JsonArray([.. (target?.RequiredKeys ?? []).Select(set => (JsonNode)Set(set))]),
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
