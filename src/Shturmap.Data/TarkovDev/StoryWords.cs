using System.Text.Json;
using System.Text.Json.Nodes;

namespace Shturmap.Data.TarkovDev;

/// <summary>What a story chapter's endings, the decisions between them and the parts on the way say (docs/QUESTVIEW.md §21,
/// <i>What the corrections file adds</i>): Shturmap's own words for the wiki's facts, each with the page it was read from.</summary>
/// <param name="Order">The endings from left to right.</param>
/// <param name="Every">Lines that hold for every ending.</param>
/// <param name="WayOutHours">When the last raid can be started; null where nothing is said of it.</param>
/// <param name="Heads">The heads over parts that hold for one answer: "fork.side", or a part's id for one that comes up only sometimes.</param>
/// <param name="Titles">The short title of each part, those of other chapters' parts on the way too.</param>
/// <param name="FirstTitles">The title of a part that goes on after a decision, where it stands before that.</param>
public sealed record StoryWords(string Lang, string Licence, IReadOnlyList<string> Order, IReadOnlyList<StoryLine> Every, IReadOnlyDictionary<string, StoryEndingWords> Endings,
    string? WayOutHours, IReadOnlyDictionary<string, StoryForkWords> Forks, IReadOnlyList<StoryStretch> Stretches, IReadOnlyDictionary<string, string> Heads,
    IReadOnlyDictionary<string, string> Titles, IReadOnlyDictionary<string, string> FirstTitles)
{
    /// <summary>What is peculiar about a part, by its id.</summary>
    public IReadOnlyDictionary<string, string> Notes { get; init; } = new Dictionary<string, string>();

    /// <summary>The words of a record, or a <see cref="JsonException"/> naming what is wrong: they leave out an ending, a
    /// decision, a side or a part, name one the record doesn't have, put a part into two stretches, or say something without
    /// naming its page.</summary>
    /// <param name="story">The record they stand in, with every mode's parts.</param>
    /// <param name="mode">Only what holds in this mode ("pve" or "regular"); null for all of it.</param>
    /// <param name="parts">The chapter's parts in that mode.</param>
    public static StoryWords Read(JsonNode? node, StoryEndings story, string? mode, IReadOnlySet<string> parts)
    {
        if (node is not JsonObject o)
            throw new JsonException("The endings' words are missing.");
        Only(o, "lang", "licence", "order", "every", "endings", "wayOutHours", "forks", "stretches", "heads", "titles");
        var endings = story.Endings.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        var forks = story.Forks.ToDictionary(f => f.Id, StringComparer.Ordinal);
        var own = story.Parts.Select(p => p.Part).ToHashSet(StringComparer.Ordinal);
        var optional = story.Parts.Where(p => p.Aside).Select(p => p.Part).ToHashSet(StringComparer.Ordinal);

        void Same(IEnumerable<string> given, IEnumerable<string> wanted, string what)
        {
            var list = given.ToList();
            if (list.GroupBy(g => g, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } twice)
                throw new JsonException($"The words name {what} {twice.Key} twice.");
            if (list.Except(wanted, StringComparer.Ordinal).FirstOrDefault() is { } odd)
                throw new JsonException($"The words name an unknown {what}: {odd}.");
            if (wanted.Except(list, StringComparer.Ordinal).FirstOrDefault() is { } left)
                throw new JsonException($"The words leave out {what} {left}.");
        }
        Dictionary<string, T> ById<T>(JsonNode? list, string what, IEnumerable<string> wanted, Func<JsonNode, T> read)
        {
            var nodes = List(list);
            Same(nodes.Select(n => Text(n["id"], "id")), wanted, what);
            return nodes.ToDictionary(n => Text(n["id"], "id"), read, StringComparer.Ordinal);
        }
        IReadOnlyDictionary<string, IReadOnlyList<string>> On(JsonNode? on, bool undecided) => (on as JsonObject ?? []).ToDictionary(p => p.Key, p =>
        {
            var sides = p.Value is JsonArray ? Texts(p.Value) : [Text(p.Value, p.Key)];
            return forks.GetValueOrDefault(p.Key) is { } fork && sides.All(s => fork.Sides.Any(x => x.Id == s) || undecided && s == StoryLine.Undecided)
                ? (IReadOnlyList<string>)sides : throw new JsonException($"The words name an unknown answer of {p.Key}.");
        }, StringComparer.Ordinal);
        // A line, or null for one that holds in the other mode alone.
        StoryLine? Line(JsonNode? line, bool from = true, bool undecided = false)
        {
            var of = line as JsonObject ?? throw new JsonException("A line of the words is missing.");
            Only(of, "text", "modes", "on", "from");
            if (from)
                From(of);
            var modes = of["modes"] is { } given ? Texts(given) : null;
            if (modes is not null && (modes.Count == 0 || modes.Any(m => m is not ("pve" or "regular"))))
                throw new JsonException("Unsupported quest correction mode.");
            var said = new StoryLine(Text(of["text"], "text"), On(of["on"], undecided));
            return mode is null || modes is null || modes.Contains(mode) ? said : null;
        }
        List<StoryLine> Lines(JsonNode? list, bool from = true, bool undecided = false) => List(list).Select(n => Line(n, from, undecided)).OfType<StoryLine>().ToList();
        string Said(JsonNode of, string field) => Line(of[field])?.Text ?? throw new JsonException($"The endings' words: {field} is missing.");

        var order = Texts(o["order"]);
        Same(order, endings, "ending");
        var endingWords = ById(o["endings"], "ending", endings, e =>
        {
            Only(e, "id", "short", "how", "happens", "means", "wayOut", "rewards");
            return new StoryEndingWords(Said(e, "short"), Said(e, "how"), Said(e, "happens"), Lines(e["means"]), Said(e, "wayOut"), Rewards(e["rewards"], mode));
        });
        var forkWords = ById(o["forks"], "decision", forks.Keys, f =>
        {
            Only(f, "id", "question", "kind", "tag", "anyTime", "timed", "part", "note", "about", "sides", "cost", "from");
            From(f);
            var id = Text(f["id"], "id");
            var fork = forks[id];
            // It decides the ending where its sides leave different endings open; else only the way or the price.
            var decides = fork.Sides.Any(s => !s.Endings.ToHashSet(StringComparer.Ordinal).SetEquals(fork.Sides[0].Endings));
            if (Text(f["kind"], "kind") != (decides ? "ending" : "price"))
                throw new JsonException($"The words say the wrong kind of {id}.");
            var sides = ById(f["sides"], $"side of {id}", fork.Sides.Select(s => s.Id), s =>
            {
                Only(s, "id", "word", "text", "done", "closed", "details");
                return new StorySideWords(Text(s["word"], "word"), Text(s["text"], "text"), Text(s["done"], "done"), Maybe(s["closed"]), s["details"] is null ? [] : Texts(s["details"]));
            });
            var at = Maybe(f["part"]) ?? fork.At[0];
            if (f["part"] is not null && !own.Contains(at))
                throw new JsonException($"The words name an unknown part: {at}.");
            var cost = (f["cost"] as JsonObject ?? []).ToDictionary(e => e.Key, e => (IReadOnlyDictionary<string, string>)(e.Value as JsonObject ?? [])
                .ToDictionary(s => s.Key, s => Text(s.Value, s.Key), StringComparer.Ordinal), StringComparer.Ordinal);
            if (cost.Count > 0)
            {
                Same(cost.Keys, endings, "ending");
                foreach (var by in cost.Values)
                    Same(by.Keys, sides.Keys, $"side of {id}");
            }
            return new StoryForkWords(Text(f["question"], "question"), decides, Text(f["tag"], "tag"), at, Maybe(f["note"]), Maybe(f["about"]), sides, cost)
            {
                AnyTime = f["anyTime"]?.GetValue<bool>() == true, Timed = f["timed"]?.GetValue<bool>() == true,
            };
        });

        var titles = List(o["titles"]).Select(t =>
        {
            Only(t, "part", "title", "first", "note", "from");
            From(t);
            return (Part: Text(t["part"], "part"), Title: Text(t["title"], "title"), First: Maybe(t["first"]), Note: Maybe(t["note"]));
        }).ToList();
        if (titles.GroupBy(t => t.Part, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } again)
            throw new JsonException($"The words name part {again.Key} twice.");
        var titled = titles.ToDictionary(t => t.Part, t => t.Title, StringComparer.Ordinal);
        if (own.Concat(forkWords.Values.Select(f => f.Part)).FirstOrDefault(p => !titled.ContainsKey(p)) is { } untitled)
            throw new JsonException($"The words leave out part {untitled}.");

        var stretches = List(o["stretches"]).Select(s =>
        {
            Only(s, "id", "title", "parts", "costs", "from");
            From(s);
            var inside = List(s["parts"]).Select(p =>
            {
                Only(p, "part", "title", "continued", "optional");
                return new StoryStretchPart(Text(p["part"], "part"), Maybe(p["title"]), p["continued"]?.GetValue<bool>() == true, p["optional"]?.GetValue<bool>() == true);
            }).ToList();
            return (Stretch: new StoryStretch(Text(s["id"], "id"), Text(s["title"], "title"), inside.Where(p => parts.Contains(p.Part) || !own.Contains(p.Part)).ToList(),
                Lines(s["costs"] ?? new JsonArray(), from: false, undecided: true)), All: inside);
        }).ToList();
        if (stretches.GroupBy(s => s.Stretch.Id, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } same)
            throw new JsonException($"The words name stretch {same.Key} twice.");
        foreach (var p in stretches.SelectMany(s => s.All))
            if (!titled.ContainsKey(p.Part) || p.Optional && !optional.Contains(p.Part))
                throw new JsonException($"The words name an unknown part: {p.Part}.");
        // One that comes up only sometimes can stand on two ways; any other stands once, but where it goes on.
        if (stretches.SelectMany(s => s.All).Where(p => !p.Continued && !p.Optional).GroupBy(p => p.Part, StringComparer.Ordinal).FirstOrDefault(g => g.Count() > 1) is { } two)
            throw new JsonException($"The words put part {two.Key} in two stretches.");

        var heads = List(o["heads"]).ToDictionary(h =>
        {
            Only(h, "on", "part", "text");
            if (Maybe(h["part"]) is { } part)
                return own.Contains(part) ? part : throw new JsonException($"The words name an unknown part: {part}.");
            return On(h["on"], undecided: false).ToList() is [{ Key: var fork, Value: [var side] }] ? Head(fork, side) : throw new JsonException("A head of the words names no answer.");
        }, h => Text(h["text"], "text"), StringComparer.Ordinal);
        if (story.Parts.SelectMany(p => p.On).Select(on => Head(on.Key, on.Value)).FirstOrDefault(h => !heads.ContainsKey(h)) is { } headless)
            throw new JsonException($"The words leave out the head of {headless}.");

        return new StoryWords(Text(o["lang"], "lang"), Text(o["licence"], "licence"), order, Lines(o["every"]), endingWords,
            o["wayOutHours"] is null ? null : Said(o, "wayOutHours"), forkWords, stretches.Select(s => s.Stretch).Where(s => s.Parts.Count > 0).ToList(), heads, titled,
            titles.Where(t => t.First is not null).ToDictionary(t => t.Part, t => t.First!, StringComparer.Ordinal))
        {
            Notes = titles.Where(t => t.Note is not null).ToDictionary(t => t.Part, t => t.Note!, StringComparer.Ordinal),
        };
    }

    /// <summary>The key of a head over the parts of one answer.</summary>
    public static string Head(string fork, string side) => fork + "." + side;

    /// <summary>Every page the words name, with the revision read.</summary>
    public static IEnumerable<(long Page, long Rev)> Pages(JsonNode? words) => words switch
    {
        JsonObject o => o.SelectMany(kv => kv.Key == "from" ? List(kv.Value).Select(f => (f["page"]!.GetValue<long>(), f["rev"]!.GetValue<long>())) : Pages(kv.Value)),
        JsonArray a => a.SelectMany(Pages),
        _ => [],
    };

    private static StoryRewards Rewards(JsonNode? node, string? mode)
    {
        var of = node as JsonObject ?? throw new JsonException("The words leave out an ending's rewards.");
        Only(of, "exp", "money", "items", "keepsakes", "cases", "summary", "from");
        From(of);
        StoryMoney? money = of["money"] is not JsonObject m ? null
            : Text(m["currency"], "currency") is "roubles" or "dollars" or "euros" && m["pve"]?.GetValue<long>() is > 0 && m["regular"]?.GetValue<long>() is > 0
                ? new StoryMoney(Text(m["currency"], "currency"), m[mode ?? "regular"]!.GetValue<long>()) : throw new JsonException("The words don't say the money.");
        var items = (of["items"] as JsonArray ?? []).Select(i => i?["count"]?.GetValue<int>() is > 0 and var count ? (Text(i["id"], "id"), count)
            : throw new JsonException("An item of the words has no count.")).ToList();
        return new StoryRewards(of["exp"]?.GetValue<int>() is > 0 and var exp ? exp : throw new JsonException("The words leave out the EXP."), money, items,
            Texts(of["keepsakes"]), of["cases"]?.GetValue<int>() ?? 0, Maybe(of["summary"]));
    }

    private static void Only(JsonNode node, params string[] fields)
    {
        if (node is not JsonObject o)
            throw new JsonException("Expected an object in the endings' words.");
        if (o.Select(f => f.Key).FirstOrDefault(k => !fields.Contains(k)) is { } odd)
            throw new JsonException($"The words have an unknown field: {odd}.");
    }

    // Where a text's facts were read: at least one page and its revision.
    private static void From(JsonNode of)
    {
        if (of["from"] is not JsonArray { Count: > 0 } from || from.Any(f => f?["page"]?.GetValue<long>() is not > 0 || f["rev"]?.GetValue<long>() is not > 0))
            throw new JsonException("The words name no page they were read from.");
    }

    private static List<JsonNode> List(JsonNode? list) => list is JsonArray array && array.All(n => n is not null) ? array.Select(n => n!).ToList()
        : throw new JsonException("Expected a list in the endings' words.");

    private static List<string> Texts(JsonNode? list) => List(list).Select(n => Text(n, "text")).ToList();

    private static string? Maybe(JsonNode? node) => node is null ? null : Text(node, "text");

    private static string Text(JsonNode? node, string field) => node is JsonValue v && v.TryGetValue<string>(out var text) && text.Length > 0 ? text
        : throw new JsonException($"The endings' words: {field} is missing.");
}

