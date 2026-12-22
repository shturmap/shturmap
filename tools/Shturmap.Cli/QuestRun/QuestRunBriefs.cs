using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;

namespace Shturmap.Cli.QuestRun;

/// <summary>
/// The raid briefs (docs/QUESTVIEW.md §9, DESIGN.md §3): two or three short lines per quest, where exactly, what to
/// bring and the catch, written by a model from the quest's wiki page through the judgement queue (a brief question),
/// never by the player app. The question gives the page's Requirements, Objectives, Guide and Notes sections, each by its heading;
/// an answer is the lines, each naming the section it came from, or none. Each line is checked against its section
/// (<see cref="Problem"/>) at the import and again for the draft: a line whose section is not the question's, or that
/// names a number or a proper name its section, the quest's name, its objectives and its keys and items do not hold,
/// fails it. The question names the keys and items the quest requires (tarkov.dev's keys, the page's item table: names
/// and counts only), so a brief can name what to bring. A new revision of the page is a new question.
/// </summary>
internal static partial class QuestRunBriefs
{
    private static readonly string[] Read = ["Requirements", "Objectives", "Guide", "Notes"];

    /// <summary>A section is cut to this many characters for the question.</summary>
    public const int SectionLength = 2500;

    /// <summary>A page is asked about when a section beside its objectives has this many characters.</summary>
    public const int MinSection = 40;

    public const int MinLines = 1, MaxLines = 3, MostLines = 14, MaxLineLength = 160;

    /// <summary>The most lines a brief may have: <see cref="MaxLines"/>, and more where the page tells of several places, a
    /// line for each section, bullet or longer stretch beyond them (one of these locations, a spawn list by map), up to <see cref="MostLines"/>.</summary>
    internal static int LinesFor(JsonObject input) => Math.Clamp((input["sections"] as JsonArray ?? []).OfType<JsonObject>()
        .Where(s => !WikiSections.IsObjectives(s["section"]!.GetValue<string>())).Sum(s => 1 + Math.Max(s["text"]!.GetValue<string>().Count(c => c == '•'), s["text"]!.GetValue<string>().Length / MaxLineLength)) + MinLines + 1, MaxLines, MostLines);

    // A number whole: a leading point (".338") and thousands separators or decimals ("1,000,000", "2.5") included.
    [GeneratedRegex(@"(?:(?<![\d.,])\.)?\d+(?:[.,]\d+)*")]
    private static partial Regex Number();

    [GeneratedRegex(@"\b[A-Z][\p{L}\d'\-]{2,}")]
    private static partial Regex Name();

    /// <summary>The page's Objectives, Guide and Notes sections and their sub-sections, and what its Requirements say is
    /// done where (no condition of who gets the quest), each by its heading (the source
    /// mark's anchor) with its text, markup, pictures, tables and comments taken out.</summary>
    public static List<(string Section, string Text)> Sections(string content)
    {
        content = content.ReplaceLineEndings("\n");
        var headings = Regex.Matches(content, @"^(=+)\s*(.+?)\s*\1[ \t]*$", RegexOptions.Multiline).ToList();
        var found = new List<(string, string)>();
        string? top = null;
        for (var i = 0; i < headings.Count; i++)
        {
            var h = headings[i];
            var name = WikiText.StripMarkup(h.Groups[2].Value);
            if (h.Groups[1].Value.Length == 2)
                top = name;
            if (top is null || !Read.Contains(top, StringComparer.OrdinalIgnoreCase))
                continue;
            var end = i + 1 < headings.Count ? headings[i + 1].Index : content.Length;
            var body = content[(h.Index + h.Length)..end];
            var text = SectionText(WikiSections.IsRequirements(top) ? WikiSections.WithoutConditions(body) : body);
            if (text.Length >= 20)
                found.Add((name, text));
        }
        return found;
    }

    internal static string SectionText(string text)
    {
        text = Regex.Replace(text, "<!--.*?-->", "", RegexOptions.Singleline);
        text = Regex.Replace(text, @"<gallery[^>]*>.*?</gallery>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\{\|.*?\n\|\}", "", RegexOptions.Singleline);
        text = Regex.Replace(text, @"\[\[\s*(?:file|image)\s*:[^\]]*\]\]", "", RegexOptions.IgnoreCase);
        for (var before = ""; before != text;)
            (before, text) = (text, Regex.Replace(text, @"\{\{[^{}]*\}\}", ""));
        text = WikiText.StripMarkup(text.Replace("\n*", "\n• "));
        return text.Length > SectionLength ? text[..SectionLength] : text;
    }

