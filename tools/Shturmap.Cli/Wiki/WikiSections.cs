using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Shturmap.Cli.WikiMaps;

namespace Shturmap.Cli.Wiki;

/// <summary>A section of a wiki page: its heading as shown, the anchor a link opens it at (a repeated heading's second is
/// "…_2"), the level-2 heading it stands under, the headings above it from the top, its own source up to the next
/// heading, and why it is none a player looks a place up in (<see cref="WikiLeftOut"/>), decided by its headings; null
/// for one that is read. <see cref="Exact"/> is the section as the page has it, for its fingerprint.</summary>
internal sealed record WikiSection(int Level, string Heading, string Anchor, string Root, IReadOnlyList<string> Above, string Body, string? LeftOut)
{
    /// <summary>The section's fingerprint: a review of it holds while this stays.</summary>
    public string Hash => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(Heading + "\n" + Regex.Replace(Body, @"\s+", " ").Trim())))[..12];
}

/// <summary>
/// Why something the wiki tells is not in the app's data: the closed list (docs/QUESTVIEW.md §23). The first are given by
/// rules; any may be given by a review, kept in the corrections file with the section's fingerprint.
/// </summary>
internal static class WikiLeftOut
{
    public const string Rewards = "rewards", Trivia = "trivia", Condition = "condition", Dialogue = "dialogue", Build = "build", Links = "links",
        Objective = "objective", Repeats = "repeats", Icon = "icon", Source = "source", Outside = "outside", Mode = "mode", Old = "old", Nothing = "nothing", Licence = "licence", Pictured = "pictured";

    /// <summary>Each reason and what it says.</summary>
    public static readonly IReadOnlyDictionary<string, string> All = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        [Rewards] = "what the quest gives, at its start or end",
        [Trivia] = "trivia",
        [Condition] = "who is given the quest, and when",
        [Dialogue] = "the trader's words, or the page's lead",
        [Build] = "an example of a weapon's build, or gear no objective asks for",
        [Links] = "links to other pages",
        [Objective] = "says no more than the objective does",
        [Repeats] = "another picture or section of the page shows or says the same",
        [Icon] = "an item's or an effect's picture, no place",
        [Source] = "where an item is bought, made, traded or carried; the app says so from its own data",
        [Outside] = "done outside a raid: a menu, a message, a wait",
        [Mode] = "another game mode",
        [Old] = "of an older version of the game or the quest",
        [Nothing] = "tells nothing of where or how",
        [Pictured] = "one of several spawns, told by its picture under its heading",
        [Licence] = "its file page names no uploader, or no licence to show it under",
    };
}

/// <summary>Reads a quest or story page's sections once for the raid briefs, the pictures and the check of what is left
/// out, so none of them passes over a section the others do not name.</summary>
internal static class WikiSections
{
    /// <summary>The page's sections in order, the words before the first heading as one of level 0 with no heading.</summary>
    public static List<WikiSection> Parse(string content)
    {
        content = Regex.Replace(content.ReplaceLineEndings("\n"), "<!--.*?-->", "", RegexOptions.Singleline);
        var headings = Regex.Matches(content, @"^(=+)\s*(.+?)\s*\1[ \t]*$", RegexOptions.Multiline).ToList();
        var found = new List<WikiSection> { new(0, "", "", "", [], content[..(headings.Count > 0 ? headings[0].Index : content.Length)], WikiLeftOut.Dialogue) };
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var above = new Stack<(int Level, string Heading, string? LeftOut)>();
        var root = "";
        for (var i = 0; i < headings.Count; i++)
        {
            var h = headings[i];
            var level = h.Groups[1].Value.Length;
            var name = WikiText.StripMarkup(h.Groups[2].Value);
            var occurrence = seen[name] = seen.GetValueOrDefault(name) + 1;
            if (level == 2)
                root = name;
            while (above.TryPeek(out var parent) && parent.Level >= level)
                above.Pop();
            var leftOut = above.TryPeek(out var over) && over.LeftOut is { } inherited ? inherited : ByHeading(name);
            var path = above.Reverse().Select(a => a.Heading).ToList();
            above.Push((level, name, leftOut));
            var end = i + 1 < headings.Count ? headings[i + 1].Index : content.Length;
            found.Add(new(level, name, name + (occurrence == 1 ? "" : "_" + occurrence.ToString(CultureInfo.InvariantCulture)), root, path,
                content[(h.Index + h.Length)..end], leftOut));
        }
        return found;
    }

