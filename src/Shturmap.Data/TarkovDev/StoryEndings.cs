using System.Text.Json;
using System.Text.Json.Nodes;
using Shturmap.Core.Quests;

namespace Shturmap.Data.TarkovDev;

/// <summary>A story chapter's endings, the forks between them and the parts on the way to each (the corrections file's
/// <c>storyEndings</c>; docs/QUESTVIEW.md §19, <i>The endings</i>): ids, and in <see cref="Words"/> what they say (§21).</summary>
/// <param name="Chapter">The chapter's id.</param>
/// <param name="Parts">Every part of the chapter in play order, those the mode's way leaves out left out.</param>
public sealed record StoryEndings(string Chapter, IReadOnlyList<StoryEnding> Endings, IReadOnlyList<StoryFork> Forks, IReadOnlyList<StoryWayPart> Parts)
{
    /// <summary>What the endings, decisions and parts say; null for a record without words, or with words this build can't
    /// use: the rest of it still tells the desk which endings are closed (§21, <i>Missing data</i>).</summary>
    public StoryWords? Words { get; init; }

    /// <summary>What the player goes out to do in a part, where its objectives would say what closes it instead (a hand-over).</summary>
    public IReadOnlyDictionary<string, ObjectiveKind> Kinds { get; init; } = new Dictionary<string, ObjectiveKind>();

    /// <summary>One record of the file for a mode ("pve" or "regular", <see cref="QuestCorrections.ModeOf"/>), or a <see cref="JsonException"/> for one of the wrong shape.</summary>
    public static StoryEndings Read(JsonNode? node, string? mode)
    {
        if (node is not JsonObject o || o["wiki"] is not JsonObject wiki || wiki["page"]?.GetValue<long>() is not > 0
            || wiki["rev"]?.GetValue<long>() is not > 0 || wiki["licence"]?.GetValue<string>() is not { Length: > 0 }
            || (o["sources"] as JsonArray ?? []).Any(s => s?["page"]?.GetValue<long>() is not > 0 || s["rev"]?.GetValue<long>() is not > 0))
            throw new JsonException("Invalid story endings.");
        var endings = List(o["endings"]).Select(e => new StoryEnding(Text(e, "id"), Text(e, "name"), Text(e, "last"))
        {
            MayNeed = e["mayNeed"] is { } may ? Texts(may["items"]) : [],
        }).ToList();
        var ids = endings.Select(e => e.Id).ToHashSet(StringComparer.Ordinal);
        List<string> Endings(JsonNode of) => Texts(of["endings"]) is { Count: > 0 } some && some.All(ids.Contains) ? some : throw new JsonException("Unknown story ending.");
        var forks = List(o["forks"]).Select(f => new StoryFork(Text(f, "id"), Texts(f["at"]), List(f["sides"]).Select(s => new StoryForkSide(Text(s, "id"),
            List(s["when"]).Select(w => w is JsonArray { Count: 2 } pair && pair[0]?.GetValue<string>() is { Length: > 0 } quest
                && pair[1]?.GetValue<string>() is "completed" or "failed" ? (quest, pair[1]!.GetValue<string>()) : throw new JsonException("Invalid story fork.")).ToList(),
            Endings(s))).ToList())).ToList();
        var sides = forks.ToDictionary(f => f.Id, f => f.Sides.Select(s => s.Id).ToHashSet(StringComparer.Ordinal), StringComparer.Ordinal);
        var parts = List(o["parts"]).Select(p => (Modes: p["modes"] is { } modes ? Texts(modes) : null, Part: new StoryWayPart(Text(p, "part"), Endings(p))
        {
            On = (p["on"] as JsonObject ?? []).ToDictionary(s => s.Key, s => s.Value?.GetValue<string>() is { } side && sides.GetValueOrDefault(s.Key)?.Contains(side) == true
                ? side : throw new JsonException("Unknown side of a story fork."), StringComparer.Ordinal),
            After = p["after"] is { } after ? Texts(after) : [],
            Aside = p["aside"]?.GetValue<bool>() == true,
            Unsure = p["unsure"]?.GetValue<bool>() == true,
        })).ToList();
        if (parts.Any(p => p.Modes is { } modes && (modes.Count == 0 || modes.Any(m => m is not ("pve" or "regular")))))
            throw new JsonException("Unsupported quest correction mode.");
        var whole = new StoryEndings(Text(o, "chapter"), endings, forks, parts.Select(p => p.Part).ToList())
        {
            Kinds = o["kinds"] is { } kinds ? List(kinds).ToDictionary(k => parts.Any(p => p.Part.Part == Text(k, "part")) ? Text(k, "part") : throw new JsonException("A kind names an unknown part."),
                k => Kind(Text(k, "kind")), StringComparer.Ordinal) : new Dictionary<string, ObjectiveKind>(),
        };
        var story = whole with { Parts = parts.Where(p => mode is null || p.Modes?.Contains(mode) != false).Select(p => p.Part).ToList() };
        try
        {
            return o["words"] is { } words ? story with { Words = StoryWords.Read(words, whole, mode, story.Parts.Select(p => p.Part).ToHashSet(StringComparer.Ordinal)) } : story;
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException or FormatException)
        {
            return story;
        }

        static List<JsonNode> List(JsonNode? list) => list is JsonArray { Count: > 0 } array && array.All(n => n is not null)
            ? array.Select(n => n!).ToList() : throw new JsonException("Expected a list of story endings' facts.");
        static ObjectiveKind Kind(string name) => Enum.GetValues<ObjectiveKind>().Where(k => k.ToString().Equals(name, StringComparison.OrdinalIgnoreCase)).ToList() is [var kind]
            ? kind : throw new JsonException($"Unknown kind of a story part: {name}.");
        static string Text(JsonNode of, string field) => of[field]?.GetValue<string>() is { Length: > 0 } text ? text : throw new JsonException($"Story endings: {field} is missing.");
        static List<string> Texts(JsonNode? list) => List(list).Select(n => n.GetValue<string>()).ToList();
    }
}

/// <param name="Last">The part whose end is the ending.</param>
public sealed record StoryEnding(string Id, string Name, string Last)
{
    /// <summary>Items of parts on no way of this ending that it may take all the same: the wiki contradicts itself.</summary>
    public IReadOnlyList<string> MayNeed { get; init; } = [];
}

/// <param name="At">The parts, or trader quests, the choice is made in.</param>
public sealed record StoryFork(string Id, IReadOnlyList<string> At, IReadOnlyList<StoryForkSide> Sides);

/// <param name="When">What shows this side taken: any one of these, a part or quest and "completed" or "failed".</param>
/// <param name="Endings">The endings it leaves open; the others are closed for good.</param>
public sealed record StoryForkSide(string Id, IReadOnlyList<(string Quest, string State)> When, IReadOnlyList<string> Endings);

/// <param name="Endings">The endings whose way it lies on.</param>
public sealed record StoryWayPart(string Part, IReadOnlyList<string> Endings)
{
    /// <summary>The sides, by fork, it is taken on alone; empty where it is on every way to its endings.</summary>
    public IReadOnlyDictionary<string, string> On { get; init; } = new Dictionary<string, string>();

    /// <summary>The parts it follows by the wiki's order, where the part's own needs don't say so.</summary>
    public IReadOnlyList<string> After { get; init; } = [];

    /// <summary>No step of the way: it comes up only sometimes, or after the last step.</summary>
    public bool Aside { get; init; }

    /// <summary>The game can show it to a player on another way too, so seeing it proves no ending.</summary>
    public bool Unsure { get; init; }
}