    /// <summary>The quest's brief question, or null where its page has no guide to brief from.</summary>
    public static Judgement? Question(WikiQuest quest)
    {
        var sections = quest.BriefSections ?? Sections(quest.Content);
        if (quest.Ours || !sections.Any(s => !s.Section.Equals("Objectives", StringComparison.OrdinalIgnoreCase) && s.Text.Length >= MinSection))
            return null;
        var input = new JsonObject
        {
            ["quest"] = quest.Name, ["trader"] = quest.Trader, ["page"] = quest.Title, ["rev"] = quest.Rev,
            ["objectives"] = new JsonArray([.. quest.Steps.Select(s => (JsonNode)s)]),
            ["sections"] = new JsonArray([.. sections.Select(s => (JsonNode)new JsonObject { ["section"] = s.Section, ["text"] = s.Text })]),
        };
        if (quest.Keys.Count > 0)
            input["keys"] = new JsonArray([.. quest.Keys.Select(k => (JsonNode)k)]);
        if (quest.Items.Count > 0)
            input["items"] = new JsonArray([.. quest.Items.Select(i => (JsonNode)new JsonObject { ["name"] = i.Name, ["count"] = i.Count })]);
        return QuestRunJudge.Make(QuestRunJudge.BriefJudgement, quest.Id, quest.Page.ToString(System.Globalization.CultureInfo.InvariantCulture), input, []);
    }

    /// <summary>Known brief questions for the models' check: a quest whose page has no section but Objectives (so it is
    /// never asked), each of whose bullet lines (and nothing else) repeats the words of one of the quest's objectives (<see cref="QuestRunStory.TextKey"/>).
    /// The page gives nothing beyond the objectives: the answer is none. The question has the form an asked one has.</summary>
    public static IEnumerable<KnownJudgement> Known(IEnumerable<WikiQuest> quests)
    {
        foreach (var quest in quests)
        {
            if (!quest.OnlyObjectives || Question(quest) is not null
                || (quest.BriefSections ?? Sections(quest.Content)) is not [{ Section: "Objectives", Text: var text } only])
                continue;
            var steps = quest.Steps.Select(QuestRunStory.TextKey).ToHashSet(StringComparer.Ordinal);
            var lines = text.Split('•').Select(l => l.Trim()).Where(l => l.Length > 0).ToList();
            if (lines.Count == 0 || !lines.All(l => steps.Contains(QuestRunStory.TextKey(l))))
                continue;
            var input = new JsonObject
            {
                ["quest"] = quest.Name, ["trader"] = quest.Trader, ["page"] = quest.Title, ["rev"] = quest.Rev,
                ["objectives"] = new JsonArray([.. quest.Steps.Select(s => (JsonNode)s)]),
                ["sections"] = new JsonArray(new JsonObject { ["section"] = only.Section, ["text"] = only.Text }),
            };
            yield return new KnownJudgement(QuestRunJudge.Make(QuestRunJudge.BriefJudgement, quest.Id,
                quest.Page.ToString(System.Globalization.CultureInfo.InvariantCulture), input, []), "none");
        }
    }

