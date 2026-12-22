using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Cli.Wiki;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Cli.QuestRun;

/// <summary>A question for a model: one self-contained line of judgements\pending.jsonl. The input hash covers the
/// input (with its candidates), the allowed answers and <see cref="QuestRunJudge.PromptVersion"/>.</summary>
internal sealed record Judgement(string Key, string Type, string InputHash, JsonObject Input, IReadOnlyList<string> Allowed);

/// <summary>A model's answer as judgements\answers.jsonl keeps it: ids and one-word classes, and a one-line reason.</summary>
internal sealed record JudgementAnswer(string Key, string InputHash, JsonNode Answer, string Why, string Model, int Run, string At)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string? Word => Answer is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;
}

/// <summary>A question whose right answer the run settles by code, to check a model before it answers the queue.</summary>
internal sealed record KnownJudgement(Judgement Question, string Answer);

/// <summary>A known answer a person checked, in judgements\known.curated.jsonl: the question's key, the input hash it was
/// checked against, and the right answer. The run never writes this file.</summary>
internal sealed record CuratedKnown(string Key, string InputHash, string Answer);

/// <summary>A curated known answer the run leaves out of the check: its question changed (current is its new input hash)
/// or is no longer asked (current is null).</summary>
internal sealed record StaleKnown(string Key, string InputHash, string Answer, string? Current);

/// <summary>The run's answers by key and input hash, and the questions it asked that no answer covers. Of several
/// answers the last sure one stands, else the last: a sure answer of a stronger model supersedes an unsure one (owner,
/// 2026-12-18; design §3). A person's unsure answer, or a doubt <c>judge reask</c> records, sets aside every answer
/// before it: the question is asked again.</summary>
internal sealed class JudgementBook(IEnumerable<JudgementAnswer> answers)
{
    private readonly Dictionary<(string, string), JudgementAnswer> _answers = answers
        .GroupBy(a => (a.Key, a.InputHash)).ToDictionary(g => g.Key, g => Standing([.. g]));

    private static JudgementAnswer Standing(List<JudgementAnswer> all)
    {
        var counted = all[Math.Max(0, all.FindLastIndex(a => a.Model is QuestRunJudge.Person or QuestRunJudge.ReaskSource && a.Word == "unsure"))..];
        return counted.LastOrDefault(a => a.Word != "unsure") ?? counted[^1];
    }

    public List<Judgement> Pending { get; } = [];

    /// <summary>The questions whose answer is unsure: export --reask asks the next stronger model.</summary>
    public List<Judgement> Unsure { get; } = [];
    public List<KnownJudgement> Known { get; } = [];
    public int Replayed { get; private set; }

    /// <summary>Every question asked this run by its key (the first, where a key repeats): a curated known answer is
    /// checked against it.</summary>
    public Dictionary<string, Judgement> Asked { get; } = new(StringComparer.Ordinal);

    /// <summary>Whether this key and input has an answer.</summary>
    public bool Answers(Judgement question) => AnswerOf(question) is not null;

    private JudgementAnswer? AnswerOf(Judgement question) => _answers.GetValueOrDefault((question.Key, question.InputHash))
        ?? (QuestRunJudge.PreviousPictureHash(question) is { } previous ? _answers.GetValueOrDefault((question.Key, previous)) : null);

    /// <summary>The answer given to this key and input, or null: then the question is pending.</summary>
    public JudgementAnswer? Ask(Judgement question)
    {
        Asked.TryAdd(question.Key, question);
        if (AnswerOf(question) is { } answer)
        {
            Replayed++;
            if (answer.Word == "unsure" && Unsure.All(u => u.Key != question.Key))
                Unsure.Add(question);
            return answer;
        }
        if (Pending.All(p => p.Key != question.Key))
            Pending.Add(question);
        return null;
    }
}

/// <summary>
/// The judgement queue (DESIGN.md §3, "The check run's judgement queue"): questions where code cannot turn the wiki's
/// words into ids. The run writes them; a session outside the run sends them to a model through its own tools and
/// imports the answers, and the next run replays an answer whose key and input hash still match. No model is called
/// from here. Everything lives in the data folder's quest-run\judgements: the questions hold the wiki's text, which
/// stays there.
/// </summary>
internal static class QuestRunJudge
{
    public const int PromptVersion = 2, PicturePromptVersion = 4;

    private static int Version(string type) => type == PictureJudgement ? PicturePromptVersion : PromptVersion;
    public const string NameJudgement = "name", ListJudgement = "list", ObjectiveJudgement = "objective", ZoneJudgement = "zone", MatchJudgement = "match";

    /// <summary>A quest's raid brief, written from its wiki page (<see cref="QuestRunBriefs"/>), and which objective's
    /// place a gallery picture shows (<see cref="QuestRunPictures"/>; docs/QUESTVIEW.md §9, §10).</summary>
    public const string BriefJudgement = "brief", PictureJudgement = "picture";

    public static readonly string[] Types = [NameJudgement, ListJudgement, ObjectiveJudgement, ZoneJudgement, MatchJudgement, BriefJudgement, PictureJudgement,
        PlaceJudgement];

    /// <summary>A place a wiki map's mark suggests (<see cref="QuestRunMaps"/>): answered by models first, each seeing the
    /// mark's crop of the picture beside the candidates (owner, 2026-12-18), as every other type; a person answers as
    /// <see cref="Person"/>, and a person's answer always counts.</summary>
    public const string PlaceJudgement = "place", Person = "person";

    /// <summary>The source of the unsure lines <c>judge reask</c> records: a person doubted the answers but answered
    /// nothing. Such a line always counts, as a person's answer does.</summary>
    public const string ReaskSource = "reask";

    /// <summary>The known questions the run chooses while no curated set exists.</summary>
    public const int KnownCount = 10;

