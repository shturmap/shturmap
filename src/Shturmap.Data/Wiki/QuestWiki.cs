using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Shturmap.Data.Wiki;

/// <summary>A line of a raid brief and the wiki section it came from: its heading as the page shows it, and the anchor
/// the source mark opens the page at (docs/QUESTVIEW.md §9).</summary>
public sealed record RaidBriefLine(string Text, string Section, string Anchor)
{
    /// <summary>The maps the line tells of, by id; empty where it holds anywhere (§23).</summary>
    public IReadOnlyList<string> Maps { get; init; } = [];
}

/// <summary>
/// A quest's raid brief, one to fourteen lines written in the developer check from the quest's wiki page and shipped in
/// the corrections file under its licence (docs/QUESTVIEW.md §9, §11): the page and revision the lines were checked
/// against, its language and the licence its credit names.
/// </summary>
public sealed record RaidBrief(string Quest, string Language, long Page, long Revision, string Title, string Licence,
    IReadOnlyList<RaidBriefLine> Lines)
{
    /// <summary>How many lines at the end tell of other maps than the raid's: behind the details' fold (§23); 0 out of a raid.</summary>
    public int Elsewhere { get; init; }

    /// <summary>The quest's wiki page, where the brief came from.</summary>
    public Uri PageUrl => QuestWiki.PageUrl(Title);

    /// <summary>The wiki page at the line's section: where its source mark leads.</summary>
    public Uri SourceOf(RaidBriefLine line) => QuestWiki.PageUrl(Title, line.Anchor);
}

/// <summary>
/// One of the wiki's pictures of an objective's place, as the developer check reviewed it (docs/QUESTVIEW.md §10): the
/// quest, objective and place it belongs to, the quest page it is shown on (the Referer of its request), its file, the
/// file's own page, the file's uploader (the wiki names no author; owner, 2026-12-18, the credit "Picture: {uploader},
/// Escape from Tarkov Wiki · {licence}" linked to the file page) and licence, and its caption where the wiki gives one.
/// </summary>
public sealed partial record QuestPicture(string Quest, string Objective, string? Place, string Page, string File, Uri FilePage,
    string Uploader, string Licence, string? Caption)
{
    /// <summary>The map it was taken on, by id, where its page says so (§23).</summary>
    public string? Map { get; init; }

    /// <summary>The caption, or where it has none the file's name in words.</summary>
    public string Shown => Caption ?? Words(File["File:".Length..]);

    /// <summary>
    /// A file's name as words, so that it breaks between them: without its ending, a space for each underscore and before a
    /// number, and names written as one ("PopulationCensusThirdOffice.png") split at their capitals. A word with a single
    /// capital inside stays whole in a name that has spaces: "TerraGroup security post".
    /// </summary>
    public static string Words(string file)
    {
        var name = Ending().Replace(file, "").Replace('_', ' ').Trim();
        var spaced = name.Contains(' ');
        return string.Join(' ', name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(word =>
            Number().Replace(spaced && Humps().Count(word) < 2 ? word : Humps().Replace(word, " "), " ")));
    }

    [GeneratedRegex(@"\.(png|jpe?g|webp|gif)$", RegexOptions.IgnoreCase)]
    private static partial Regex Ending();

    [GeneratedRegex("(?<=[a-z])(?=[A-Z])|(?<=[A-Z0-9])(?=[A-Z][a-z])")]
    private static partial Regex Humps();

    [GeneratedRegex("(?<=[a-z])(?=[0-9])")]
    private static partial Regex Number();
}

/// <summary>The pictures of one objective's place, in the order the corrections file gives them.</summary>
public sealed record QuestPictureSet(string Quest, string Objective, string? Place, IReadOnlyList<QuestPicture> Pictures)
{
    /// <summary>The map the place is on, by id; null where neither its page nor the objective says one.</summary>
    public string? Map { get; init; }

    /// <summary>The words over the pictures where the objective's are of several places: the map, the place or both.</summary>
    public string? Head { get; init; }

    /// <summary>In a raid, on another map than it while the objective has pictures of its map: behind the details' fold (§23).</summary>
    public bool Elsewhere { get; init; }
}

/// <summary>
/// Reads the raid briefs and picture associations of the corrections file. A record without what its display needs
/// (a resolvable source for a brief line; a file page, uploader and licence for a picture) is left out on its own, never
/// completed here, and never stops the file's facts from applying.
/// </summary>
public static class QuestWiki
{
    public const string Host = "escapefromtarkov.fandom.com";

    /// <summary>In an objective's stead on the pictures of where a story chapter starts (§10).</summary>
    public const string Start = "start";

