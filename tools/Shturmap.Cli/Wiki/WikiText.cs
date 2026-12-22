using System.Text.RegularExpressions;

namespace Shturmap.Cli.Wiki;

/// <summary>A link in wikitext: the page it goes to, in the wiki's own spelling of a title (spaces, first letter
/// upper case), and the words shown for it.</summary>
internal sealed record WikiLink(string Target, string Shown);

/// <summary>A prerequisite as a quest page's infobox gives it under "previous": plain [[X]] means X completed,
/// "Accept [[X]]" means X started, "Fail [[X]]" means X failed.</summary>
internal sealed record WikiPrerequisite(string Title, bool Started, bool Failed = false)
{
    public string State => Failed ? "failed" : Started ? "started" : "completed";
}

/// <summary>A bullet under ==Objectives==: its depth (1 for "*", 2 for "**"), whether it is optional, the links in it
/// and the line without markup (kept only in memory, to read numbers and a few words from).</summary>
/// <summary>An objective line; Heading is the plain text of the sub-heading it stands under, if any (a story chapter's
/// branch, "If you refuse …").</summary>
internal sealed record WikiObjectiveLine(int Depth, bool Optional, IReadOnlyList<WikiLink> Links, string Plain, string? Heading = null);

/// <summary>A row of a "Related Quest Items" table: the items (several where the row or OR rows give alternatives),
/// the amount, the requirement's words ("Handover item", "Required") and found in raid (null where the table has no
/// such column or says N/A).</summary>
internal sealed record WikiItemRow(IReadOnlyList<WikiLink> Items, int? Amount, string Requirement, bool? FoundInRaid);

/// <summary>What one quest page's source says, as short facts.</summary>
internal sealed record WikiQuestPage(
    IReadOnlyDictionary<string, string> Infobox,
    IReadOnlyList<WikiPrerequisite> Previous,
    bool PreviousHasAlternatives,
    IReadOnlyList<string> LeadsTo,
    IReadOnlyList<string> Location,
    int? LoyaltyLevel,
    int? LoyaltyQuests,
    int? MinLevel,
    bool? Kappa,
    bool? Lightkeeper,
    bool Historical,
    IReadOnlyList<WikiObjectiveLine> Objectives,
    IReadOnlyList<WikiItemRow> Items,
    IReadOnlyList<string> Problems);

/// <summary>
/// Reads a quest page's wikitext from the Escape from Tarkov wiki (the developer's wiki-check): the infobox, the
/// objectives' bullets, the requirements' "Must be level N" and the "Related Quest Items" table. The page is
/// untrusted data: nothing of it runs, and only short values (titles, numbers, yes or no) leave this class.
/// </summary>
internal static partial class WikiText
{
    public static WikiQuestPage Read(string source)
    {
        source = source.ReplaceLineEndings("\n");
        var problems = new List<string>();
        var infobox = Infobox(source, "Infobox quest");
        if (infobox is null)
            problems.Add("no quest infobox");
        infobox ??= new Dictionary<string, string>();
        var (previous, alternatives) = Prerequisites(infobox.GetValueOrDefault("previous") ?? "");
        var objectives = ObjectiveLines(Section(source, "Objectives") ?? "");
        if (Section(source, "Objectives") is null)
            problems.Add("no Objectives section");
        var items = ItemTables(source, problems);
        return new WikiQuestPage(
            infobox,
            previous,
            alternatives,
            LeadsTo(infobox.GetValueOrDefault("leads to") ?? ""),
            Links(infobox.GetValueOrDefault("location") ?? "").Select(l => l.Target).Distinct().ToList(),
            FirstNumber(infobox.GetValueOrDefault("LL requirement")),
            FirstNumber(infobox.GetValueOrDefault("LL quests")),
            MinLevel(Section(source, "Requirements")),
            YesNo(infobox.GetValueOrDefault("reqkappa")),
            infobox.FirstOrDefault(f => f.Key.Contains("lightkeeper", StringComparison.OrdinalIgnoreCase)) is { Key: not null } lk ? YesNo(lk.Value) : null,
            source.Contains("{{Historical content", StringComparison.OrdinalIgnoreCase),
            objectives,
            items,
            problems);
    }

    // ---- infobox ----