    /// <summary>The share of the known questions, in tenths, a model must answer right to be trusted with the queue: nine
    /// in ten (18 of 20).</summary>
    public const int PassTenths = 9;

    public static bool Passes(int right, int total) => total > 0 && right * 10 >= total * PassTenths;

    /// <summary>The right answers <see cref="Passes"/> needs of this many known questions.</summary>
    public static int Needed(int total) => (total * PassTenths + 9) / 10;

    // The objective types an objective judgement may answer with (design §3's verb table).
    private static readonly string[] ObjectiveTypes = ["giveItem", "findItem", "shoot", "plantItem", "mark", "visit", "extract", "useItem"];

    private static readonly JsonSerializerOptions Json = new(QuestRunReader.Json) { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static string Folder(string root) => Path.Combine(root, "judgements");
    public static string PendingPath(string root) => Path.Combine(Folder(root), "pending.jsonl");
    public static string AnswersPath(string root) => Path.Combine(Folder(root), "answers.jsonl");
    public static string KnownPath(string root) => Path.Combine(Folder(root), "known.jsonl");
    public static string CuratedPath(string root) => Path.Combine(Folder(root), "known.curated.jsonl");
    public static string StalePath(string root) => Path.Combine(Folder(root), "known.stale.jsonl");
    public static string CandidatesPath(string root) => Path.Combine(Folder(root), "known.candidates.jsonl");
    public static string ChecksPath(string root) => Path.Combine(Folder(root), "checks.jsonl");
    public static string ReaskPath(string root) => Path.Combine(Folder(root), "reask.jsonl");
    public static string PromptsFolder(string root) => Path.Combine(Folder(root), "prompts");

    public static Judgement Make(string type, string scope, string target, JsonObject input, IEnumerable<string> candidates)
    {
        List<string> allowed = type == ListJudgement ? ["complete", "partial", "alternatives", "unsure"]
            : candidates.Distinct(StringComparer.Ordinal).Concat(type == ObjectiveJudgement ? ["unsure"] : ["none", "unsure"]).ToList();
        return new Judgement($"{type}|{scope}|{target}", type, InputHash(input, allowed, Version(type)), input, allowed);
    }

    private static string InputHash(JsonObject input, IReadOnlyList<string> allowed, int version) => QuestRunReader.Hash(new JsonObject
    {
        ["input"] = input.DeepClone(), ["allowed"] = new JsonArray([.. allowed.Select(a => (JsonNode)a)]), ["promptVersion"] = version,
    }.ToJsonString());

    // Version 4 adds set answers without changing the meaning of an existing single answer. Reuse version 3 only
    // when its entire input and allowed ids still match; unsure answers still enter the ordinary reask queue.
    internal static string? PreviousPictureHash(Judgement question) => question.Type == PictureJudgement
        ? InputHash(question.Input, question.Allowed, 3) : null;

    /// <summary>The answers the run's manifest names (a snapshot, so a replay with --as-of gives the same facts). A
    /// model's answer counts only while its latest known-answer check of the question's type in the snapshot of
    /// checks.jsonl passed (owner, 2026-12-18); a check line without a type (scored before checks went by type) counts
    /// for none. A person's answer always counts. A manifest without that snapshot (runs before it was taken) replays as
    /// it ran.</summary>
    public static JudgementBook Read(QuestRunManifest manifest)
    {
        string? Snapshot(string key) => manifest.Items.FirstOrDefault(i => i.Source == "judgements" && i.Key == key)?.Path;
        var answers = Snapshot("answers") is { } path && File.Exists(path) ? ReadAnswers(path) : [];
        if (Snapshot("checks") is { } checks)
        {
            var passed = (File.Exists(checks) ? File.ReadLines(checks) : []).Where(l => l.Trim().Length > 0).Select(l => JsonNode.Parse(l)!)
                .Where(c => c["type"] is not null)
                .GroupBy(c => (c["model"]?.GetValue<string>(), c["type"]!.GetValue<string>())).Where(g => g.Last()["passed"]?.GetValue<bool>() == true)
                .Select(g => g.Key).ToHashSet();
            answers = answers.Where(a => a.Model is Person or ReaskSource || passed.Contains((a.Model, TypeOf(a.Key)))).ToList();
        }
        return new(answers);
    }

    /// <summary>A question's type from its key ("type|scope|target").</summary>
    public static string TypeOf(string key) => key.IndexOf('|') is var bar and > 0 ? key[..bar] : key;

    public static List<JudgementAnswer> ReadAnswers(string path) => File.Exists(path)
        ? File.ReadLines(path).Where(l => l.Trim().Length > 0).Select(l => JsonSerializer.Deserialize<JudgementAnswer>(l, Json)!).ToList() : [];

    public static List<Judgement> ReadPending(string path) => File.Exists(path)
        ? File.ReadLines(path).Where(l => l.Trim().Length > 0).Select(l => JsonSerializer.Deserialize<Judgement>(l, Json)!).ToList() : [];

    public static List<KnownJudgement> ReadKnown(string path) => File.Exists(path)
        ? File.ReadLines(path).Where(l => l.Trim().Length > 0).Select(l => JsonSerializer.Deserialize<KnownJudgement>(l, Json)!).ToList() : [];

    public static List<CuratedKnown>? ReadCurated(string path) => File.Exists(path)
        ? File.ReadLines(path).Where(l => l.Trim().Length > 0).Select(l => JsonSerializer.Deserialize<CuratedKnown>(l, Json)!).ToList() : null;

    /// <summary>pending.jsonl, reask.jsonl (the unsure ones) and known.jsonl of this run, each line a whole question,
    /// in key order. known.jsonl holds the curated known answers whose question this run asks with the same input
    /// hash (or an unchanged version-3 picture hash). Pending picture checks are included; other pending questions
    /// are left out and listed in known.stale.jsonl, which the method
    /// returns. Without a curated set the run chooses <see cref="KnownCount"/> of the questions code settles. Every
    /// question code settles, of every type, goes to known.candidates.jsonl, for a person to curate from.</summary>
    public static List<StaleKnown> Write(string root, JudgementBook book)
    {
        Directory.CreateDirectory(Folder(root));
        File.WriteAllLines(PendingPath(root), book.Pending.OrderBy(j => j.Key, StringComparer.Ordinal).Select(j => JsonSerializer.Serialize(j, Json)),
            new UTF8Encoding(false));
        File.WriteAllLines(ReaskPath(root), book.Unsure.OrderBy(j => j.Key, StringComparer.Ordinal).Select(j => JsonSerializer.Serialize(j, Json)),
            new UTF8Encoding(false));
        var curated = ReadCurated(CuratedPath(root));
        var stale = new List<StaleKnown>();
        var known = curated is null ? ChooseKnown(book.Known) : [];
        foreach (var c in curated ?? [])
        {
            var current = book.Asked.GetValueOrDefault(c.Key) ?? book.Known.FirstOrDefault(k => k.Question.Key == c.Key)?.Question;
            // Curated picture checks also test pending questions; the curated answer never settles the queue.
            if (current is not null && (current.InputHash == c.InputHash || PreviousPictureHash(current) == c.InputHash)
                && (current.Type == PictureJudgement || book.Pending.All(p => p.Key != c.Key)))
                known.Add(new KnownJudgement(current, c.Answer));
            else
                stale.Add(new StaleKnown(c.Key, c.InputHash, c.Answer, current?.InputHash));
        }
        File.WriteAllLines(KnownPath(root), known.OrderBy(k => k.Question.Key, StringComparer.Ordinal).Select(k => JsonSerializer.Serialize(k, Json)),
            new UTF8Encoding(false));
        File.WriteAllLines(StalePath(root), stale.Select(k => JsonSerializer.Serialize(k, Json)), new UTF8Encoding(false));
        File.WriteAllLines(CandidatesPath(root), book.Known.DistinctBy(k => k.Question.Key).OrderBy(k => k.Question.Key, StringComparer.Ordinal)
            .Select(k => JsonSerializer.Serialize(k, Json)), new UTF8Encoding(false));
        return stale;
    }

    /// <summary>
    /// The known questions: zones tarkov.dev names and lines code matched, a fixed share of each (two of the lines with
    /// their objective left out of the candidates, so the right answer is none), chosen by the hash of their key so
    /// the set stays the same while the data does.
    /// </summary>
    public static List<KnownJudgement> ChooseKnown(IEnumerable<KnownJudgement> known)
    {
        var all = known.DistinctBy(k => k.Question.Key).OrderBy(k => QuestRunReader.Hash(k.Question.Key), StringComparer.Ordinal).ToList();
        var lines = all.Where(k => k.Question.Type == MatchJudgement && k.Answer != "none").Take(4).ToList();
        var none = all.Where(k => k.Question.Type == MatchJudgement && k.Answer == "none").Take(2).ToList();
        var zones = all.Where(k => k.Question.Type == ZoneJudgement).Take(4).ToList();
        var chosen = lines.Concat(none).Concat(zones).ToList();
        chosen.AddRange(all.Except(chosen).Take(KnownCount - chosen.Count));
        return chosen.OrderBy(k => k.Question.Key, StringComparer.Ordinal).ToList();
    }

    /// <summary>The zone families of the game's files (gamefiles report §3) by the script that holds the zone.</summary>
    public static string Family(long script) => script switch
    {
        530 => "visit", 4563 => "place", 7856 => "flare", 8161 => "kill", _ => script.ToString(CultureInfo.InvariantCulture),
    };

    /// <summary>Whether a zone of these families can be the place of an objective of this type (design §3: a zone
    /// judgement is taken only for one id of a family that fits the objective's type).</summary>
    public static bool Fits(string type, IReadOnlyCollection<long> families) => type switch
    {
        "plantItem" or "mark" => families.Contains(4563),
        "useItem" => families.Contains(7856),
        "shoot" => families.Contains(8161) || families.Contains(530),
        _ => families.Contains(530),
    };

    /// <summary>The zone ids on these maps no tarkov.dev objective names (or that <paramref name="include"/> names), of
    /// a family that fits the type, each with its map, families and size. An id on two of the maps is a candidate on
    /// each, its answer written "id@map".</summary>
    public static List<JsonObject> ZoneCandidates(string type, IReadOnlyCollection<string> maps, IReadOnlyDictionary<string, List<GameZone>> zones,
        IReadOnlySet<string> named, IReadOnlyCollection<string>? include = null, IReadOnlyDictionary<string, string>? mapNames = null)
    {
        var candidates = new List<JsonObject>();
        foreach (var (id, volumes) in zones.OrderBy(z => z.Key, StringComparer.Ordinal))
        {
            var byMap = volumes.Where(v => maps.Contains(v.Map)).GroupBy(v => v.Map).OrderBy(g => g.Key, StringComparer.Ordinal).ToList();
            foreach (var on in byMap)
            {
                if (include?.Contains(id) != true && named.Contains(on.Key + "|" + id))
                    continue;
                var families = on.SelectMany(v => v.Families ?? []).Distinct().Order().ToList();
                if (!Fits(type, families))
                    continue;
                var first = on.First();
                candidates.Add(new JsonObject
                {
                    ["id"] = byMap.Count == 1 ? id : id + "@" + on.Key, ["map"] = on.Key, ["mapName"] = mapNames?.GetValueOrDefault(on.Key),
                    ["family"] = new JsonArray([.. families.Select(f => (JsonNode)Family(f))]),
                    ["size"] = first.Size is { Length: 3 } s ? new JsonArray(Math.Round(s[0], 1), Math.Round(s[1], 1), Math.Round(s[2], 1)) : null,
                    ["volumes"] = on.Count(),
                });
            }
        }
        return candidates;
    }

    /// <summary>The maps a zone judgement looks on: the objective's own, else those where the game's files hold one of
    /// the zone ids SPT gives it.</summary>
    public static List<string> ZoneMaps(IReadOnlyList<string> maps, IReadOnlyList<string> sptZones, IReadOnlyDictionary<string, List<GameZone>> zones) =>
        maps.Count > 0 ? [.. maps]
        : sptZones.SelectMany(z => zones.GetValueOrDefault(z) ?? []).Select(v => v.Map).Distinct().Order(StringComparer.Ordinal).ToList();

    /// <summary>The place a zone answer ("id" or "id@map") gives: its map, its id, and its center when it is one
    /// volume there.</summary>
    public static JsonObject? PlaceOf(string answer, IReadOnlyCollection<string> maps, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        var at = answer.LastIndexOf('@');
        var (zone, map) = at > 0 ? (answer[..at], answer[(at + 1)..]) : (answer, null);
        var on = (zones.GetValueOrDefault(zone) ?? []).Where(v => maps.Contains(v.Map) && (map is null || v.Map == map)).ToList();
        if (on.Count == 0 || on.Select(v => v.Map).Distinct().Count() != 1)
            return null;
        var place = new JsonObject { ["map"] = on[0].Map, ["zone"] = zone };
        if (on.Count == 1)
            place["center"] = new JsonArray(Math.Round(on[0].X, 2), Math.Round(on[0].Y, 2), Math.Round(on[0].Z, 2));
        return place;
    }

    /// <summary>Known zone questions: tarkov.dev objectives with exactly one zone, which the game's files hold on its
    /// map in a family that fits. The objective's own text stands in for a wiki line; an optional objective whose text
    /// names no place (not even its map) is left out. The input names the quest and its trader.</summary>
    public static IEnumerable<KnownJudgement> KnownZones(JsonNode? tasks, IReadOnlyDictionary<string, string> texts, Catalogue cat,
        IReadOnlyDictionary<string, List<GameZone>> zones, IReadOnlySet<string> named)
    {
        foreach (var task in QuestRunFacts.Entries(tasks?["data"]?["tasks"]))
            foreach (var o in (task["objectives"] as JsonArray ?? []).OfType<JsonObject>())
            {
                var ids = (o["zones"] as JsonArray ?? []).OfType<JsonObject>().Select(z => (Id: z["id"]?.GetValue<string>(), Map: z["map"]?.GetValue<string>()))
                    .Where(z => z.Id is not null && z.Map is not null).Distinct().ToList();
                if (ids.Count != 1 || o["id"]?.GetValue<string>() is not { } objective || o["type"]?.GetValue<string>() is not { } type
                    || o["description"]?.GetValue<string>() is not { } description)
                    continue;
                var (zone, map) = (ids[0].Id!, ids[0].Map!);
                var line = JsonTranslator.Text(description, texts);
                if (o["optional"]?.GetValue<bool>() == true && !line.Contains(cat.MapTitles.GetValueOrDefault(map, map), StringComparison.OrdinalIgnoreCase))
                    continue;
                var candidates = ZoneCandidates(type, [map], zones, named, [zone], cat.MapTitles);
                if (candidates.Count < 3 || candidates.All(c => c["id"]!.GetValue<string>() != zone))
                    continue;
                var items = (o["items"] as JsonArray ?? []).Concat(o["item"] is { } item ? [item] : []).OfType<JsonNode>()
                    .Select(i => i is JsonValue v ? v.GetValue<string>() : i["id"]?.GetValue<string>()).OfType<string>().Distinct().ToList();
                var input = new JsonObject
                {
                    ["quest"] = JsonTranslator.Text(task["name"]?.GetValue<string>() ?? task["id"]?.GetValue<string>() ?? "", texts),
                    ["trader"] = task["trader"]?.GetValue<string>() is { } trader ? cat.TraderNames.GetValueOrDefault(trader, trader) : null,
                    ["objective"] = new JsonObject
                    {
                        ["id"] = objective, ["type"] = type,
                        ["items"] = new JsonArray([.. items.Select(i => (JsonNode)Named(i, cat.ItemName(i)))]),
                        ["maps"] = new JsonArray(Named(map, cat.MapTitles.GetValueOrDefault(map, map))),
                    },
                    ["line"] = line,
                    ["candidates"] = new JsonArray([.. candidates]),
                };
                var question = Make(ZoneJudgement, task["id"]?.GetValue<string>() ?? "", objective, input, candidates.Select(c => c["id"]!.GetValue<string>()));
                yield return new KnownJudgement(question, zone);
            }
    }

    public static JsonObject Named(string id, string name) => new() { ["id"] = id, ["name"] = name };

    /// <summary>
    /// The candidates of a match question that one line may match together: objectives in different parts of the chapter
    /// alike in type, count, items, maps and zones (with an item or a zone), none of whose parts follows another's along
    /// the candidates' unlock chain (a chapter's endings). A member that follows or precedes another drops out. Read
    /// from the question's own input, so its hash covers them.
    /// </summary>
    public static List<List<string>> Alternatives(Judgement question)
    {
        if (question.Type != MatchJudgement || question.Input["candidates"] is not JsonArray candidates)
            return [];
        static string Ids(JsonNode? list) => string.Join(",", (list as JsonArray ?? []).Select(x => x is JsonValue v ? v.GetValue<string>() : x?["id"]?.GetValue<string>()));
        var all = candidates.OfType<JsonObject>().Where(c => c["part"] is not null).Select(c => (Id: c["id"]!.GetValue<string>(),
            Part: c["part"]!.GetValue<int>(), After: (c["after"] as JsonArray ?? []).Select(a => a!["part"]!.GetValue<int>()).ToList(),
            Alike: $"{c["type"]}|{c["count"]}|{Ids(c["items"])}|{Ids(c["maps"])}|{Ids(c["zones"])}", Some: c["items"] is not null || c["zones"] is not null)).ToList();
        var after = all.GroupBy(c => c.Part).ToDictionary(g => g.Key, g => g.SelectMany(c => c.After).ToHashSet());
        bool Follows(int part, int earlier)
        {
            var seen = new HashSet<int>();
            var next = new Stack<int>([part]);
            while (next.TryPop(out var p))
                foreach (var a in after.GetValueOrDefault(p) ?? [])
                {
                    if (a == earlier)
                        return true;
                    if (seen.Add(a))
                        next.Push(a);
                }
            return false;
        }
        var groups = new List<List<string>>();
        foreach (var alike in all.Where(c => c.Some).GroupBy(c => c.Alike))
        {
            var members = alike.ToList();
            var kept = members.Where(c => members.All(o => o.Id == c.Id || o.Part != c.Part && !Follows(c.Part, o.Part) && !Follows(o.Part, c.Part)))
                .Select(c => c.Id).ToList();
            if (kept.Count >= 2)
                groups.Add(kept);
        }
        // A member left out joins the one group alike but in items, whose items its own contain or are contained in, of
        // whose parts none is its own or follows or precedes it: an ending's find that lists one item more.
        var byId = all.ToDictionary(c => c.Id, StringComparer.Ordinal);
        string Kind(string alike) => string.Join("|", alike.Split('|').Where((_, i) => i != 2));
        HashSet<string> ItemsOf(string alike) => alike.Split('|')[2].Split(',', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        foreach (var c in all.Where(c => c.Some && !groups.Any(g => g.Contains(c.Id))).ToList())
        {
            var items = ItemsOf(c.Alike);
            var fits = groups.Where(g => byId[g[0]] is var first && Kind(first.Alike) == Kind(c.Alike) && items.Count > 0
                && (items.IsSubsetOf(ItemsOf(first.Alike)) || items.IsSupersetOf(ItemsOf(first.Alike)))
                && g.All(m => byId[m].Part != c.Part && !Follows(c.Part, byId[m].Part) && !Follows(byId[m].Part, c.Part))).ToList();
            if (fits is [var only])
                only.Add(c.Id);
        }
        return groups;
    }

    /// <summary>The ids of a set answer, or null when it is not an array of distinct ids.</summary>
    public static List<string>? SetIds(JsonNode? answer) =>
        answer is JsonArray set && set.All(x => x is JsonValue v && v.TryGetValue<string>(out _))
        && set.Select(x => x!.GetValue<string>()).ToList() is var ids && ids.Distinct(StringComparer.Ordinal).Count() == ids.Count ? ids : null;

    internal static string Instruction(string type) => type switch
    {
        MatchJudgement => "Which objective does the wiki line describe? The candidates are the objectives of the chapter that the run could not match "
            + "by code; each gives its step, the step's part number in the chapter, its trader and the parts that unlock it (after), its order "
            + "among the step's objectives, and its type, count, items, maps and zone ids. The line gives its position among the page's "
            + "objective lines and the page's sub-heading above it (section), where the page splits the chapter into branches. Answer the "
            + "candidate's id, none if no candidate is what the line describes (a note, a hint, a line about something else), or unsure if you "
            + "cannot tell. Where a question lists alternatives (alike objectives of parts that do not follow each other, such as a chapter's "
            + "endings), a line that stands for each of them is answered with a JSON array of their ids, all from one group.",
        ZoneJudgement => "Which game zone is the place of this objective? The input names its quest and trader, and the line tells where it "
            + "happens; the candidates are zones of the "
            + "game's files on the objective's map, each with its family (visit, place, flare, kill) and size in metres. Answer one "
            + "candidate's id, none if no candidate fits, or unsure if you cannot tell.",
        NameJudgement => "Which quest, item or map does the wiki link mean? Answer one candidate's id, none, or unsure.",
        BriefJudgement => "Write the quest's raid brief for a player about to go into the raid: one to three short lines, at most 160 characters "
            + "each, on where exactly to go, what to bring and the catch, taken only from the wiki page's sections in the input. Write each line "
            + "in your own words, give the heading of the section it came from, and use only numbers and names that section, the quest's name, "
            + "its objectives or its keys and items hold. The input's keys and items, where it has them, are what the quest requires "
            + "(tarkov.dev's keys, the page's item table): a line on what to bring names them. Where the page tells of several places (one of these locations, a list of spawns), "
            + "write a line for each, or for the places of one map, beginning with the map's name (\"Reserve: …\"), up to fourteen. Answer a JSON object "
            + "{\"lines\":[{\"text\":\"…\",\"section\":\"<a section's heading>\"}]}, none if the page gives nothing a player needs beyond "
            + "the objectives, or unsure if you cannot tell.",
        PictureJudgement => "Which objectives does the wiki picture belong to? The input gives the quest, the page's heading above the "
            + "picture (section), the file's name and caption; the candidates are ALL the quest's or story part's objectives, each with "
            + "its type, matched wiki line as text where known, and maps (possibly empty). A picture belongs to the objective its "
            + "section heading or caption names or whose place, item or route it shows. A map picture belongs to the objective whose "
            + "place it marks. Answer one candidate's id, or a JSON array of two or more distinct candidate ids when it serves each "
            + "objective (for example the same equipment for both locating and repairing it). Use none when it belongs to no objective "
            + "(for example a reward or unrelated person), or unsure when the evidence does not distinguish which candidates it serves. "
            + "A set means it belongs to every named objective, not uncertainty between them. A general example belongs only where the "
            + "heading or caption ties it to those objectives.",
        PlaceJudgement => "Which place does the red mark on the wiki's quest map show? Look at the picture file the question names (picture): "
            + "a crop of the wiki's map around the mark, the mark at its centre. The input gives the quest (or the story chapter and its "
            + "objective), the map, the mark's game position and, where they lie, the height band and floor of the drawn plan; the candidates "
            + "are the quest's own places near the mark, zones of the game's files or quest items, each with its distance from the mark in "
            + "metres, and its objectives there that name neither, each with its text and its order among the quest's objectives. Answer the "
            + "candidate's id the mark stands for, none if it stands for no candidate, or unsure if you cannot tell. Where the input lists "
            + "inside (the candidates whose places lie within the mark's drawn box or ring), a mark drawn around several of them, such as a "
            + "box framing a building, is answered with a JSON array of their ids, two or more from inside.",
        ListJudgement => "Is the wiki's list meant complete? Answer complete, partial, alternatives (one of them is needed) or unsure.",
        _ => "What does the objective line ask? Answer an object with type (one of " + string.Join(", ", ObjectiveTypes)
            + "), count, items and maps (ids from the input), or unsure.",
    };

    /// <summary>
    /// Batch prompt files for the questions not yet answered: about <paramref name="batch"/> questions a file, those
    /// sharing a candidate list together, with the list once. Also the known questions, as known.txt, unmarked. The
    /// folder is replaced, and export.json keeps each exported key's input hash for the import. With
    /// <paramref name="reask"/> the questions answered unsure are asked again, for the next stronger model.
    /// </summary>
    public static (List<string> Files, long Bytes) Export(string root, int batch, string? type, bool reask = false)
    {
        var pending = ReadPending(PendingPath(root)).Concat(reask ? ReadPending(ReaskPath(root)) : []).DistinctBy(j => j.Key)
            .Where(j => type is null || j.Type == type).ToList();
        var folder = PromptsFolder(root);
        if (Directory.Exists(folder))
            Directory.Delete(folder, true);
        Directory.CreateDirectory(folder);
        var groups = pending.GroupBy(j => (j.Type, Candidates: j.Input["candidates"]?.ToJsonString() ?? ""))
            .OrderBy(g => g.Key.Type, StringComparer.Ordinal).ThenBy(g => g.Select(j => j.Key).Order(StringComparer.Ordinal).First(), StringComparer.Ordinal).ToList();
        // A candidate list shared by a quarter batch or more is shown once; smaller groups of a type share a batch,
        // each question with its own list.
        var batches = new List<List<Judgement>>();
        foreach (var group in groups.Where(g => g.Count() * 4 >= batch))
            batches.AddRange(group.OrderBy(j => j.Key, StringComparer.Ordinal).Chunk(batch).Select(c => c.ToList()));
        foreach (var small in groups.Where(g => g.Count() * 4 < batch).GroupBy(g => g.Key.Type))
            batches.AddRange(small.SelectMany(g => g).OrderBy(j => j.Key, StringComparer.Ordinal).Chunk(batch).Select(c => c.ToList()));
        var files = new List<string>();
        for (var i = 0; i < batches.Count; i++)
        {
            var path = Path.Combine(folder, $"batch-{i + 1:000}.txt");
            File.WriteAllText(path, Prompt(root, $"batch {i + 1} of {batches.Count}", batches[i]), new UTF8Encoding(false));
            files.Add(path);
        }
        var known = ReadKnown(KnownPath(root));
        if (known.Count > 0)
        {
            var path = Path.Combine(folder, "known.txt");
            // One file a type, so each shares its instruction; the questions as any batch shows them.
            var text = new StringBuilder();
            foreach (var group in known.GroupBy(k => k.Question.Type).OrderBy(g => g.Key, StringComparer.Ordinal))
                text.Append(Prompt(root, "check", group.Select(k => k.Question).ToList()));
            File.WriteAllText(path, text.ToString(), new UTF8Encoding(false));
            files.Add(path);
        }
        File.WriteAllText(Path.Combine(folder, "export.json"), new JsonObject
        {
            ["promptVersion"] = PromptVersion,
            ["keys"] = new JsonObject(pending.OrderBy(j => j.Key, StringComparer.Ordinal).Select(j => KeyValuePair.Create(j.Key, (JsonNode?)j.InputHash))),
        }.ToJsonString(Json), new UTF8Encoding(false));
        return (files, files.Sum(f => new FileInfo(f).Length));
    }

    private static string Prompt(string root, string title, IReadOnlyList<Judgement> questions)
    {
        var text = new StringBuilder();
        var type = questions[0].Type;
        text.Append("# Shturmap quest check: ").Append(type).Append(" questions, ").Append(title)
            .Append(" (prompt version ").Append(Version(type)).Append(")\n\n")
            .Append(Instruction(type)).Append("\n\n")
            .Append("Answer each question with one JSON line and nothing else, in this form:\n")
            .Append("{\"key\":\"<the question's key>\",\"answer\":\"<one allowed answer>\",\"why\":\"<one line: your reason, in your own words>\"}\n")
            .Append("Give every question one line, use only the allowed answers, and copy each key exactly.\n\n");
        var shared = questions.Select(q => q.Input["candidates"]?.ToJsonString()).Distinct().Count() == 1 && questions[0].Input["candidates"] is JsonArray;
        if (shared)
        {
            text.Append("## Candidates (for every question below)\n\n");
            foreach (var c in (JsonArray)questions[0].Input["candidates"]!)
                text.Append(c!.ToJsonString(Json)).Append('\n');
            text.Append('\n');
        }
        text.Append("## Questions\n\n");
        foreach (var q in questions)
        {
            var input = (JsonObject)q.Input.DeepClone();
            if (shared)
                input.Remove("candidates");
            var allowed = shared ? "the id of one candidate above, " + string.Join(", ", q.Allowed.Where(a => a is "none" or "unsure"))
                : string.Join(", ", q.Allowed);
            var line = new JsonObject { ["key"] = q.Key, ["input"] = input, ["allowed"] = allowed };
            // A place question's crop, by its full path in the data folder, for a model that reads pictures.
            if (q.Type == PlaceJudgement && (q.Input["crop"] ?? q.Input["mark"]?["crop"])?.GetValue<string>() is { } crop)
                line["picture"] = Path.GetFullPath(Path.Combine(root, crop));
            if (q.Type == PictureJudgement)
                line["allowed"] = allowed + ", or a JSON array of two or more distinct candidate ids";
            if (Alternatives(q) is { Count: > 0 } groups)
            {
                line["allowed"] = allowed + ", or a JSON array of the ids of one alternatives group";
                line["alternatives"] = new JsonArray([.. groups.Select(g => (JsonNode)new JsonArray([.. g.Select(id => (JsonNode)id)]))]);
            }
            text.Append(line.ToJsonString(Json)).Append('\n');
        }
        text.Append('\n');
        return text.ToString();
    }

    private sealed record ModelLine(int Number, string Key, JsonNode Answer, string Why);

    private static List<ModelLine> ReadModelLines(string file)
    {
        var lines = new List<ModelLine>();
        var problems = new List<string>();
        var number = 0;
        foreach (var raw in File.ReadLines(file))
        {
            number++;
            if (raw.Trim().Length == 0)
                continue;
            JsonObject? o = null;
            try
            {
                o = JsonNode.Parse(raw) as JsonObject;
            }
            catch (JsonException)
            {
            }
            if (o?["key"] is not JsonValue key || !key.TryGetValue<string>(out var k) || o["answer"] is not { } answer
                || o["why"] is not JsonValue why || !why.TryGetValue<string>(out var reason))
            {
                problems.Add($"line {number}: not a JSON object with key, answer and why");
                continue;
            }
            if (reason.Trim().Length == 0 || reason.Contains('\n') || reason.Length > 300)
            {
                problems.Add($"line {number}: why must be one line of at most 300 characters");
                continue;
            }
            lines.Add(new ModelLine(number, k, answer.DeepClone(), reason.Trim()));
        }
        if (problems.Count > 0)
            throw new ArgumentException("Rejected, nothing imported: " + string.Join("; ", problems));
        if (lines.Count == 0)
            throw new ArgumentException("Rejected, nothing imported: the file holds no answers.");
        return lines;
    }

    /// <summary>
    /// Appends a model's answers to answers.jsonl after checking every line: its key is a pending or unsure question's,
    /// its answer one the question allows, and its question unchanged since the export (and since the line's own input
    /// hash, where it gives one). Any invalid line rejects the whole file.
    /// </summary>
    public static int Import(string root, string file, string model, DateTimeOffset? at = null)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Name the model with --model.");
        var pending = ReadPending(PendingPath(root)).Concat(ReadPending(ReaskPath(root))).DistinctBy(j => j.Key)
            .ToDictionary(j => j.Key, StringComparer.Ordinal);
        var exportPath = Path.Combine(PromptsFolder(root), "export.json");
        var exported = File.Exists(exportPath) ? JsonNode.Parse(File.ReadAllText(exportPath))?["keys"] as JsonObject : null;
        var lines = ReadModelLines(file);
        var problems = new List<string>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in lines)
        {
            if (!seen.Add(line.Key))
                problems.Add($"line {line.Number}: {line.Key} answered twice");
            else if (!pending.TryGetValue(line.Key, out var question))
                problems.Add($"line {line.Number}: {line.Key} is no pending question");
            else if (exported?[line.Key] is { } hash && hash.GetValue<string>() != question.InputHash)
                problems.Add($"line {line.Number}: {line.Key} changed since the export; export again");
            else if (Problem(question, line.Answer) is { } problem)
                problems.Add($"line {line.Number}: {line.Key}: {problem}");
        }
        if (problems.Count > 0)
            throw new ArgumentException("Rejected, nothing imported: " + string.Join("; ", problems));
        var run = LatestRun(root);
        var when = (at ?? DateTimeOffset.UtcNow).ToString("O", CultureInfo.InvariantCulture);
        Directory.CreateDirectory(Folder(root));
        File.AppendAllLines(AnswersPath(root), lines.Select(l => JsonSerializer.Serialize(
            new JudgementAnswer(l.Key, pending[l.Key].InputHash, l.Answer, l.Why, model, run, when), Json)), new UTF8Encoding(false));
        return lines.Count;
    }