/// <param name="On">The answers it holds for, by decision (<see cref="Undecided"/> for none given yet); empty for all.</param>
public sealed record StoryLine(string Text, IReadOnlyDictionary<string, IReadOnlyList<string>> On)
{
    /// <summary>In a line's answers: while the decision isn't made.</summary>
    public const string Undecided = "undecided";
}

/// <param name="Short">What it is, in a few words.</param>
/// <param name="How">How to get there.</param>
/// <param name="Happens">What happens, in two or three sentences.</param>
/// <param name="Means">What it means for the player, this ending alone.</param>
/// <param name="WayOut">What lets the player into the last raid, and what to do if it is lost.</param>
public sealed record StoryEndingWords(string Short, string How, string Happens, IReadOnlyList<StoryLine> Means, string WayOut, StoryRewards Rewards);

/// <param name="Money">The mode's; null for none.</param>
/// <param name="Keepsakes">What comes only from this ending.</param>
/// <param name="Summary">The items in one line, short; null for none.</param>
public sealed record StoryRewards(int Exp, StoryMoney? Money, IReadOnlyList<(string Item, int Count)> Items, IReadOnlyList<string> Keepsakes, int Cases, string? Summary);

/// <param name="Currency">"roubles", "dollars" or "euros".</param>
public sealed record StoryMoney(string Currency, long Amount);

