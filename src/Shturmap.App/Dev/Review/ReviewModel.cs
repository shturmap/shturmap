#if DEVTOOLS
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shturmap.App.Dev.Review;

/// <summary>
/// Where the review window reads the wiki-check's runs and keeps its answers (docs/DESIGN.md §8, "Developer aids", *The
/// review window*): the data folder's wiki-check folder (a folder per trader, each with claims.jsonl, and answers.jsonl
/// beside them) and the shared cache's wiki folder (page sources by revision, the pictures' sidecars in images\, the site's
/// licence). The browser view's own data (cookies, cache) goes to the data folder's wiki-check\browser.
/// </summary>
internal sealed record ReviewPlace(string RunsFolder, string WikiCache, bool Demo = false, string? Browser = null)
{
    public const string RunsName = "wiki-check";

    public static ReviewPlace For(string dataRoot, string cacheRoot) => new(Path.Combine(dataRoot, RunsName), Path.Combine(cacheRoot, "wiki"));

    public string Images => Path.Combine(WikiCache, "images");

    public string AnswersFile => Path.Combine(RunsFolder, "answers.jsonl");

    public string FactsFile => Path.Combine(Path.GetDirectoryName(RunsFolder)!, "quest-run", "facts.jsonl");

    public string PageFile(long pageId, long revId) => Path.Combine(WikiCache, $"{pageId}-{revId}.json");

    public string SiteInfoFile => Path.Combine(WikiCache, "siteinfo.json");

    /// <summary>The browser view's user data folder: in the data folder, never the repository.</summary>
    public string BrowserFolder => Browser ?? Path.Combine(RunsFolder, "browser");

    /// <summary>The made-up run's quest records with their places (<c>review demo</c>), by id; null for real runs, whose
    /// records are tarkov.dev's.</summary>
    public IReadOnlyDictionary<string, Shturmap.Data.TarkovDev.ApiTask>? Tasks { get; init; }
}

/// <summary>Which of a quest's facts a claim is: the quest, the kind of fact, and its place among the quest's claims of
/// that kind (a quest hands over several items: "hand-over item" 0, 1, …), in the order the run wrote them; for a place
/// answer the place's key among the quest's places instead (ReviewPlaces).</summary>
internal readonly record struct FactKey(string QuestId, string FactKind, int Index, string? Place = null);