    /// <summary>The fields of the first {{<paramref name="template"/> …}} in the source, by name as written (trimmed);
    /// null without one. Fields are split at a "|" that starts a line, outside nested links and templates.</summary>
    public static Dictionary<string, string>? Infobox(string source, string template)
    {
        source = source.ReplaceLineEndings("\n");
        var start = source.IndexOf("{{" + template, StringComparison.OrdinalIgnoreCase);
        if (start < 0)
            return null;
        var end = Closing(source, start);
        if (end < 0)
            return null;
        var body = source[(start + 2 + template.Length)..end];
        var fields = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var part in SplitTopLevel(body, '|'))
        {
            var eq = part.IndexOf('=');
            if (eq <= 0)
                continue;
            var name = part[..eq].Trim();
            if (name.Length > 0)
                fields[name] = part[(eq + 1)..].Trim();
        }
        return fields;
    }

    // The index of the "}}" that closes the "{{" at start; -1 if none.
    private static int Closing(string s, int start)
    {
        var depth = 0;
        for (var i = start; i < s.Length - 1; i++)
        {
            if (s[i] == '{' && s[i + 1] == '{')
            {
                depth++;
                i++;
            }
            else if (s[i] == '}' && s[i + 1] == '}')
            {
                depth--;
                if (depth == 0)
                    return i;
                i++;
            }
        }
        return -1;
    }

    // Splits at a separator that is outside [[ ]] and {{ }}.
    private static List<string> SplitTopLevel(string s, char separator)
    {
        var parts = new List<string>();
        var (links, templates, from) = (0, 0, 0);
        for (var i = 0; i < s.Length; i++)
        {
            if (i + 1 < s.Length && s[i] == '[' && s[i + 1] == '[') { links++; i++; continue; }
            if (i + 1 < s.Length && s[i] == ']' && s[i + 1] == ']') { links = Math.Max(0, links - 1); i++; continue; }
            if (i + 1 < s.Length && s[i] == '{' && s[i + 1] == '{') { templates++; i++; continue; }
            if (i + 1 < s.Length && s[i] == '}' && s[i + 1] == '}') { templates = Math.Max(0, templates - 1); i++; continue; }
            if (s[i] == separator && links == 0 && templates == 0)
            {
                parts.Add(s[from..i]);
                from = i + 1;
            }
        }
        parts.Add(s[from..]);
        return parts;
    }

    /// <summary>"previous": each link, started where "Accept" stands before it in its part (parts are split at
    /// &lt;br/&gt;, line breaks and commas); alternatives where a part is the word "or".</summary>
    public static (List<WikiPrerequisite> Prerequisites, bool Alternatives) Prerequisites(string value)
    {
        var list = new List<WikiPrerequisite>();
        var alternatives = false;
        foreach (var part in Parts(value))
        {
            if (Regex.IsMatch(StripMarkup(part), @"^\s*or\s*$", RegexOptions.IgnoreCase))
            {
                alternatives = true;
                continue;
            }
            var at = 0;
            foreach (Match m in LinkPattern().Matches(part))
            {
                if (Link(m) is not { } link)
                    continue;
                var before = part[at..m.Index];
                if (Regex.IsMatch(before, @"\bor\b", RegexOptions.IgnoreCase))
                    alternatives = true;
                list.Add(new WikiPrerequisite(link.Target, Regex.IsMatch(before, @"\baccept", RegexOptions.IgnoreCase),
                    Regex.IsMatch(before, @"\bfail", RegexOptions.IgnoreCase)));
                at = m.Index + m.Length;
            }
        }
        return (list, alternatives);
    }

    /// <summary>"leads to": each link, but not one a condition names ("If failed [[X]]:" before the quest it leads to).</summary>
    public static List<string> LeadsTo(string value) =>
        Parts(value).SelectMany(part => LinkPattern().Matches(part)
                .Where(m => !Regex.IsMatch(part[..m.Index], @"\bif\b", RegexOptions.IgnoreCase))
                .Select(Link).OfType<WikiLink>())
            .Select(l => l.Target).Distinct().ToList();

    private static IEnumerable<string> Parts(string value) =>
        BreakPattern().Split(value).SelectMany(p => p.Split('\n', ','));

    // ---- links and words ----

    /// <summary>The links in a piece of wikitext, without files, categories and other-language links.</summary>
    public static List<WikiLink> Links(string text) =>
        LinkPattern().Matches(text).Select(Link).OfType<WikiLink>().ToList();

    private static WikiLink? Link(Match m)
    {
        var target = Title(m.Groups["target"].Value);
        if (target.Length == 0 || target.Contains(':'))
            return null; // File:, Category:, de:, …
        var shown = m.Groups["shown"].Success ? m.Groups["shown"].Value.Trim() : target;
        return new WikiLink(target, shown);
    }

    /// <summary>A title as the wiki spells it: underscores as spaces, no surrounding or doubled spaces, the first
    /// letter in upper case (the wiki doesn't tell "x" and "X" apart there).</summary>
    public static string Title(string raw)
    {
        var t = Regex.Replace(raw.Replace('_', ' '), @"\s+", " ").Trim();
        return t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..];
    }

    /// <summary>The text as shown: links as their words, templates, tags, bold and italics marks dropped.</summary>
    public static string StripMarkup(string text)
    {
        var s = LinkPattern().Replace(text, m => Link(m)?.Shown ?? "");
        s = Regex.Replace(s, @"\[\[[^\]]*\]\]", ""); // files left over
        s = Regex.Replace(s, @"\{\{[^{}]*\}\}", "");
        s = Regex.Replace(s, @"<[^>]+>", " ");
        s = s.Replace("'''", "").Replace("''", "");
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    public static int? FirstNumber(string? text) =>
        text is not null && Regex.Match(StripMarkup(text).Replace(",", ""), @"\d+") is { Success: true } m ? int.Parse(m.Value) : null;

    public static bool? YesNo(string? text) => StripMarkup(text ?? "").ToLowerInvariant() switch
    {
        "yes" => true,
        "no" => false,
        _ => null,
    };

    // ---- sections ----

    /// <summary>The body of the level-2 section with this heading (case ignored), up to the next level-2 heading;
    /// null without one. Level-3 headings stay inside.</summary>
    public static string? Section(string source, string heading)
    {
        source = source.ReplaceLineEndings("\n");
        var m = Regex.Match(source, @"^==\s*" + Regex.Escape(heading) + @"\s*==[ \t]*$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        if (!m.Success)
            return null;
        var rest = source[(m.Index + m.Length)..];
        var next = Regex.Match(rest, @"^==[^=].*?[^=]==[ \t]*$", RegexOptions.Multiline);
        return next.Success ? rest[..next.Index] : rest;
    }

    /// <summary>The files a section shows as pictures, in order, each once: [[File:…]] and [[Image:…]] links and the
    /// entries of a &lt;gallery&gt;, outside comments, templates and tables (an items table's icons are no picture of
    /// the quest), as the developer view's review window shows them (Dev\Review\WikiReadable). Titles as
    /// <see cref="FileTitle"/> spells them.</summary>
    public static List<string> FileRefs(string? section)
    {
        var refs = new List<string>();
        if (section is null)
            return refs;
        // As the review window reads a section: comments, templates (nested) and tables show no picture.
        var text = Regex.Replace(section, "<!--.*?-->", "", RegexOptions.Singleline);
        for (var before = ""; before != text;)
            (before, text) = (text, Regex.Replace(text, @"\{\{[^{}]*\}\}", ""));
        text = Regex.Replace(text, @"\{\|.*?\n\|\}", "", RegexOptions.Singleline);
        text = Regex.Replace(text, @"<gallery[^>]*>(?<body>.*?)</gallery>", m =>
        {
            foreach (var line in m.Groups["body"].Value.Split('\n'))
                if (SplitTopLevel(line.Trim(), '|')[0].Trim() is { Length: > 0 } name)
                    refs.Add(FileTitle(Regex.Replace(name, @"^(?:file|image)\s*:", "", RegexOptions.IgnoreCase)));
            return "";
        }, RegexOptions.Singleline | RegexOptions.IgnoreCase);
        foreach (Match m in Regex.Matches(text, @"\[\[\s*(?:file|image)\s*:(?<name>[^\|\]]+)", RegexOptions.IgnoreCase))
            refs.Add(FileTitle(m.Groups["name"].Value));
        return refs.Where(r => r.Length > "File:".Length).Distinct().ToList();
    }

    /// <summary>A file's title as the wiki spells it: "File:" and the name as <see cref="Title"/> spells a title.</summary>
    public static string FileTitle(string name) => "File:" + Title(name);

    public static List<WikiObjectiveLine> ObjectiveLines(string section)
    {
        var lines = new List<WikiObjectiveLine>();
        string? heading = null;
        foreach (var l in section.ReplaceLineEndings("\n").Split('\n').Select(l => l.TrimEnd()))
        {
            if (Regex.Match(l, @"^(={3,})(.+?)\1$") is { Success: true } h)
                heading = StripMarkup(h.Groups[2].Value).Trim() is { Length: > 0 } text ? text : null;
            if (!l.StartsWith('*'))
                continue;
            var depth = l.TakeWhile(c => c == '*').Count();
            var body = l[depth..];
            var plain = StripMarkup(body);
            lines.Add(new WikiObjectiveLine(depth, Regex.IsMatch(plain, @"^\(?\s*optional\s*\)", RegexOptions.IgnoreCase), Links(body), plain, heading));
        }
        return lines;
    }

    /// <summary>"Must be level N" in the Requirements section.</summary>
    public static int? MinLevel(string? requirements) =>
        requirements is not null && Regex.Match(StripMarkup(requirements), @"\bbe level (\d+)", RegexOptions.IgnoreCase) is { Success: true } m
            ? int.Parse(m.Groups[1].Value)
            : null;

    // ---- the related quest items table ----

    /// <summary>The rows of every "Related Quest Items" table. Columns are found by their headings (Item name, Amount,
    /// Requirement, Find in raid); an "OR" row joins the rows before and after it into one with alternatives.</summary>
    /// <param name="equipment">The tables of what to bring too ("Initial Equipment"), which have the columns without that
    /// title.</param>
    public static List<WikiItemRow> ItemTables(string source, List<string>? problems = null, bool equipment = false)
    {
        source = source.ReplaceLineEndings("\n");
        var rows = new List<WikiItemRow>();
        foreach (Match table in TablePattern().Matches(source))
        {
            var body = table.Groups["body"].Value;
            var titled = body.Contains("Related Quest Items", StringComparison.OrdinalIgnoreCase);
            if (!titled && !equipment)
                continue;
            var raw = body.Split("\n|-").Select(Cells).ToList();
            var header = raw.FirstOrDefault(r => r.Any(c => Norm(StripMarkup(c)) == "item name"));
            if (header is null)
            {
                if (!titled)
                    continue;
                problems?.Add("items table without an Item name column");
                continue;
            }
            int Col(Func<string, bool> heading) => header.FindIndex(c => heading(Norm(StripMarkup(c))));
            var (name, amount, requirement, fir) = (Col(h => h == "item name"), Col(h => h == "amount"),
                Col(h => h.StartsWith("requirement", StringComparison.Ordinal)), Col(h => h.Contains("in raid", StringComparison.Ordinal)));
            var joinNext = false;
            foreach (var cells in raw.SkipWhile(r => r != header).Skip(1))
            {
                if (cells.Count == 0)
                    continue;
                if (cells.Count == 1 && Norm(StripMarkup(cells[0])) == "or")
                {
                    joinNext = rows.Count > 0;
                    continue;
                }
                if (cells.Count <= name)
                {
                    problems?.Add($"items table row with {cells.Count} cells");
                    continue;
                }
                var row = new WikiItemRow(
                    Links(cells[name]),
                    amount >= 0 && amount < cells.Count ? FirstNumber(cells[amount]) : null,
                    requirement >= 0 && requirement < cells.Count ? StripMarkup(cells[requirement]) : "",
                    fir >= 0 && fir < cells.Count ? YesNo(cells[fir]) : null);
                if (joinNext)
                {
                    var last = rows[^1];
                    rows[^1] = last with { Items = [.. last.Items, .. row.Items] };
                    joinNext = false;
                }
                else
                    rows.Add(row);
            }
        }
        return rows;
    }

    // A row's cells: each line that starts with "|" or "!" begins one ("||" and "!!" split a line into several); a cell's
    // attributes (colspan="4" |OR) are dropped. The table's caption line ("|+") is no cell.
    private static List<string> Cells(string row)
    {
        var cells = new List<string>();
        foreach (var line in row.Split('\n'))
        {
            var l = line.TrimEnd();
            if (l.Length == 0)
                continue;
            if (l[0] is '|' or '!')
            {
                if (l.StartsWith("|+", StringComparison.Ordinal) || l.StartsWith("|}", StringComparison.Ordinal))
                    continue;
                foreach (var cell in Regex.Split(l[1..], @"\|\||!!"))
                    cells.Add(WithoutAttributes(cell));
            }
            else if (cells.Count > 0)
                cells[^1] += "\n" + l;
        }
        return cells;
    }

    private static string WithoutAttributes(string cell)
    {
        var parts = SplitTopLevel(cell, '|');
        return parts.Count > 1 && parts[0].Contains('=') && !parts[0].Contains("[[", StringComparison.Ordinal) ? string.Join("|", parts.Skip(1)).Trim() : cell.Trim();
    }

    private static string Norm(string s) => Regex.Replace(s.ToLowerInvariant(), @"\s+", " ").Trim();

    [GeneratedRegex(@"\[\[(?<target>[^\]\|#]*)(?:#[^\]\|]*)?(?:\|(?<shown>[^\]]*))?\]\]")]
    private static partial Regex LinkPattern();

    [GeneratedRegex(@"<br\s*/?>", RegexOptions.IgnoreCase)]
    private static partial Regex BreakPattern();

    [GeneratedRegex(@"\{\|(?<body>.*?)\n\|\}", RegexOptions.Singleline)]
    private static partial Regex TablePattern();
}