/// <param name="Decides">It decides the ending; else it changes only the way or the price.</param>
/// <param name="Tag">What it decides, short.</param>
/// <param name="Part">The part it stands at.</param>
/// <param name="About">What a decision between two trader quests is about; null for the others.</param>
/// <param name="Cost">What each answer costs the way to each ending, by ending and side; empty where the answers' own words do.</param>
public sealed record StoryForkWords(string Question, bool Decides, string Tag, string Part, string? Note, string? About,
    IReadOnlyDictionary<string, StorySideWords> Sides, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Cost)
{
    /// <summary>Between two trader quests, which can come up at any time.</summary>
    public bool AnyTime { get; init; }

    /// <summary>No answer but a time limit: it is settled by how its part ends.</summary>
    public bool Timed { get; init; }
}

/// <param name="Text">What follows from it.</param>
/// <param name="Done">"You accepted", once it is given.</param>
/// <param name="Closed">"when you accepted Kerman's offer", after "Closed"; null where it closes no ending.</param>
public sealed record StorySideWords(string Word, string Text, string Done, string? Closed, IReadOnlyList<string> Details);

/// <summary>The parts between two decisions.</summary>
/// <param name="Costs">What they cost, each line where it holds.</param>
public sealed record StoryStretch(string Id, string Title, IReadOnlyList<StoryStretchPart> Parts, IReadOnlyList<StoryLine> Costs);

/// <param name="Title">A title of its own here; null for the part's.</param>
/// <param name="Continued">It began before the last decision and goes on here.</param>
/// <param name="Optional">It comes up only sometimes.</param>
public sealed record StoryStretchPart(string Part, string? Title, bool Continued, bool Optional);