/// <summary>One claim of a wiki-check run (a line of claims.jsonl), as the review window reads it.</summary>
internal sealed record ReviewClaim(
    string QuestId, string QuestName, string Trader, string FactKind, int Index, string TarkovDevValue, string WikiValue, string Verdict,
    string SettledBy, string WikiTitle, long WikiPageId, long WikiRevId, string? WikiRevTimestamp, JsonNode? TarkovDevFile, string Fingerprint,
    IReadOnlyList<string> Notes, string? Proposal)
{
    public const string OpenRule = "open";

    public bool Open => SettledBy == OpenRule || OpenReasons.Count > 0 || HasOwner;

    public string Rule { get; init; } = "";
    public string Result { get; init; } = "";
    public int? ChangedInRun { get; init; }
    public IReadOnlyList<ReviewOpenReason> OpenReasons { get; init; } = [];
    public bool HasOwner { get; init; }
    public bool OwnerChanged { get; init; }
    public string? Target { get; init; }

    /// <summary>For a quest only the wiki has: since when the wiki-check has seen it missing from tarkov.dev (the first run
    /// that found it, carried from run to run); null in other runs and in runs before it was kept.</summary>
    public string? MissingSince { get; init; }

    public FactKey Key => new(QuestId, FactKind, Index);

    /// <summary>The claims that are decided alike: the same kind of fact with the same pair of values.</summary>
    public string GroupKey => $"{FactKind}\u001f{TarkovDevValue}\u001f{WikiValue}";

    /// <summary>Prefer quest-run's current facts; keep wiki-check's answers and the pre-first-run fallback.</summary>
    public static List<ReviewClaim> Read(ReviewPlace place)
    {
        if (!File.Exists(place.FactsFile))
            return ReadRuns(place.RunsFolder);
        var pages = new Dictionary<(long, long), JsonNode?>();
        var claims = new List<ReviewClaim>();
        foreach (var line in File.ReadLines(place.FactsFile).Where(l => !string.IsNullOrWhiteSpace(l)))
        {
            if (ParseFact(line) is not { } claim)
                continue;
            var key = (claim.WikiPageId, claim.WikiRevId);
            if (!pages.TryGetValue(key, out var page))
            {
                var file = place.PageFile(key.WikiPageId, key.WikiRevId);
                page = File.Exists(file) ? JsonNode.Parse(File.ReadAllText(file)) : null;
                pages[key] = page;
            }
            claims.Add(claim with
            {
                WikiTitle = page?["Title"]?.GetValue<string>() ?? claim.WikiTitle,
                WikiRevTimestamp = page?["Timestamp"]?.GetValue<string>(),
            });
        }
        return claims;
    }

    /// <summary>A quest-run fact in the card's existing vocabulary. Keep factIndex for the unchanged answers format.</summary>
    public static ReviewClaim? ParseFact(string line)
    {
        if (JsonNode.Parse(line) is not JsonObject o || o["quest"] is null || o["kind"] is null)
            return null;
        string S(string name) => o[name]?.GetValue<string>() ?? "";
        var values = o["values"];
        var td = values?["tarkovDev"];
        var wiki = values?["wiki"];
        var history = values?["history"];
        var owner = values?["owner"];
        var rule = S("rule");
        var relation = S("relation");
        var reasons = new List<ReviewOpenReason>();
        if (history?["tarkovDevOut"]?.GetValue<bool>() == true && history?["wikiOut"]?.GetValue<bool>() == true)
            reasons.Add(ReviewOpenReason.HistoryBoth);
        if (o["pagesContradict"]?.GetValue<bool>() == true)
            reasons.Add(ReviewOpenReason.PagesContradict);
        if (o["differ"]?.GetValue<bool>() == true && S("correction") == "mark only")
            reasons.Add(ReviewOpenReason.MarkOnly);
        var notes = new[] { o["notes"], td?["notes"], wiki?["notes"], history?["basis"] }
            .OfType<JsonArray>().SelectMany(a => a).Select(n => n?.GetValue<string>()).OfType<string>().Distinct().ToList();
        var file = td?["from"]?.DeepClone();
        if (file is JsonObject from)
            from["name"] = from["file"]?.DeepClone();
        var result = o["result"];
        var resultValue = result?["value"];
        var resultText = new[] { td, wiki, values?["game"] }.FirstOrDefault(s => s is not null && JsonNode.DeepEquals(s["value"], resultValue));
        return new ReviewClaim(S("quest"), S("questName"), S("trader"), S("kind"), o["factIndex"]?.GetValue<int>() ?? 0,
            SourceText(td), SourceText(wiki), relation switch
            {
                "only the wiki" => ReviewFocus.TarkovDevSilent,
                "only tarkov.dev" => ReviewFocus.WikiSilent,
                _ => relation,
            }, rule == "R5 open" ? OpenRule : result?["by"]?.GetValue<string>() ?? rule,
            S("questName"), wiki?["from"]?["page"]?.GetValue<long>() ?? 0, wiki?["from"]?["rev"]?.GetValue<long>() ?? 0, null,
            file, td?["from"]?["fingerprint"]?.GetValue<string>() ?? "", notes,
            S("correction") == "set" ? resultText is null ? ValueText(resultValue) : SourceText(resultText) : null)
        {
            Rule = rule,
            Result = $"{(resultText is null ? ValueText(resultValue) : SourceText(resultText))} ({result?["by"]?.GetValue<string>() ?? ""})",
            ChangedInRun = o["run"]?.GetValue<int>(), OpenReasons = reasons,
            HasOwner = owner is not null, OwnerChanged = owner?["changed"]?.GetValue<bool>() == true,
            Target = o["target"]?.GetValue<string>(),
        };
    }

    private static string SourceText(JsonNode? source) => source?["display"]?.GetValue<string>() ?? source?["value"]?.ToJsonString() ?? "";

    private static string ValueText(JsonNode? value) => value switch
    {
        null => "none",
        JsonArray a => a.Count == 0 ? "none" : string.Join("; ", a.Select(ValueText)),
        JsonValue v when v.TryGetValue<bool>(out var b) => b ? "yes" : "no",
        JsonValue v when v.TryGetValue<string>(out var s) => s,
        _ => value.ToJsonString(),
    };

    /// <summary>A line of claims.jsonl, with its place among the quest's claims of its kind; null when it isn't one.</summary>
    public static ReviewClaim? Parse(string line, int index)
    {
        try
        {
            if (JsonNode.Parse(line) is not JsonObject o || o["questId"]?.GetValue<string>() is not { } quest || o["factKind"]?.GetValue<string>() is not { } kind)
                return null;
            string S(string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            long L(string name) => o[name] is JsonValue v && v.TryGetValue<long>(out var n) ? n : 0;
            return new ReviewClaim(quest, S("questName"), S("trader"), kind, index, S("tarkovDevValue"), S("wikiValue"), S("verdict"), S("settledBy"),
                S("wikiTitle"), L("wikiPageId"), L("wikiRevId"), o["wikiRevTimestamp"]?.GetValue<string>(), o["tarkovDevFile"]?.DeepClone(),
                S("tarkovDevQuestFingerprint"),
                (o["parseNotes"] as JsonArray ?? []).Select(n => n?.GetValue<string>()).OfType<string>().ToList(),
                o["proposal"] is JsonValue p && p.TryGetValue<string>(out var proposal) ? proposal : null)
            {
                MissingSince = o["missingSince"] is JsonValue m && m.TryGetValue<string>(out var since) ? since : null,
            };
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }

    /// <summary>Every claim of the runs under the folder: each trader folder's claims.jsonl (one run per trader; a new
    /// run writes over the last), in the order written.</summary>
    public static List<ReviewClaim> ReadRuns(string runsFolder)
    {
        var claims = new List<ReviewClaim>();
        if (!Directory.Exists(runsFolder))
            return claims;
        foreach (var file in Directory.EnumerateDirectories(runsFolder).Select(d => Path.Combine(d, "claims.jsonl")).Where(File.Exists).Order(StringComparer.Ordinal))
        {
            var seen = new Dictionary<(string, string), int>();
            foreach (var line in File.ReadLines(file))
            {
                if (line.Trim().Length == 0 || JsonNode.Parse(line) is not JsonObject o)
                    continue;
                var key = (o["questId"]?.GetValue<string>() ?? "", o["factKind"]?.GetValue<string>() ?? "");
                var index = seen.GetValueOrDefault(key);
                seen[key] = index + 1;
                if (Parse(line, index) is { } claim)
                    claims.Add(claim);
            }
        }
        return claims;
    }
}

/// <summary>
/// One line of answers.jsonl: what the developer said of a claim, with the sources it was said against (the wiki
/// page's revision, tarkov.dev's file and the quest record's fingerprint) and the rule that had left it open. Undo is a
/// line too: the file is only ever appended to, and <see cref="ReviewAnswers.Fold"/> reads the answers that stand.
/// </summary>
internal sealed record ReviewAnswer(
    string QuestId, string QuestName, string FactKind, int FactIndex, string Answer, string? Value, string? GroupKey, int? GroupSize,
    DateTimeOffset AnsweredAt, string WikiTitle, long WikiRevId, string? WikiRevTimestamp, JsonNode? TarkovDevFile, string Fingerprint,
    string SettledBy, string TarkovDevValue, string WikiValue)
{
    public const string TarkovDev = "tarkovDev", Wiki = "wiki", Fixed = "fixed", Skip = "skip", Undo = "undo";

    /// <summary>A place answer's place (the review's map; ReviewPlaces): null for an answer to a claim.</summary>
    public ReviewPlaceFix? Place { get; init; }

    public string? Target { get; init; }

    public FactKey Key => Place is { } p ? new(QuestId, FactKind, 0, p.Key) : new(QuestId, FactKind, FactIndex);

    public bool Decides => Answer is TarkovDev or Wiki or Fixed;

    public static ReviewAnswer For(ReviewClaim c, string answer, string? value, DateTimeOffset at, string? groupKey = null, int? groupSize = null) =>
        new(c.QuestId, c.QuestName, c.FactKind, c.Index, answer, value, groupKey, groupSize, at, c.WikiTitle, c.WikiRevId, c.WikiRevTimestamp,
            c.TarkovDevFile?.DeepClone(), c.Fingerprint, c.SettledBy, c.TarkovDevValue, c.WikiValue) { Target = c.Target };

    public string ToLine()
    {
        var o = new JsonObject
        {
            ["questId"] = QuestId, ["questName"] = QuestName, ["factKind"] = FactKind, ["factIndex"] = FactIndex, ["answer"] = Answer, ["value"] = Value,
            ["group"] = GroupKey is null ? null : new JsonObject { ["key"] = GroupKey, ["size"] = GroupSize },
            ["answeredAt"] = AnsweredAt.ToString("O"), ["wikiTitle"] = WikiTitle, ["wikiRevId"] = WikiRevId, ["wikiRevTimestamp"] = WikiRevTimestamp,
            ["tarkovDevFile"] = TarkovDevFile?.DeepClone(), ["tarkovDevQuestFingerprint"] = Fingerprint, ["settledBy"] = SettledBy,
            ["tarkovDevValue"] = TarkovDevValue, ["wikiValue"] = WikiValue,
        };
        if (Place is not null)
            o["place"] = Place.ToJson();
        if (Target is not null)
            o["target"] = Target;
        return o.ToJsonString(new JsonSerializerOptions { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping });
    }

    public static ReviewAnswer? Parse(string line)
    {
        try
        {
            if (JsonNode.Parse(line) is not JsonObject o || o["answer"]?.GetValue<string>() is not { } answer)
                return null;
            string S(string name) => o[name] is JsonValue v && v.TryGetValue<string>(out var s) ? s : "";
            return new ReviewAnswer(S("questId"), S("questName"), S("factKind"), o["factIndex"]?.GetValue<int>() ?? 0, answer,
                o["value"] is JsonValue v && v.TryGetValue<string>(out var value) ? value : null,
                o["group"]?["key"]?.GetValue<string>(), o["group"]?["size"]?.GetValue<int>(),
                DateTimeOffset.Parse(S("answeredAt"), System.Globalization.CultureInfo.InvariantCulture), S("wikiTitle"), o["wikiRevId"]?.GetValue<long>() ?? 0,
                o["wikiRevTimestamp"]?.GetValue<string>(), o["tarkovDevFile"]?.DeepClone(), S("tarkovDevQuestFingerprint"), S("settledBy"),
                S("tarkovDevValue"), S("wikiValue")) { Place = ReviewPlaceFix.Parse(o["place"]), Target = o["target"]?.GetValue<string>() };
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return null;
        }
    }
}

internal static class ReviewAnswers
{
    public static List<ReviewAnswer> Read(string path) =>
        File.Exists(path) ? File.ReadLines(path).Where(l => l.Trim().Length > 0).Select(ReviewAnswer.Parse).OfType<ReviewAnswer>().ToList() : [];

    public static void Append(string path, IEnumerable<ReviewAnswer> answers)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.AppendAllLines(path, answers.Select(a => a.ToLine()), new UTF8Encoding(false));
    }

    /// <summary>
    /// The answer that stands for each fact. Lines are taken in order as actions: one answer, or a group's decision (the
    /// lines of one group key written at one time); an undo line takes back the last action that stands. A later answer
    /// for a fact replaces an earlier one; a skip is an answer too (it stands until the fact is answered).
    /// </summary>
    public static Dictionary<FactKey, ReviewAnswer> Fold(IEnumerable<ReviewAnswer> lines) =>
        Actions(lines).SelectMany(a => a).GroupBy(a => a.Key).ToDictionary(g => g.Key, g => g.Last());

    /// <summary>The actions that stand, oldest first.</summary>
    public static List<List<ReviewAnswer>> Actions(IEnumerable<ReviewAnswer> lines)
    {
        var actions = new List<List<ReviewAnswer>>();
        foreach (var line in lines)
        {
            if (line.Answer == ReviewAnswer.Undo)
            {
                if (actions.Count > 0)
                    actions.RemoveAt(actions.Count - 1);
                continue;
            }
            if (line.GroupKey is not null && actions.Count > 0 && actions[^1][0] is var first
                && first.GroupKey == line.GroupKey && first.AnsweredAt == line.AnsweredAt)
                actions[^1].Add(line);
            else
                actions.Add([line]);
        }
        return actions;
    }
}

/// <summary>Where a fact stands: no answer, skipped, decided, or decided against a different pair of source values
/// ("changed since your answer").</summary>
internal enum FactState { Unanswered, Skipped, Decided, Changed }

/// <summary>A quest of the queue: its open facts (those the filter shows) and the claims rules settled.</summary>
internal sealed record ReviewQuest(string Id, string Name, string Trader, IReadOnlyList<ReviewClaim> Facts, IReadOnlyList<ReviewClaim> Settled)
{
    public ReviewClaim First => Facts[0];
}

/// <summary>
/// The review's queue and where it stands (owner, 2026-11-18, option D of a panel of four): a card per quest with at
/// least one claim the wiki-check left open, ordered by trader and the quest's name; one lit fact at a time is
/// answered, then the next; a card whose facts are all answered gives way to the next quest that has one. Answers go
/// to answers.jsonl through <c>append</c> and are read back folded. Pure: the window draws what this says.
/// </summary>
internal sealed class ReviewSession
{
    private readonly IReadOnlyList<ReviewClaim> _claims;
    private readonly List<ReviewAnswer> _lines;
    private readonly Action<IReadOnlyList<ReviewAnswer>> _append;
    private readonly Func<DateTimeOffset> _now;
    private Dictionary<FactKey, ReviewAnswer> _answers;
    private Dictionary<string, List<ReviewClaim>> _groups = [];
    private readonly Func<string, bool>? _hasPlaces;

    /// <summary>The fact filter's entry for the quests with places on the map (tarkov.dev's), whatever their open facts.</summary>
    public const string WithPlaces = "quests with places";

    public ReviewSession(IReadOnlyList<ReviewClaim> claims, IEnumerable<ReviewAnswer> answers, Action<IReadOnlyList<ReviewAnswer>> append,
        Func<DateTimeOffset>? now = null, Func<string, bool>? hasPlaces = null)
    {
        _claims = claims;
        _hasPlaces = hasPlaces;
        _lines = answers.ToList();
        _append = append;
        _now = now ?? (() => DateTimeOffset.Now);
        _answers = ReviewAnswers.Fold(_lines);
        Traders = claims.Where(Reviewable).Select(c => c.Trader).Distinct().OrderBy(TraderOrder).ThenBy(t => t, StringComparer.Ordinal).ToList();
        Kinds = claims.Where(Reviewable).Select(c => c.FactKind).Distinct().Order(StringComparer.Ordinal)
            .Concat(hasPlaces is not null && claims.Any(c => Reviewable(c) && hasPlaces(c.QuestId)) ? [WithPlaces] : []).ToList();
        Build();
        Start();
    }

    /// <summary>The traders in the order the wiki-check lists them; others after them.</summary>
    public static readonly string[] TraderList =
        ["Prapor", "Therapist", "Skier", "Peacekeeper", "Mechanic", "Ragman", "Jaeger", "Fence", "Lightkeeper", "Ref", "BTR Driver"];

    public static int TraderOrder(string trader) => Array.IndexOf(TraderList, trader) is var i and >= 0 ? i : TraderList.Length;

    public IReadOnlyList<string> Traders { get; }

    /// <summary>Every claim of the runs, open or settled (the list of checked quests).</summary>
    public IReadOnlyList<ReviewClaim> Claims => _claims;

    /// <summary>The answers that stand, by fact (claims' and places').</summary>
    public IReadOnlyDictionary<FactKey, ReviewAnswer> Standing => _answers;

    public IReadOnlyList<string> Kinds { get; }

    public string? TraderFilter { get; private set; }

    public string? KindFilter { get; private set; }

    public IReadOnlyList<ReviewQuest> Quests { get; private set; } = [];

    public int QuestIndex { get; private set; }

    public ReviewQuest? Current => QuestIndex >= 0 && QuestIndex < Quests.Count ? Quests[QuestIndex] : null;

    /// <summary>The lit fact's place on the current card.</summary>
    public int Lit { get; private set; }

    public ReviewClaim? LitFact => Current is { } q && Lit < q.Facts.Count ? q.Facts[Lit] : null;

    /// <summary>The next key (1, 2 or ←) decides for the lit fact's whole group (G).</summary>
    public bool GroupMode { get; private set; }

    /// <summary>What the last key did, for the window's foot.</summary>
    public string Said { get; private set; } = "";

    public int OpenFacts => Quests.Sum(q => q.Facts.Count);

    public int DecidedFacts => Quests.Sum(q => q.Facts.Count(f => StateOf(f) == FactState.Decided));

    /// <summary>No fact the filter shows waits for an answer (skipped ones aside).</summary>
    public bool Done => Quests.All(q => q.Facts.All(f => !Waits(f)));

    public FactState StateOf(ReviewClaim c) => _answers.GetValueOrDefault(c.Key) switch
    {
        null => c.HasOwner ? c.OwnerChanged ? FactState.Changed : FactState.Decided : FactState.Unanswered,
        { Decides: false } => FactState.Skipped,
        var a when a.TarkovDevValue != c.TarkovDevValue || a.WikiValue != c.WikiValue => FactState.Changed,
        _ => FactState.Decided,
    };

    public bool Reviewable(ReviewClaim c) => c.Open || _answers.ContainsKey(c.Key);

    public IEnumerable<ReviewOpenReason> ReasonsOf(ReviewClaim c) => (StateOf(c) == FactState.Decided ? [] : c.OpenReasons)
        .Concat(StateOf(c) == FactState.Changed ? [ReviewOpenReason.Changed] : []);

    public ReviewAnswer? AnswerOf(ReviewClaim c) => _answers.GetValueOrDefault(c.Key);

    private bool Waits(ReviewClaim c) => StateOf(c) is FactState.Unanswered or FactState.Changed;

    /// <summary>The facts alike the given one (same kind, same pair of values) among those the filter shows; null when
    /// it stands alone.</summary>
    public IReadOnlyList<ReviewClaim>? GroupOf(ReviewClaim c) => _groups.TryGetValue(c.GroupKey, out var g) && g.Count > 1 ? g : null;

    public void Filter(string? trader, string? kind)
    {
        var at = Current?.Id;
        TraderFilter = trader;
        KindFilter = kind;
        Build();
        GroupMode = false;
        QuestIndex = Quests.ToList().FindIndex(q => q.Id == at);
        if (QuestIndex < 0)
            Start();
        else
            Lit = FirstWaiting(Current!) ?? 0;
        Said = Quests.Count == 0 ? "No open fact for this filter." : $"{Quests.Count} quests with open facts.";
    }

    private void Build()
    {
        var shown = _claims.Where(c => Reviewable(c) && (TraderFilter is null || c.Trader == TraderFilter)
            && (KindFilter is null || c.FactKind == KindFilter || KindFilter == WithPlaces && _hasPlaces?.Invoke(c.QuestId) == true)).ToList();
        var ids = shown.Select(c => c.QuestId).ToHashSet();
        Quests = _claims.Where(c => ids.Contains(c.QuestId))
            .GroupBy(c => c.QuestId)
            .Select(g => new ReviewQuest(g.Key, g.First().QuestName, g.First().Trader, g.Where(shown.Contains).ToList(), g.Where(c => !Reviewable(c)).ToList()))
            .OrderBy(q => TraderOrder(q.Trader)).ThenBy(q => q.Trader, StringComparer.Ordinal).ThenBy(q => q.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        _groups = shown.GroupBy(c => c.GroupKey).ToDictionary(g => g.Key, g => g.ToList());
    }

    private void Start()
    {
        QuestIndex = 0;
        Lit = 0;
        for (var i = 0; i < Quests.Count; i++)
            if (FirstWaiting(Quests[i]) is { } f)
            {
                QuestIndex = i;
                Lit = f;
                return;
            }
    }

    private int? FirstWaiting(ReviewQuest q, int after = -1)
    {
        for (var k = 1; k <= q.Facts.Count; k++)
        {
            var i = (after + k) % q.Facts.Count;
            if (Waits(q.Facts[i]))
                return i;
        }
        return null;
    }

    /// <summary>
    /// 1 (tarkov.dev is right), 2 (the wiki is right) or a fixed value (both wrong; ←) for the lit fact, or in group
    /// mode for its whole group. True when the card is done and gives way to the next quest.
    /// </summary>
    public bool Answer(string answer, string? value = null)
    {
        if (LitFact is not { } lit)
        {
            Said = "No fact to answer.";
            return false;
        }
        if (answer == ReviewAnswer.TarkovDev && ReviewFocus.IsNewQuest(lit.QuestId))
        {
            Said = "tarkov.dev has no record of this quest: 2 takes this fact, → the whole record, ← fixes it.";
            return false;
        }
        if (answer is ReviewAnswer.Wiki or ReviewAnswer.Fixed && ReviewFocus.IsWikiGap(lit))
        {
            Said = "The wiki has no page for this quest: 1 says so, ↓ skips.";
            return false;
        }
        if (answer == ReviewAnswer.Fixed && string.IsNullOrWhiteSpace(value))
        {
            Said = "A fix needs the right value.";
            return false;
        }
        var at = _now();
        string? Value(ReviewClaim c) => answer switch
        {
            ReviewAnswer.TarkovDev => c.TarkovDevValue,
            ReviewAnswer.Wiki => c.WikiValue,
            _ => value?.Trim(),
        };
        List<ReviewAnswer> written;
        if (GroupMode && GroupOf(lit) is { } group)
        {
            written = group.Select(c => ReviewAnswer.For(c, answer, Value(c), at, lit.GroupKey, group.Count)).ToList();
            Said = $"{Words(answer)} for all {group.Count} alike.";
        }
        else
        {
            written = [ReviewAnswer.For(lit, answer, Value(lit), at)];
            Said = $"{lit.FactKind}: {Words(answer)}.";
        }
        GroupMode = false;
        Write(written);
        return MoveOn();
    }

    /// <summary>→: the claim's own proposal, where it has one; on a new quest's card the wiki's whole record.</summary>
    public bool Accept()
    {
        if (LitFact is not { } lit)
            return false;
        if (ReviewFocus.IsNewQuest(lit.QuestId))
            return Record(ReviewAnswer.Wiki);
        if (lit.Proposal is not { } proposal)
        {
            Said = "This fact has no proposal: answer with 1, 2 or ←.";
            return false;
        }
        return proposal == lit.TarkovDevValue ? Answer(ReviewAnswer.TarkovDev)
            : proposal == lit.WikiValue ? Answer(ReviewAnswer.Wiki)
            : Answer(ReviewAnswer.Fixed, proposal);
    }

    /// <summary>↓: the lit fact waits for another time; the next one lights. On a new quest's card the whole record waits.</summary>
    public bool Skip()
    {
        if (LitFact is not { } lit)
            return false;
        if (ReviewFocus.IsNewQuest(lit.QuestId))
            return Record(ReviewAnswer.Skip);
        GroupMode = false;
        Write([ReviewAnswer.For(lit, ReviewAnswer.Skip, null, _now())]);
        Said = $"{lit.FactKind}: skipped.";
        return MoveOn();
    }

    /// <summary>The key of a new quest's record answered as a whole: one action (Z takes it back at once).</summary>
    public static string RecordKey(string questId) => "record\u001f" + questId;

    // A new quest's record as a whole: the wiki's value for every fact not decided yet (accepted), or all of them skipped.
    private bool Record(string answer)
    {
        var q = Current!;
        var facts = q.Facts.Where(f => StateOf(f) != FactState.Decided).ToList();
        if (facts.Count == 0)
        {
            Said = "Every fact of this record has an answer: Z takes the last back, or answer a fact again.";
            return false;
        }
        var at = _now();
        GroupMode = false;
        Write(facts.Select(c => ReviewAnswer.For(c, answer, answer == ReviewAnswer.Wiki ? c.WikiValue : null, at, RecordKey(q.Id), facts.Count)).ToList());
        Said = answer == ReviewAnswer.Wiki ? $"{q.Name}: the wiki's record is right ({facts.Count} facts)." : $"{q.Name}: skipped.";
        return MoveOn();
    }

    /// <summary>The list's Enter: that quest's card, its first waiting fact lit, else its first (an answer can be given
    /// again; the newest stands). A quest the queue's filters hide brings the queue back to all. False where the quest has
    /// no open fact.</summary>
    public bool OpenQuest(string questId)
    {
        GroupMode = false;
        var at = Quests.ToList().FindIndex(q => q.Id == questId);
        if (at < 0 && (TraderFilter is not null || KindFilter is not null))
        {
            TraderFilter = KindFilter = null;
            Build();
            at = Quests.ToList().FindIndex(q => q.Id == questId);
        }
        if (at < 0)
        {
            Said = "Nothing open on this quest: its facts agree or were settled by rule.";
            return false;
        }
        QuestIndex = at;
        Lit = FirstWaiting(Quests[at]) ?? 0;
        Said = $"{Quests[at].Name}: its card.";
        return true;
    }

    /// <summary>Z: takes back the last answer (a group's decision as a whole) and lights its fact.</summary>
    public void Undo()
    {
        var actions = ReviewAnswers.Actions(_lines);
        if (actions.Count == 0)
        {
            Said = "Nothing to undo.";
            return;
        }
        var last = actions[^1];
        var first = last[0];
        Write([first with { Answer = ReviewAnswer.Undo, Value = null, AnsweredAt = _now() }]);
        GroupMode = false;
        Said = last.Count > 1 ? $"Undone: the decision for {last.Count} alike." : $"Undone: {first.QuestName}, {first.FactKind}.";
        var at = Quests.ToList().FindIndex(q => q.Id == first.QuestId);
        if (at < 0)
            return;
        QuestIndex = at;
        Lit = Math.Max(0, Quests[at].Facts.ToList().FindIndex(f => f.Key == first.Key));
    }

    /// <summary>G: the next answer decides for every fact alike the lit one (G again, or Esc, goes back to one).</summary>
    public void Group()
    {
        if (LitFact is not { } lit || GroupOf(lit) is not { } group)
        {
            GroupMode = false;
            Said = "The lit fact stands alone: no group to decide for.";
            return;
        }
        GroupMode = !GroupMode;
        Said = GroupMode ? $"Deciding for all {group.Count} alike: 1, 2 or ←." : "Back to the lit fact alone.";
    }

    public void LeaveGroup()
    {
        if (GroupMode)
            Said = "Back to the lit fact alone.";
        GroupMode = false;
    }

    /// <summary>N: the next quest that has a fact waiting, else simply the next one.</summary>
    public void NextQuest()
    {
        GroupMode = false;
        if (Quests.Count == 0)
            return;
        for (var k = 1; k <= Quests.Count; k++)
        {
            var i = (QuestIndex + k) % Quests.Count;
            if (FirstWaiting(Quests[i]) is { } f)
            {
                (QuestIndex, Lit) = (i, f);
                Said = "Next quest.";
                return;
            }
        }
        (QuestIndex, Lit) = ((QuestIndex + 1) % Quests.Count, 0);
        Said = "Next quest (no fact waits).";
    }

    /// <summary>Shift+↑ / Shift+↓: lights the fact above or below on the card.</summary>
    public void Move(int by)
    {
        if (Current is not { } q)
            return;
        GroupMode = false;
        Lit = Math.Clamp(Lit + by, 0, q.Facts.Count - 1);
    }

    /// <summary>The place answers that stand for a quest, by the place's key (ReviewPlaces).</summary>
    public IReadOnlyDictionary<string, ReviewAnswer> PlaceAnswers(string questId) =>
        _answers.Values.Where(a => a.Place is not null && a.QuestId == questId).ToDictionary(a => a.Place!.Key);

    /// <summary>A place moved, said wrong or added (the review's map): a line of answers.jsonl like any other, undone by Z.</summary>
    public void AnswerPlace(ReviewAnswer answer)
    {
        GroupMode = false;
        Write([answer]);
        Said = $"{answer.Place?.ObjectiveText}: place {answer.Answer}.";
    }

    private void Write(List<ReviewAnswer> answers)
    {
        _append(answers);
        _lines.AddRange(answers);
        _answers = ReviewAnswers.Fold(_lines);
    }

    // The next waiting fact on this card; else the card is done and the next quest with one comes. True when the card is done.
    private bool MoveOn()
    {
        if (Current is not { } q)
            return false;
        if (FirstWaiting(q, Lit) is { } next)
        {
            Lit = next;
            return false;
        }
        for (var k = 1; k <= Quests.Count; k++)
        {
            var i = (QuestIndex + k) % Quests.Count;
            if (FirstWaiting(Quests[i]) is { } f)
            {
                (QuestIndex, Lit) = (i, f);
                return true;
            }
        }
        Said += " Every open fact has an answer.";
        return true;
    }

    public static string Words(string answer) => answer switch
    {
        ReviewAnswer.TarkovDev => "tarkov.dev is right",
        ReviewAnswer.Wiki => "the wiki is right",
        ReviewAnswer.Fixed => "fixed",
        ReviewAnswer.Skip => "skipped",
        _ => answer,
    };
}
#endif
