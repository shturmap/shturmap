#if DEVTOOLS
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace Shturmap.App.Dev.Review;

internal enum WikiBlockKind { Heading, Line, Bullet, Row, Pictures }

/// <summary>A piece of a section as plain text: a sub-heading, a line, a bullet (with its depth), a table row (its cells
/// joined), or the pictures that stood there (their numbers in the strip).</summary>
internal sealed record WikiBlock(WikiBlockKind Kind, string Text, int Depth = 0, IReadOnlyList<int>? Pictures = null);

/// <summary>A picture the sections show: its number in the strip (from 1), the file's title as the wiki spells it, and
/// its caption.</summary>
internal sealed record WikiPicture(int Number, string FileTitle, string Caption);

/// <summary>What the review card shows of a quest page's revision: its Objectives and Guide sections and its "Related
/// Quest Items" table as plain text, the pictures they show, and the maps and level the page names.</summary>
internal sealed record WikiReading(
    IReadOnlyList<WikiBlock>? Objectives, IReadOnlyList<WikiBlock>? Guide, IReadOnlyList<WikiBlock>? Items, IReadOnlyList<WikiPicture> Pictures,
    IReadOnlyList<string> Maps, int? Level);

/// <summary>
/// The wiki's own words for the developer's review window (owner, 2026-11-18; docs/DESIGN.md §3, developer builds only):
/// wikitext made readable. Links show as their words, bold and italics marks go, templates, references and comments are
/// dropped, tables become rows of cells, and files and galleries become numbered pictures. The text is only ever held in
/// memory and drawn; nothing of it is written to a file. The page is untrusted data: nothing of it runs.
/// </summary>
internal static partial class WikiReadable
{
    public static WikiReading Read(string source)
    {
        source = source.ReplaceLineEndings("\n");
        var pictures = new List<WikiPicture>();
        var objectives = Section(source, "Objectives") is { } o ? Blocks(o, pictures) : null;
        var guide = Section(source, "Guide") is { } g ? Blocks(g, pictures) : null;
        var items = ItemRows(source);
        return new WikiReading(objectives, guide, items.Count > 0 ? items : null, pictures, Maps(source), Level(source));
    }

    /// <summary>The body of the level-2 section with this heading (case ignored), up to the next level-2 heading.</summary>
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

    /// <summary>A section's blocks; the pictures it shows are added to <paramref name="pictures"/>, numbered on from
    /// those before (a file shown twice keeps its first number).</summary>
    public static List<WikiBlock> Blocks(string section, List<WikiPicture> pictures)
    {
        var blocks = new List<WikiBlock>();
        var text = Clean(section);
        var lines = text.Replace("\r\n", "\n").Split('\n');
        for (var i = 0; i < lines.Length; i++)
        {
            var line = lines[i].Trim();
            if (line.Length == 0)
                continue;
            // A gallery may open after other markup on its line (<li style="…"><gallery …>).
            if (Regex.Match(line, @"<gallery[^>]*>(?<rest>.*)$", RegexOptions.IgnoreCase) is { Success: true } gallery)
            {
                if (Inline(line[..gallery.Index], null) is { Length: > 0 } before)
                    blocks.Add(new WikiBlock(WikiBlockKind.Line, before));
                var entries = new List<string> { gallery.Groups["rest"].Value };
                while (!entries[^1].Contains("</gallery>", StringComparison.OrdinalIgnoreCase) && i + 1 < lines.Length)
                    entries.Add(lines[++i]);
                entries[^1] = Regex.Replace(entries[^1], "</gallery>.*$", "", RegexOptions.IgnoreCase);
                var numbers = entries.Select(e => e.Trim()).Where(e => e.Length > 0)
                    .Select(e =>
                    {
                        var parts = SplitTopLevel(e, '|');
                        return Add(pictures, FileTitle(Regex.Replace(parts[0].Trim(), @"^(?:file|image)\s*:", "", RegexOptions.IgnoreCase)),
                            parts.Count > 1 ? Inline(parts[^1], null) : "");
                    })
                    .OfType<int>().ToList();
                if (numbers.Count > 0)
                    blocks.Add(new WikiBlock(WikiBlockKind.Pictures, "", 0, numbers));
                continue;
            }
            if (line.StartsWith("{|", StringComparison.Ordinal))
            {
                var table = new List<string> { line };
                while (i + 1 < lines.Length && !lines[i].TrimStart().StartsWith("|}", StringComparison.Ordinal))
                    table.Add(lines[++i]);
                var body = string.Join('\n', table);
                if (!body.Contains("Related Quest Items", StringComparison.OrdinalIgnoreCase))
                    blocks.AddRange(TableRows(body).Select(r => new WikiBlock(WikiBlockKind.Row, r)));
                continue;
            }
            if (Regex.Match(line, @"^(?<eq>={3,6})\s*(?<text>.*?)\s*\k<eq>$") is { Success: true } heading)
            {
                blocks.Add(new WikiBlock(WikiBlockKind.Heading, Inline(heading.Groups["text"].Value, null)));
                continue;
            }
            var found = new List<(string, string)>();
            var depth = line.TakeWhile(c => c is '*' or '#' or ':').Count();
            var words = Inline(line[depth..], found);
            if (words.Length > 0)
                blocks.Add(new WikiBlock(depth > 0 ? WikiBlockKind.Bullet : WikiBlockKind.Line, words, depth));
            var inline = found.Select(f => Add(pictures, f.Item1, f.Item2)).OfType<int>().ToList();
            if (inline.Count > 0)
                blocks.Add(new WikiBlock(WikiBlockKind.Pictures, "", 0, inline));
        }
        return blocks;
    }