    // Why an answer is not one the question allows, or null.
    private static string? Problem(Judgement question, JsonNode answer)
    {
        if (answer is JsonValue v && v.TryGetValue<string>(out var word))
            return question.Allowed.Contains(word) ? null : $"answer {word} is not allowed";
        if (question.Type == BriefJudgement)
            return QuestRunBriefs.Problem(question.Input, answer);
        if (question.Type == PictureJudgement && answer is JsonArray)
            return SetIds(answer) is { Count: >= 2 } pictures && question.Input["candidates"] is JsonArray candidates
                && pictures.All(id => question.Allowed.Contains(id) && candidates.Any(c => c?["id"]?.GetValue<string>() == id)) ? null
                : "a set answer needs two or more distinct picture candidate ids";
        if (question.Type == MatchJudgement && answer is JsonArray)
            return SetIds(answer) is { Count: >= 2 } set && Alternatives(question).Any(g => set.All(g.Contains)) ? null
                : "a set answer needs two or more ids of one alternatives group";
        if (question.Type == PlaceJudgement && answer is JsonArray)
            return SetIds(answer) is { Count: >= 2 } places && question.Input["inside"] is JsonArray inside
                && places.All(id => inside.Any(i => i?.GetValue<string>() == id)) ? null
                : "a set answer needs two or more ids that lie inside the mark's drawn outline (inside)";
        if (question.Type != ObjectiveJudgement || answer is not JsonObject fields)
            return "the answer must be one allowed word or id";
        if (fields["type"]?.GetValue<string>() is not { } t || !ObjectiveTypes.Contains(t))
            return "an objective answer needs a type of " + string.Join(", ", ObjectiveTypes);
        if (fields["count"] is { } count && !(count is JsonValue c && c.TryGetValue<int>(out var n) && n >= 0))
            return "count must be a whole number";
        var ids = (question.Input["items"] as JsonArray ?? []).Concat(question.Input["maps"] as JsonArray ?? [])
            .Select(x => x?["id"]?.GetValue<string>()).OfType<string>().ToHashSet(StringComparer.Ordinal);
        foreach (var field in new[] { "items", "maps" })
            if (fields[field] is { } list && (list is not JsonArray a || a.Any(x => x is not JsonValue s || !s.TryGetValue<string>(out var id) || !ids.Contains(id))))
                return field + " must be ids from the input";
        return null;
    }