    private static string? ByHeading(string heading) => heading.TrimEnd(':').ToLowerInvariant() switch
    {
        "rewards" or "reward" => WikiLeftOut.Rewards,
        "trivia" => WikiLeftOut.Trivia,
        "dialogue" or "failure dialogue" or "description" => WikiLeftOut.Dialogue,
        "build" or "builds" => WikiLeftOut.Build,
        "see also" => WikiLeftOut.Links,
        _ => null,
    };

    public static bool IsObjectives(string root) => root.Equals("Objectives", StringComparison.OrdinalIgnoreCase);

    public static bool IsRequirements(string root) => root.Equals("Requirements", StringComparison.OrdinalIgnoreCase);

    // Who gets the quest and when: no place. The rest of a Requirements section says what is done where to start it.
    private static readonly Regex Condition = new(@"^(this quest is (only|not) (obtainable|available)|must be level|reach loyalty level|scav karma|complete the quests?\b"
        + @"|this quest gets automatically)", RegexOptions.IgnoreCase);

    /// <summary>A section's lines that are read, its conditions dropped (<see cref="WikiLeftOut.Condition"/>), with the
    /// quests listed under one.</summary>
    public static string WithoutConditions(string body)
    {
        var kept = new List<string>();
        var under = 0;
        foreach (var line in body.Split('\n'))
        {
            var depth = line.TakeWhile(c => c == '*').Count();
            if (under > 0 && depth > under)
                continue;
            under = 0;
            if (Condition.IsMatch(WikiText.StripMarkup(line[depth..])))
                under = Math.Max(depth, 1);
            else
                kept.Add(line);
        }
        return string.Join('\n', kept);
    }

    /// <summary>The section's words, without its pictures, tables, templates, conditions and the page's links to other
    /// languages and categories; its bullets a line each, "• " before them.</summary>
    public static string Words(string body)
    {
        var text = Regex.Replace(Prose(body), @"\[\[\s*(?:file|image|category|[a-z]{2,3}(?:-[a-z]+)?)\s*:(?:[^\[\]]|\[\[[^\]]*\]\])*\]\]", "", RegexOptions.IgnoreCase);
        for (var before = ""; before != text;)
            (before, text) = (text, Regex.Replace(text, @"\{\{[^{}]*\}\}", ""));
        return string.Join('\n', WithoutConditions(text).Split('\n').Select(l => l.TrimStart('*', '#', ':') is var bare && bare.Length < l.Length
            ? "• " + WikiText.StripMarkup(bare) : WikiText.StripMarkup(l)).Where(l => l.Trim(' ', '•', '\t').Length > 0));
    }