    private static int? Add(List<WikiPicture> pictures, string fileTitle, string caption)
    {
        if (fileTitle.Length <= "File:".Length)
            return null;
        if (pictures.FirstOrDefault(p => p.FileTitle == fileTitle) is { } kept)
            return kept.Number;
        pictures.Add(new WikiPicture(pictures.Count + 1, fileTitle, caption));
        return pictures.Count;
    }

    /// <summary>The rows of the page's "Related Quest Items" tables, each row's cells joined.</summary>
    public static List<WikiBlock> ItemRows(string source)
    {
        source = source.ReplaceLineEndings("\n");
        var rows = new List<WikiBlock>();
        foreach (Match table in TablePattern().Matches(Clean(source)))
            if (table.Value.Contains("Related Quest Items", StringComparison.OrdinalIgnoreCase))
                rows.AddRange(TableRows(table.Value).Select(r => new WikiBlock(WikiBlockKind.Row, r)));
        return rows;
    }

    // A table's rows as text: each row's cells (lines starting "|" or "!", split at "||" and "!!", attributes dropped)
    // as plain words joined with " · "; the caption and empty rows left out. A column whose cells are empty in every
    // body row (the icons, whose pictures aren't shown) goes from the header too, so header and rows keep the same columns.
    private static List<string> TableRows(string table)
    {
        var parsed = new List<(bool Header, List<string> Words)>();
        foreach (var row in table.Split("\n|-"))
        {
            var cells = new List<string>();
            var header = false;
            foreach (var raw in row.Split('\n'))
            {
                var l = raw.Trim();
                if (l.Length == 0 || l.StartsWith("{|", StringComparison.Ordinal) || l.StartsWith("|}", StringComparison.Ordinal)
                    || l.StartsWith("|+", StringComparison.Ordinal) || l.StartsWith("|-", StringComparison.Ordinal))
                    continue;
                if (l[0] is '|' or '!')
                {
                    header |= cells.Count == 0 && l[0] == '!';
                    cells.AddRange(Regex.Split(l[1..], @"\|\||!!").Select(WithoutAttributes));
                }
                else if (cells.Count > 0)
                    cells[^1] += " " + l;
            }
            parsed.Add((header, cells.Select(c => Inline(c, null)).ToList()));
        }
        var body = parsed.Where(r => !r.Header).Select(r => r.Words).ToList();
        var empty = Enumerable.Range(0, body.Count == 0 ? 0 : body.Max(r => r.Count))
            .Where(i => body.Where(r => r.Count > i).All(r => r[i].Length == 0)).ToHashSet();
        var rows = new List<string>();
        foreach (var (_, all) in parsed)
        {
            var words = all.Where((c, i) => c.Length > 0 && !empty.Contains(i)).ToList();
            // The table's title as a header cell of its own ("! colspan=6 |Related Quest Items") is no row.
            if (words.Count > 0 && !(words.Count == 1 && words[0].Equals("Related Quest Items", StringComparison.OrdinalIgnoreCase)))
                rows.Add(string.Join(" · ", words));
        }
        return rows;
    }

    private static string WithoutAttributes(string cell)
    {
        var parts = SplitTopLevel(cell, '|');
        return parts.Count > 1 && parts[0].Contains('=') && !parts[0].Contains("[[", StringComparison.Ordinal) ? string.Join("|", parts.Skip(1)) : cell;
    }