    /// <summary>A wiki page's address, with its section's anchor where given.</summary>
    public static Uri PageUrl(string title, string? anchor = null)
    {
        var path = Uri.EscapeDataString(title.Replace(' ', '_')).Replace("%2F", "/", StringComparison.Ordinal)
            .Replace("%3A", ":", StringComparison.Ordinal);
        var fragment = string.IsNullOrEmpty(anchor) ? "" : "#" + Uri.EscapeDataString(anchor.Replace(' ', '_'));
        return new Uri($"https://{Host}/wiki/{path}{fragment}");
    }

    /// <summary>Whether the address is a file's page on the wiki, over https.</summary>
    public static bool IsFilePage(Uri? uri) =>
        uri is { IsAbsoluteUri: true } && uri.Scheme == Uri.UriSchemeHttps && string.Equals(uri.IdnHost, Host, StringComparison.OrdinalIgnoreCase)
        && uri.AbsolutePath.StartsWith("/wiki/File:", StringComparison.Ordinal);

    public static IReadOnlyList<RaidBrief> ReadBriefs(JsonNode? node)
    {
        var briefs = new List<RaidBrief>();
        foreach (var entry in (node as JsonArray ?? []).OfType<JsonObject>())
        {
            if (Text(entry["quest"]) is not { } quest || Text(entry["lang"]) is not { } language || Number(entry["page"]) is not { } page
                || Number(entry["rev"]) is not { } rev || Text(entry["title"]) is not { } title || Text(entry["licence"]) is not { } licence)
                continue;
            var lines = (entry["lines"] as JsonArray ?? []).OfType<JsonObject>()
                .Select(l => Text(l["text"]) is { } text && Text(l["section"]) is { } section && Text(l["anchor"]) is { } anchor
                    && !anchor.Contains('#') ? new RaidBriefLine(text, section, anchor) { Maps = (l["maps"] as JsonArray ?? []).Select(Text).OfType<string>().ToList() } : null)
                .OfType<RaidBriefLine>().ToList();
            if (lines.Count > 0 && !briefs.Any(b => b.Quest == quest && b.Language == language))
                briefs.Add(new RaidBrief(quest, language, page, rev, title, licence, lines));
        }
        return briefs;
    }

    /// <param name="start">The pictures of where the chapters start: they have no objective.</param>
    public static IReadOnlyList<QuestPicture> ReadPictures(JsonNode? node, bool start = false)
    {
        var pictures = new List<QuestPicture>();
        foreach (var entry in (node as JsonArray ?? []).OfType<JsonObject>())
        {
            if (Text(entry["quest"]) is not { } quest || (start ? Start : Text(entry["objective"])) is not { } objective || Text(entry["page"]) is not { } page
                || Text(entry["file"]) is not { Length: > 5 } file || !file.StartsWith("File:", StringComparison.Ordinal)
                || !Uri.TryCreate(Text(entry["filePage"]), UriKind.Absolute, out var filePage) || !IsFilePage(filePage)
                || Text(entry["uploader"]) is not { } uploader || Text(entry["licence"]) is not { } licence)
                continue;
            var place = entry["place"] is null ? null : Text(entry["place"]);
            if (entry["place"] is not null && place is null)
                continue;
            pictures.Add(new QuestPicture(quest, objective, place, page, file, filePage, uploader, licence, Text(entry["caption"])) { Map = Text(entry["map"]) });
        }
        return pictures;
    }

    /// <summary>A quest's picture sets, by objective, map and place in the order their first picture comes.</summary>
    public static IReadOnlyList<QuestPictureSet> SetsOf(IEnumerable<QuestPicture> pictures, string quest) =>
        pictures.Where(p => p.Quest == quest).GroupBy(p => (p.Objective, p.Map, p.Place))
            .Select(g => new QuestPictureSet(quest, g.Key.Objective, g.Key.Place, g.ToList()) { Map = g.Key.Map }).ToList();

    /// <summary>The quest's brief in the language, else its English one (owner, 2026-12-13; docs/QUESTVIEW.md §11).</summary>
    public static RaidBrief? BriefOf(IEnumerable<RaidBrief> briefs, string quest, string language)
    {
        var all = briefs.Where(b => b.Quest == quest).ToList();
        return all.FirstOrDefault(b => b.Language == language) ?? all.FirstOrDefault(b => b.Language == "en");
    }

    private static string? Text(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<string>(out var s) && s.Trim().Length > 0 ? s.Trim() : null;

    private static long? Number(JsonNode? node) =>
        node is JsonValue v && v.TryGetValue<long>(out var n) && n > 0 ? n : null;
}