    /// <summary>A model's answers to known.txt scored against the known answers, each type on its own (owner,
    /// 2026-12-18): a model's answers to a type count only where it passed that type's check. One line a type the file
    /// answers known questions of is kept in checks.jsonl; a type it answers none of is not scored, so a check of one
    /// type leaves the model's other checks as they were.</summary>
    public static List<(string Type, int Right, int Total, List<string> Wrong)> Check(string root, string file, string model, DateTimeOffset? at = null)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Name the model with --model.");
        var known = ReadKnown(KnownPath(root));
        if (known.Count == 0)
            throw new InvalidOperationException("No known questions: run quest-run first.");
        var given = ReadModelLines(file).GroupBy(l => l.Key).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
        var scores = new List<(string, int, int, List<string>)>();
        var when = (at ?? DateTimeOffset.UtcNow).ToString("O", CultureInfo.InvariantCulture);
        var run = LatestRun(root);
        foreach (var type in known.GroupBy(k => k.Question.Type).Where(g => g.Any(k => given.ContainsKey(k.Question.Key)))
            .OrderBy(g => g.Key, StringComparer.Ordinal))
        {
            var wrong = new List<string>();
            foreach (var k in type)
            {
                var answer = given.GetValueOrDefault(k.Question.Key)?.Answer;
                var word = answer is JsonValue v && v.TryGetValue<string>(out var s) ? s : answer?.ToJsonString();
                if (word != k.Answer)
                    wrong.Add($"{k.Question.Key}: {word ?? "no answer"}, right {k.Answer}");
            }
            scores.Add((type.Key, type.Count() - wrong.Count, type.Count(), wrong));
        }
        if (scores.Count == 0)
            throw new ArgumentException("Rejected, nothing scored: the file answers no known question.");
        Directory.CreateDirectory(Folder(root));
        File.AppendAllLines(ChecksPath(root), scores.Select(c => new JsonObject
        {
            ["model"] = model, ["type"] = c.Item1, ["run"] = run, ["right"] = c.Item2, ["total"] = c.Item3, ["passed"] = Passes(c.Item2, c.Item3), ["at"] = when,
        }.ToJsonString(Json)), new UTF8Encoding(false));
        return scores;
    }

    /// <summary>A person's review found a model's answers of a type wrong too often: a failed check line for that model
    /// and type, so none of its answers of the type count and their questions go to the next model (DESIGN.md §3). A
    /// later check of the model on the type that passes counts them again.</summary>
    public static void Supersede(string root, string model, string type, DateTimeOffset? at = null)
    {
        if (string.IsNullOrWhiteSpace(model))
            throw new ArgumentException("Name the model with --model.");
        if (!Types.Contains(type))
            throw new ArgumentException("--type is one of " + string.Join(", ", Types) + ".");
        Directory.CreateDirectory(Folder(root));
        File.AppendAllLines(ChecksPath(root), [new JsonObject
        {
            ["model"] = model, ["type"] = type, ["run"] = LatestRun(root), ["passed"] = false, ["superseded"] = true,
            ["at"] = (at ?? DateTimeOffset.UtcNow).ToString("O", CultureInfo.InvariantCulture),
        }.ToJsonString(Json)], new UTF8Encoding(false));
    }

    /// <summary>A person doubts the sure answers of these keys: an unsure line of <see cref="ReaskSource"/> for each input the key has
    /// answers for, so the next run asks the question again (export --reask) and the next sure answer of a model that
    /// passed its check stands. Returns the lines written.</summary>
    public static int Reask(string root, IReadOnlyList<string> keys, string? why = null, DateTimeOffset? at = null)
    {
        if (keys.Count == 0)
            throw new ArgumentException("Name the keys to ask again.");
        var reason = (why ?? "a person doubts the answer").Trim();
        if (reason.Length == 0 || reason.Contains('\n') || reason.Length > 300)
            throw new ArgumentException("--why must be one line of at most 300 characters.");
        var answers = ReadAnswers(AnswersPath(root));
        if (keys.FirstOrDefault(k => answers.All(a => a.Key != k)) is { } unknown)
            throw new ArgumentException($"Rejected, nothing written: {unknown} has no answer.");
        var run = LatestRun(root);
        var when = (at ?? DateTimeOffset.UtcNow).ToString("O", CultureInfo.InvariantCulture);
        var lines = keys.Distinct(StringComparer.Ordinal).SelectMany(k => answers.Where(a => a.Key == k).Select(a => a.InputHash).Distinct(StringComparer.Ordinal)
            .Select(h => new JudgementAnswer(k, h, JsonValue.Create("unsure"), reason, ReaskSource, run, when))).ToList();
        File.AppendAllLines(AnswersPath(root), lines.Select(l => JsonSerializer.Serialize(l, Json)), new UTF8Encoding(false));
        return lines.Count;
    }

    private static int LatestRun(string root)
    {
        var runs = Path.Combine(root, "runs");
        return Directory.Exists(runs) ? Directory.GetDirectories(runs).Select(Path.GetFileName)
            .Select(n => int.TryParse(n, out var v) ? v : 0).DefaultIfEmpty().Max() : 0;
    }
}