    // Comments, references and templates out (templates nested, over several lines).
    private static string Clean(string text)
    {
        text = Regex.Replace(text, "<!--.*?-->", "", RegexOptions.Singleline);
        text = Regex.Replace(text, @"<ref[^>/]*/>", "", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"<ref[^>]*>.*?</ref>", "", RegexOptions.Singleline | RegexOptions.IgnoreCase);
        var sb = new StringBuilder();
        var depth = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (i + 1 < text.Length && text[i] == '{' && text[i + 1] == '{')
            {
                depth++;
                i++;
                continue;
            }
            if (depth > 0 && i + 1 < text.Length && text[i] == '}' && text[i + 1] == '}')
            {
                depth--;
                i++;
                continue;
            }
            if (depth == 0)
                sb.Append(text[i]);
        }
        return sb.ToString();
    }

    /// <summary>A line's words: files taken out (into <paramref name="files"/> with their captions, or dropped without
    /// it), links as their words, external links as their label, tags, bold and italics marks dropped, entities decoded.</summary>
    public static string Inline(string text, List<(string File, string Caption)>? files)
    {
        var sb = new StringBuilder();
        var i = 0;
        while (i < text.Length)
        {
            if (i + 1 < text.Length && text[i] == '[' && text[i + 1] == '[')
            {
                var end = Closing(text, i);
                if (end < 0)
                {
                    sb.Append(text[i..]);
                    break;
                }
                var inner = text[(i + 2)..end];
                var parts = SplitTopLevel(inner, '|');
                var target = parts[0].Trim();
                if (Regex.Match(target, @"^(?:file|image)\s*:(?<name>.*)$", RegexOptions.IgnoreCase) is { Success: true } file)
                {
                    var caption = parts.Skip(1).Select(p => p.Trim()).LastOrDefault(p => !IsFileOption(p)) ?? "";
                    files?.Add((FileTitle(file.Groups["name"].Value), Inline(caption, null)));
                }
                else if (!target.Contains(':'))
                    sb.Append(parts.Count > 1 ? Inline(parts[^1], null) : target.Split('#')[0]);
                i = end + 2;
                continue;
            }
            sb.Append(text[i]);
            i++;
        }
        var s = sb.ToString();
        s = Regex.Replace(s, @"\[(?:https?:)?//[^\s\]]+\s+([^\]]+)\]", "$1");
        s = Regex.Replace(s, @"\[(?:https?:)?//[^\s\]]+\]", "");
        s = Regex.Replace(s, @"<br\s*/?>", " ", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<[^>]+>", "");
        s = s.Replace("'''", "", StringComparison.Ordinal).Replace("''", "", StringComparison.Ordinal);
        s = WebUtility.HtmlDecode(s);
        return Regex.Replace(s, @"\s+", " ").Trim();
    }

    private static bool IsFileOption(string p) =>
        Regex.IsMatch(p, @"^(?:thumb|thumbnail|frame|framed|frameless|border|left|right|center|centre|none|upright(?:\s*=?\s*[\d.]+)?|baseline|middle|sub|super|text-top|text-bottom|top|bottom|\d*x?\d+\s*px|(?:link|alt|class|page|lang|upright)\s*=.*)$",
            RegexOptions.IgnoreCase);

    // The index of the "]]" that closes the "[[" at start (nested links inside a caption); -1 if none.
    private static int Closing(string s, int start)
    {
        var depth = 0;
        for (var i = start; i < s.Length - 1; i++)
        {
            if (s[i] == '[' && s[i + 1] == '[')
            {
                depth++;
                i++;
            }
            else if (s[i] == ']' && s[i + 1] == ']')
            {
                depth--;
                if (depth == 0)
                    return i;
                i++;
            }
        }
        return -1;
    }

    private static List<string> SplitTopLevel(string s, char separator)
    {
        var parts = new List<string>();
        var (depth, from) = (0, 0);
        for (var i = 0; i < s.Length; i++)
        {
            if (i + 1 < s.Length && s[i] is '[' or '{' && s[i + 1] == s[i]) { depth++; i++; continue; }
            if (i + 1 < s.Length && s[i] is ']' or '}' && s[i + 1] == s[i]) { depth = Math.Max(0, depth - 1); i++; continue; }
            if (s[i] == separator && depth == 0)
            {
                parts.Add(s[from..i]);
                from = i + 1;
            }
        }
        parts.Add(s[from..]);
        return parts;
    }

    /// <summary>A file's title as the wiki spells it (and the CLI's wiki-check keys its picture by): "File:", then the
    /// name with underscores as spaces, spaces collapsed, the first letter upper case.</summary>
    public static string FileTitle(string name)
    {
        var t = Regex.Replace(name.Replace('_', ' '), @"\s+", " ").Trim();
        return "File:" + (t.Length == 0 ? t : char.ToUpperInvariant(t[0]) + t[1..]);
    }

    /// <summary>The name a picture is kept under in the cache's wiki\images folder, without extension: the SHA-1 of its
    /// file title (the CLI's WikiPictures.KeyOf).</summary>
    public static string KeyOf(string fileTitle) => Convert.ToHexStringLower(SHA1.HashData(Encoding.UTF8.GetBytes(fileTitle)));

    /// <summary>The maps the infobox's location names (their words).</summary>
    public static List<string> Maps(string source)
    {
        var m = Regex.Match(source, @"^\|\s*location\s*=(?<v>.*)$", RegexOptions.Multiline | RegexOptions.IgnoreCase);
        if (!m.Success)
            return [];
        return Regex.Split(m.Groups["v"].Value, @",|<br\s*/?>", RegexOptions.IgnoreCase).Select(p => Inline(p, null)).Where(p => p.Length > 0).Distinct().ToList();
    }

    /// <summary>"Must be level N" in the Requirements section.</summary>
    public static int? Level(string source) =>
        Section(source, "Requirements") is { } r && Regex.Match(Inline(r, null), @"\bbe level (\d+)", RegexOptions.IgnoreCase) is { Success: true } m
            ? int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)
            : null;

    [GeneratedRegex(@"\{\|.*?\n\|\}", RegexOptions.Singleline)]
    private static partial Regex TablePattern();
}
#endif