    /// <summary>The section's source without its pictures' galleries and its tables, its links kept.</summary>
    public static string Prose(string body) => Regex.Replace(Regex.Replace(body, @"<gallery[^>]*>.*?</gallery>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase),
        @"\{\|.*?\n\|\}", "", RegexOptions.Singleline);

    /// <summary>
    /// The section's pictures in their order, each file once with all its captions: its galleries' and those set among
    /// its words, outside tables and not an icon (<see cref="IsIcon"/>). Each knows the map it was taken on and its place
    /// there where the section says so: the map its caption names, else the nearest bullet or paragraph above it, else the
    /// headings from the nearest up, else the only map the section's words name.
    /// </summary>
    public static List<GalleryPicture> Pictures(WikiSection section, WikiMapNames? maps = null)
    {
        var body = Regex.Replace(section.Body, @"\{\|.*?\n\|\}", m => new string(' ', m.Length), RegexOptions.Singleline);
        var found = new List<(int At, GalleryPicture Picture)>();
        foreach (Match g in Regex.Matches(body, @"<gallery[^>]*>.*?</gallery>", RegexOptions.Singleline | RegexOptions.IgnoreCase))
            found.AddRange(WikiGallery.Pictures(g.Value).Select(p => (g.Index, p)));
        var outside = Regex.Replace(body, @"<gallery[^>]*>.*?</gallery>", m => new string(' ', m.Length), RegexOptions.Singleline | RegexOptions.IgnoreCase);
        foreach (Match m in Regex.Matches(outside, @"\[\[\s*(?:file|image)\s*:(?<name>[^\|\]]+)(?<rest>(?:\|(?:[^\[\]]|\[\[[^\]]*\]\])*)?)\]\]", RegexOptions.IgnoreCase))
        {
            var options = m.Groups["rest"].Value.Split('|', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (IsIcon(m.Groups["name"].Value, options))
                continue;
            var caption = options.LastOrDefault(o => !Regex.IsMatch(o, @"^(\d+x?\d*px|x\d+px|thumb|frame|frameless|border|left|right|center|centre|none|(link|alt|class|page|lang)=.*)$", RegexOptions.IgnoreCase)) ?? "";
            found.Add((m.Index, new GalleryPicture(WikiGallery.Normalise(m.Groups["name"].Value), caption)));
        }
        var only = maps?.In(Prose(section.Body)) is { Count: 1 } one ? one[0] : null;
        return found.OrderBy(f => f.At).GroupBy(f => f.Picture.File).Select(g =>
        {
            var captions = g.Select(f => WikiText.StripMarkup(f.Picture.Caption)).Where(c => c.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
            var first = g.First();
            // One caption stays as the page writes it.
            var picture = first.Picture with { Caption = captions.Count > 1 ? string.Join("; ", captions) : g.Select(f => f.Picture.Caption).FirstOrDefault(c => c.Length > 0) ?? "" };
            if (maps is null)
                return picture;
            var headings = section.Above.Append(section.Heading).Reverse().ToList();
            return picture with
            {
                Map = One(maps, string.Join(' ', captions)) ?? One(maps, Before(outside, first.At)) ?? headings.Select(h => One(maps, h)).FirstOrDefault(m => m is not null) ?? only,
            };
        }).ToList();

        static string? One(WikiMapNames maps, string text) => maps.In(text) is { Count: 1 } found ? found[0] : null;
    }

    // The bullet or paragraph right above a gallery: the last line with words before it.
    private static string Before(string body, int at) => body[..at].Split('\n').Reverse()
        .FirstOrDefault(l => WikiText.StripMarkup(Regex.Replace(l, @"\[\[\s*(?:file|image)\s*:[^\]]*\]\]", "", RegexOptions.IgnoreCase)).Length > 0) ?? "";

    /// <summary>An item's or an effect's icon set among a page's words: named one, or no wider than a line's height or two.</summary>
    public static bool IsIcon(string name, IReadOnlyList<string> options) => Regex.IsMatch(name, @"\bicon\b", RegexOptions.IgnoreCase)
        || options.Select(o => Regex.Match(o, @"^(\d*)(?:x(\d+))?px$", RegexOptions.IgnoreCase)).Any(m => m.Success
            && int.TryParse(m.Groups[1].Value.Length > 0 ? m.Groups[1].Value : m.Groups[2].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var size) && size <= 150);

    /// <summary>The sections of the same page a section's words send the reader to ("See [[Page#Requirements|…]]").</summary>
    public static IEnumerable<string> SentTo(WikiSection section, string title) =>
        Regex.Matches(section.Body, @"\bsee\b[^\n]{0,40}?\[\[(?<page>[^\]\|#]*)#(?<anchor>[^\]\|]+)", RegexOptions.IgnoreCase)
            .Where(m => m.Groups["page"].Value.Trim() is "" || WikiText.Title(m.Groups["page"].Value).Equals(title, StringComparison.OrdinalIgnoreCase))
            .Select(m => WikiText.Title(m.Groups["anchor"].Value));

    /// <summary>A page's text with its own templates put in where it takes them in: those named after the page.</summary>
    public static string Expand(string content, IReadOnlyDictionary<string, string> templates) =>
        TemplateLine.Replace(content.ReplaceLineEndings("\n"), m => templates.GetValueOrDefault("Template:" + WikiText.Title(m.Groups[1].Value)) ?? m.Value);

    /// <summary>The titles of the templates a page takes in on lines of their own and that are named after it: a guide kept
    /// in parts.</summary>
    public static List<string> OwnTemplates(string title, string content) => TemplateLine.Matches(content.ReplaceLineEndings("\n"))
        .Select(m => WikiText.Title(m.Groups[1].Value)).Where(t => t.StartsWith(title + " ", StringComparison.OrdinalIgnoreCase))
        .Select(t => "Template:" + t).Distinct(StringComparer.Ordinal).ToList();

    private static readonly Regex TemplateLine = new(@"^[ \t]*\{\{([^|{}\n]+)\}\}[ \t]*$", RegexOptions.Multiline);
}

/// <summary>The game's maps by the names the wiki's words give them, each once: its page's title, with or without "The".
/// "Terminal" and "Icebreaker" are also words for a building and a ship, so they count only as a link, on their own or over a colon.</summary>
internal sealed class WikiMapNames
{
    private readonly List<(string Title, Regex Pattern)> _names;

    /// <param name="titles">Map id to the map's wiki title, as <see cref="Catalogue.MapTitles"/> gives them.</param>
    public WikiMapNames(IReadOnlyDictionary<string, string> titles)
    {
        Ids = titles.OrderBy(t => t.Key, StringComparer.Ordinal).GroupBy(t => t.Value, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<string>)[.. g.Select(t => t.Key)], StringComparer.OrdinalIgnoreCase);
        _names = Ids.Keys.Select(t =>
        {
            var bare = t.StartsWith("The ", StringComparison.Ordinal) ? "(?:The |the )" + (t.Length > 7 ? "?" : "") + Regex.Escape(t[4..])
                : t.Equals("Streets of Tarkov", StringComparison.Ordinal) ? "Streets(?: of Tarkov)?" : Regex.Escape(t);
            return (t, new Regex($@"(?<![\p{{L}}\d])(?:{bare})(?![\p{{L}}\d]|'s [A-Z])"));
        }).ToList();
    }

    /// <summary>Every id of a wiki title (Factory's day and night).</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Ids { get; }

    /// <summary>The first id of a title: the map itself, not one of its variants.</summary>
    public string IdOf(string title) => Ids[title][0];

    /// <summary>The titles of the maps a text names, in the order they come; from its links where it has links to maps.</summary>
    public List<string> In(string text)
    {
        var linked = WikiText.Links(text).Select(l => _names.FirstOrDefault(n => n.Title.Equals(l.Target, StringComparison.OrdinalIgnoreCase)).Title)
            .OfType<string>().Distinct(StringComparer.Ordinal).ToList();
        if (linked.Count > 0)
            return linked;
        var words = WikiText.StripMarkup(text);
        return _names.Select(n => (n.Title, Match: n.Pattern.Match(words))).Where(n => n.Match.Success
                && (n.Title is not ("Terminal" or "Icebreaker") || words.Trim(' ', '•', '.', ':') == n.Title || Regex.IsMatch(words, $@"\bon (?:the )?{n.Title}|\b{n.Title}:")))
            .OrderBy(n => n.Match.Index).Select(n => n.Title).ToList();
    }
}