    /// <summary>Why a brief answer fails, or null: its lines' count and length, each line's section one of the
    /// question's, and each number and proper name in a line held by that section, the quest's name, its objectives or
    /// its keys and items with their counts. A name's possessive ("Reserve's") or plural s ("PMCs") is held where the name is.</summary>
    public static string? Problem(JsonObject input, JsonNode answer)
    {
        if (answer is not JsonObject brief || brief["lines"] is not JsonArray lines)
            return "a brief answer is an object with lines, or none or unsure";
        if (lines.Count < MinLines || lines.Count > LinesFor(input))
            return $"a brief has {MinLines} to {LinesFor(input)} lines";
        var sections = (input["sections"] as JsonArray ?? []).OfType<JsonObject>()
            .ToDictionary(s => s["section"]!.GetValue<string>(), s => s["text"]!.GetValue<string>(), StringComparer.Ordinal);
        var also = string.Join(" ", (input["objectives"] as JsonArray ?? []).Select(o => o?.GetValue<string>()).Append(input["quest"]?.GetValue<string>())
            .Concat((input["keys"] as JsonArray ?? []).Select(k => k?.GetValue<string>()))
            .Concat((input["items"] as JsonArray ?? []).Select(i => $"{i?["name"]?.GetValue<string>()} {i?["count"]?.ToJsonString()}")));
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i] is not JsonObject line || line["text"] is not JsonValue t || !t.TryGetValue<string>(out var text)
                || line["section"] is not JsonValue s || !s.TryGetValue<string>(out var section))
                return $"line {i + 1} needs text and section";
            text = text.Trim();
            if (text.Length is < 10 or > MaxLineLength || text.Contains('\n'))
                return $"line {i + 1} must be one line of 10 to {MaxLineLength} characters";
            if (!sections.TryGetValue(section, out var source))
                return $"line {i + 1}: {section} is not one of the question's sections";
            var held = section + " " + source + " " + also;
            foreach (Match n in Number().Matches(text))
                if (!Regex.IsMatch(held, @"(?<![\d.,])" + Regex.Escape(n.Value) + @"(?![\d]|[.,]\d)"))
                    return $"line {i + 1}: {n.Value} is not in {section}";
            foreach (Match n in Name().Matches(text))
            {
                var start = n.Index == 0 || Regex.IsMatch(text[..n.Index], @"[.:;!?]\s*$|^\W*$");
                var bare = Regex.Replace(n.Value, "'s?$", "");
                if (!start && !held.Contains(bare, StringComparison.OrdinalIgnoreCase)
                    && !(bare.EndsWith('s') && bare.Length > 3 && held.Contains(bare[..^1], StringComparison.OrdinalIgnoreCase))
                    && !(bare.Contains('-') && bare.Split('-').Any(part => part.Length > 3 && held.Contains(part, StringComparison.OrdinalIgnoreCase))))
                    return $"line {i + 1}: {n.Value} is not in {section}";
            }
        }
        return null;
    }

    /// <summary>Asks the brief questions; the draft's brief records of the answers that pass <see cref="Problem"/>,
    /// under the site's licence, by quest.</summary>
    public static List<JsonObject> Records(IEnumerable<WikiQuest> quests, JudgementBook book, string? site, WikiMapNames? maps = null)
    {
        var records = new List<JsonObject>();
        foreach (var quest in quests)
        {
            if (Question(quest) is not { } question || book.Ask(question)?.Answer is not JsonObject answer || site is null
                || Problem(question.Input, answer) is not null)
                continue;
            var sections = quest.Scope ?? (maps is null ? [] : WikiSections.Parse(quest.Content));
            records.Add(new JsonObject
            {
                ["quest"] = quest.Id, ["lang"] = "en", ["page"] = quest.Page, ["rev"] = quest.Rev, ["title"] = quest.Title, ["licence"] = site,
                ["lines"] = new JsonArray([.. answer["lines"]!.AsArray().OfType<JsonObject>().Select(l => (JsonNode)new JsonObject
                {
                    ["text"] = l["text"]!.GetValue<string>().Trim(), ["section"] = l["section"]!.GetValue<string>(), ["anchor"] = l["section"]!.GetValue<string>(),
                }).Select(l => WithMaps((JsonObject)l!, sections, maps))]),
            });
        }
        return records;
    }

    /// <summary>
    /// Takes the maps of the published file's brief lines over where the quest, the section and the words are still the
    /// same: they were put right by reading, and a name in a line isn't always its place ("the transit to Woods" is on
    /// Reserve; build ruling, 2026-12-22). A new or reworded line keeps the ones found for it.
    /// </summary>
    /// <param name="published">The published corrections file; null outside a checkout.</param>
    public static void KeepMaps(IEnumerable<JsonObject> briefs, string? published)
    {
        static string Key(JsonObject brief, JsonObject line) => string.Join('\n', brief["quest"], brief["lang"], line["anchor"], line["text"]);
        static IEnumerable<JsonObject> Lines(JsonObject brief) => (brief["lines"] as JsonArray ?? []).OfType<JsonObject>();
        if (published is null)
            return;
        var had = (JsonNode.Parse(published)?["briefs"] as JsonArray ?? []).OfType<JsonObject>().SelectMany(b => Lines(b).Select(l => (Key: Key(b, l), Line: l)))
            .DistinctBy(x => x.Key).ToDictionary(x => x.Key, x => x.Line["maps"], StringComparer.Ordinal);
        foreach (var brief in briefs)
            foreach (var line in Lines(brief))
                if (had.TryGetValue(Key(brief, line), out var maps))
                {
                    line.Remove("maps");
                    if (maps is not null)
                        line["maps"] = maps.DeepClone();
                }
    }

    /// <summary>A line with the maps it tells of, by id: those its words name, else those of the headings over it. A line
    /// with none is told on every map.</summary>
    private static JsonNode WithMaps(JsonObject line, IReadOnlyList<WikiSection> sections, WikiMapNames? maps)
    {
        if (maps is null)
            return line;
        var named = maps.In(line["text"]!.GetValue<string>());
        if (named.Count == 0 && sections.FirstOrDefault(s => s.Anchor == line["anchor"]!.GetValue<string>()) is { } section)
            named = section.Above.Append(section.Heading).Reverse().Select(maps.In).FirstOrDefault(m => m.Count > 0) ?? [];
        if (named.Count > 0)
            line["maps"] = new JsonArray([.. named.Select(m => (JsonNode)maps.IdOf(m))]);
        return line;
    }
}
