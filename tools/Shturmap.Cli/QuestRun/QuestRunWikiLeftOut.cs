using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;
using Shturmap.Data.Wiki;

namespace Shturmap.Cli.QuestRun;

/// <summary>A wiki page of quests or a story chapter in the game now, with the quests or parts that stand on it.</summary>
internal sealed record QuestPage(long Page, long Rev, string Title, bool Story, List<WikiSection> Sections, IReadOnlyList<WikiQuest> Quests);

/// <summary>
/// The check that nothing the wiki tells of where or how an objective is done is missing without a stated reason
/// (docs/QUESTVIEW.md §23; build ruling, 2026-12-22). From the wiki's side: every section with words, every bullet that
/// names a place, every map a section names, every picture and every row of an items table on the pages of the quests and
/// story chapters in the game now is in the data, or left out for one of <see cref="WikiLeftOut.All"/>, by a rule or by a
/// review (<see cref="QuestRunWikiRead"/>). From ours: every objective done at a place, or with an item to find, has a
/// brief, a picture or a place on the map, or says why not. The rest is open, and the check fails.
/// </summary>
internal static class QuestRunWikiLeftOut
{
    /// <summary>One thing the wiki tells, or one objective, and what became of it: used, a reason, or null for open.</summary>
    public sealed record Unit(string Title, long Page, string Section, string What, string Shown, string? Became);

    public const string Used = "used";

    /// <summary>A section with fewer letters says nothing ("See above").</summary>
    private const int MinWords = 15;

    public static List<QuestPage> Pages(QuestRunManifest manifest, IReadOnlyList<WikiQuest> quests)
    {
        var story = QuestRunStoryBriefs.Pages(manifest).Select(p => new QuestPage(p.Page, p.Revision, p.Title, true, WikiSections.Parse(p.Source),
            quests.Where(q => q.Story && q.Page == p.Page).ToList()));
        return quests.Where(q => !q.Story).GroupBy(q => q.Page)
            .Select(g => new QuestPage(g.Key, g.First().Rev, g.First().Title, false, WikiSections.Parse(g.First().Content), g.ToList()))
            .Concat(story).OrderBy(p => p.Page).ToList();
    }

    // A part under an id of ours keeps its brief itself.
    private static IEnumerable<RaidBrief> AllBriefs(QuestCorrections.Document data) => data.Briefs.Concat(data.WikiParts
        .SelectMany(p => QuestWiki.ReadBriefs(p["brief"] is { } brief ? new JsonArray(brief.DeepClone()) : null)));

    private static string PageKey(long page) => "page:" + page.ToString(CultureInfo.InvariantCulture);

    /// <param name="maps">The maps' names.</param>
    /// <param name="wanted">Per quest, and per story chapter's page for all its parts, the item names its objectives and keys know, and its maps' access keys, normalised (<see cref="Catalogue.Norm"/>).</param>
    /// <param name="things">All items' names, normalised: a bullet that is one lists an item, not a place.</param>
    /// <param name="unlicensed">Pictures the file page of which gives no uploader or no licence to show them under.</param>
    /// <param name="held">Per page, the keys its quests' objectives need as the app has them, normalised.</param>
    public static List<Unit> Check(IReadOnlyList<QuestPage> pages, QuestCorrections.Document data, QuestRunWikiRead read, WikiMapNames maps,
        IReadOnlyDictionary<string, IReadOnlySet<string>> wanted, IReadOnlySet<string> unlicensed, IReadOnlySet<string> things,
        IReadOnlyDictionary<long, IReadOnlySet<string>> held)
    {
        var units = new List<Unit>();
        var briefs = AllBriefs(data).Where(b => b.Language == "en").GroupBy(b => b.Quest).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        var pictures = data.Pictures.ToLookup(p => p.Page, StringComparer.Ordinal);
        foreach (var page in pages)
        {
            var ids = page.Quests.Select(q => q.Id).ToHashSet(StringComparer.Ordinal);
            var lines = page.Quests.Select(q => briefs.GetValueOrDefault(q.Id)).OfType<RaidBrief>().SelectMany(b => b.Lines).ToList();
            var shown = pictures[page.Title].Where(p => page.Story || ids.Contains(p.Quest)).ToList();
            var files = shown.Select(p => p.File).ToHashSet(StringComparer.Ordinal);
            var objectives = string.Join(' ', page.Quests.SelectMany(q => q.Steps).Concat(page.Quests.SelectMany(q => q.Objectives).Select(o => o["text"]!.GetValue<string>())));
            var objectiveMaps = page.Quests.SelectMany(q => q.Objectives).SelectMany(o => o["maps"]!.AsArray().Select(m => m!.GetValue<string>()))
                .SelectMany(maps.In).ToHashSet(StringComparer.Ordinal);
            void Add(WikiSection s, string what, string text, string? became) => units.Add(new(page.Title, page.Page, s.Anchor, what, text, became));

            foreach (var section in page.Sections)
            {
                var words = WikiSections.Words(section.Body);
                if (section.LeftOut is null && WikiSections.IsRequirements(section.Root)
                    && WikiSections.WithoutConditions(WikiSections.Prose(section.Body)).Length < WikiSections.Prose(section.Body).Length)
                    Add(section, "condition", "", WikiLeftOut.Condition);
                if (words.Count(char.IsLetter) >= MinWords)
                {
                    var mine = lines.Where(l => l.Anchor == section.Anchor || l.Anchor == section.Heading).ToList();
                    var became = section.LeftOut ?? (WikiSections.IsObjectives(section.Root) ? WikiLeftOut.Objective : mine.Count > 0 ? Used : null)
                        ?? read.ReasonOf(page.Page, section, QuestRunWikiRead.Text) ?? ByRule(words, objectives);
                    // One of several spawns, told by its picture under its own heading: a shelf or a desk, not a place by name.
                    if (became is null && Names(words, maps).Count == 0 && Regex.IsMatch(section.Heading, @"\bspawns?\b", RegexOptions.IgnoreCase) && WikiSections.Pictures(section).Any(p => files.Contains("File:" + p.File)))
                        became = WikiLeftOut.Pictured;
                    // The same words under another heading that is used (a guide's tabs).
                    if (became is null && page.Sections.Any(s => s != section && s.Heading == section.Heading && s.Hash == section.Hash && lines.Any(l => l.Anchor == s.Anchor)))
                        became = WikiLeftOut.Repeats;
                    Add(section, page.Story && became is null && !page.Quests.Any(q => q.Scope!.Any(s => s.Hash == section.Hash && s.Heading == section.Heading)) ? "words of no part" : "words", words, became);
                    if (became == Used)
                    {
                        // The whole section's lines may be told under its first heading: the page's lines count for a place.
                        var told = string.Join(' ', lines.Select(l => l.Text).Concat(shown.Select(p => $"{p.Caption} {p.Place}"))) + " " + objectives;
                        var toldMaps = lines.SelectMany(l => maps.In(l.Text).Concat(maps.In(l.Section))).Concat(objectiveMaps).ToHashSet(StringComparer.Ordinal);
                        foreach (var map in maps.In(WikiSections.Prose(section.Body)).Concat(maps.In(section.Heading)).Distinct().Where(m => !toldMaps.Contains(m)))
                            Add(section, "map", map, read.ReasonOf(page.Page, section, "map:" + map));
                        foreach (var bullet in words.Split('\n').Where(l => l.StartsWith('•')))
                            if (!things.Contains(Catalogue.Norm(bullet.TrimStart('•', ' '))) && Names(bullet, maps) is { Count: > 0 } names)
                                Add(section, "place", bullet, names.Any(n => told.Contains(n, StringComparison.OrdinalIgnoreCase)) ? Used : null);
                    }
                }
                foreach (var picture in WikiSections.Pictures(section))
                {
                    var file = "File:" + picture.File;
                    Add(section, "picture", $"{file} | {WikiText.StripMarkup(picture.Caption)}", section.LeftOut ?? (files.Contains(file) ? Used : null)
                        ?? read.ReasonOf(page.Page, section, file) ?? (Regex.IsMatch(picture.File, @"\bicon\b", RegexOptions.IgnoreCase) ? WikiLeftOut.Icon : null)
                        ?? (unlicensed.Contains(file) ? WikiLeftOut.Licence : null));
                }
                if (section.LeftOut is null)
                    foreach (var key in QuestRunKeys.Needed(section))
                        Add(section, "key", key, held.GetValueOrDefault(page.Page)?.Contains(Catalogue.Norm(key)) == true ? Used : read.ReasonOf(page.Page, section, "key:" + key));
                if (section.LeftOut is null)
                    foreach (var row in WikiText.ItemTables(section.Body, equipment: true).Where(r => r.Items.Count > 0))
                    {
                        var known = page.Quests.Select(q => q.Id).Append(PageKey(page.Page)).SelectMany(q => wanted.GetValueOrDefault(q) ?? new HashSet<string>()).ToHashSet(StringComparer.Ordinal);
                        var told = Catalogue.Norm(objectives + " " + string.Join(' ', lines.Select(l => l.Text)));
                        bool Has(WikiLink i) => new[] { i.Target, i.Shown }.Select(Catalogue.Norm).Any(n => known.Contains(n) || told.Contains(n, StringComparison.Ordinal));
                        Add(section, "item", string.Join(" or ", row.Items.Select(i => i.Shown)) + (row.Requirement.Length > 0 ? $" ({row.Requirement})" : ""),
                            row.Items.Any(Has) ? Used
                            // Told under a heading of its own.
                            : page.Sections.Any(s => s != section && s.Heading.Equals(row.Items[0].Shown, StringComparison.OrdinalIgnoreCase)) ? WikiLeftOut.Repeats : read.ReasonOf(page.Page, section, "item:" + row.Items[0].Target));
                    }
            }
        }
        return units;
    }

    // A section told without a line of ours: it only repeats the objectives' words, or says what is done in a menu.
    private static string? ByRule(string words, string objectives)
    {
        var said = QuestRunStory.TextKey(objectives).Split(' ').ToHashSet(StringComparer.Ordinal);
        bool Known(string w) => w.Length < 4 || said.Contains(w) || said.Contains(w.TrimEnd('s')) || said.Contains(w + "s") || Common.Contains(w);
        if (QuestRunStory.TextKey(words).Split(' ', StringSplitOptions.RemoveEmptyEntries).All(Known))
            return WikiLeftOut.Objective;
        var sentences = Regex.Split(words.Replace("Mr. ", "Mr ", StringComparison.Ordinal), @"(?<=[.!?])\s+|\n").Where(s => s.Any(char.IsLetter)).ToList();
        // "In this quest you have to …": the objectives once more, unless it names something they do not.
        if (sentences.All(Opening.IsMatch) && Regex.Matches(words, @"(?<![.!?]\s|\n|^)\b[A-Z][\p{L}\d]+").All(m => objectives.Contains(m.Value.TrimEnd('s'), StringComparison.OrdinalIgnoreCase)))
            return WikiLeftOut.Objective;
        return sentences.All(OutsideRaid.IsMatch) ? WikiLeftOut.Outside : sentences.All(s => AtTrader.IsMatch(s) || Unlocked.IsMatch(s)) ? WikiLeftOut.Source : null;
    }

    private const RegexOptions Loose = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;

    private static readonly Regex Opening = new(@"^\W*(?:(?:in|for) this quest,? you\b|(?:afterwards|then),? you\b|note: the objective in the pve mode\b)", Loose);

    // Whole sentences only, and none that gives a code, a frequency or another thing to know.
    private static readonly Regex OutsideRaid = new(@"^•?\s*(visit [^.]*(through the trader screen|laptop screen)[^.]*|(wait|it takes) [^.]*\b(minutes|hours)\b[^.]*|hand (the |over )?[^.]*through the trader screen"
        + @"|read the [^.]* from the handbook|see (the )?requirements)\W*$", Loose);
    private static readonly Regex AtTrader = new(@"^•?\s*[^.]*\b(can be|are) (purchased|bought) from\b[^.]*\W*$", Loose);

    // What taking the quest unlocks at a trader or in the hideout, as some pages say under "Initial Equipment".
    private static readonly Regex Unlocked = new(@"^•?\s*unlocks? (a |the )?(purchase|barter|craft)\b", Loose);

    private static readonly HashSet<string> Common = new(StringComparer.Ordinal)
    {
        "quest", "quests", "complete", "need", "needs", "must", "have", "simply", "with", "this", "that", "will", "after", "then", "them", "they", "your", "once",
        "from", "into", "order", "objective", "objectives", "player", "players", "any", "required", "items", "item", "done", "there", "been", "to", "find", "found",
        "raid", "hand", "over", "kill", "killed", "eliminate", "task", "able", "simple", "obtain",
    };

    // The words of a bullet that name its place: names in the middle of a sentence, room codes and numbers, without the maps'.
    private static List<string> Names(string bullet, WikiMapNames maps)
    {
        var text = bullet.TrimStart('•', ' ');
        foreach (var map in maps.Ids.Keys)
            text = text.Replace(map, " ", StringComparison.Ordinal);
        return Regex.Matches(text, @"\b(?:[A-Z][\p{L}\d]*(?:-[\p{L}\d]+)*|\d{2,})\b").Where(m => m.Index > 0 && !Regex.IsMatch(text[..m.Index], @"[.!?]\s+$")).Select(m => m.Value).Where(n => n.Length > 1).Distinct(StringComparer.Ordinal).ToList();
    }

    /// <summary>Our side: every objective at a place, or with an item to find, that nothing says the place of.</summary>
    public static List<Unit> Objectives(IReadOnlyList<QuestPage> pages, QuestCorrections.Document data, QuestRunWikiRead read,
        IReadOnlySet<string> placed, IReadOnlyDictionary<string, string> reviewed)
    {
        var units = new List<Unit>();
        var briefs = AllBriefs(data).Select(b => b.Quest).ToHashSet(StringComparer.Ordinal);
        var pictured = data.Pictures.Select(p => p.Objective).ToHashSet(StringComparer.Ordinal);
        foreach (var page in pages)
        {
            var hash = QuestRunWikiRead.GuideHash(page.Sections);
            var guide = page.Sections.Where(s => s.LeftOut is null && !WikiSections.IsObjectives(s.Root)).ToList();
            var silent = !guide.Any(s => WikiSections.Words(s.Body) is var words && words.Count(char.IsLetter) >= MinWords && !words.Split('\n').All(Unlocked.IsMatch) || WikiSections.Pictures(s).Count > 0);
            foreach (var quest in page.Quests)
                foreach (var o in quest.Objectives)
                {
                    var (id, type) = (o["id"]!.GetValue<string>(), o["type"]!.GetValue<string>());
                    if (type is not ("visit" or "findItem" or "findQuestItem" or "plantItem" or "plantQuestItem" or "mark" or "useItem" or "extract" or "shoot"))
                        continue;
                    var became = pictured.Contains(id) || placed.Contains(id) || briefs.Contains(quest.Id) ? Used
                        : reviewed.GetValueOrDefault(id) ?? read.ReasonOf(id, hash) ?? (type == "shoot" ? "anywhere" : silent ? "wiki" : null);
                    units.Add(new(page.Title, page.Page, "", "objective", $"{id} {type}: {o["text"]!.GetValue<string>()}", became));
                }
        }
        return units;
    }

    /// <summary>What the command prints: a line per reason with its count, then everything open, by page.</summary>
    public static string Report(IReadOnlyList<Unit> units, IReadOnlyList<string> moved)
    {
        string N(int n) => n.ToString(CultureInfo.InvariantCulture);
        var text = new StringBuilder();
        foreach (var what in units.GroupBy(u => u.What))
            text.AppendLine($"{what.Key}: {N(what.Count())}; " + string.Join(", ", what.GroupBy(u => u.Became ?? "OPEN").OrderByDescending(g => g.Count()).Select(g => $"{g.Key} {N(g.Count())}")));
        var open = units.Where(u => u.Became is null).ToList();
        text.AppendLine($"Wiki pages changed since the run read them: {N(moved.Count)}");
        foreach (var page in moved)
            text.AppendLine("  " + page);
        text.AppendLine($"OPEN: {N(open.Count)}");
        foreach (var page in open.GroupBy(u => (u.Title, u.Page)))
        {
            text.AppendLine($"{page.Key.Title} ({N((int)page.Key.Page)})");
            foreach (var u in page)
                text.AppendLine($"  [{u.Section}] {u.What}: {(u.Shown.Length > 300 ? u.Shown[..300] + "…" : u.Shown).Replace("\n", " / ", StringComparison.Ordinal)}");
        }
        return text.ToString();
    }

    /// <summary>The check on the newest finished run and a corrections file; what is open.</summary>
    public static List<Unit> Run(QuestRunManifest manifest, string corrections)
    {
        var facts = File.ReadLines(manifest.FactsPath!).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<QuestFact>(l, QuestRunReader.Json)!).ToList();
        var read = QuestRunWikiRead.Of(corrections);
        var data = QuestCorrections.Parse(corrections);
        var pages = Pages(manifest, QuestRunPictures.Quests(manifest, facts, read));
        var names = QuestRunPictures.ItemNames(manifest);
        var wanted = new Dictionary<string, HashSet<string>>(StringComparer.Ordinal);
        var placed = new HashSet<string>(StringComparer.Ordinal);
        var access = QuestRunFacts.Entries(QuestRunPictures.Data(manifest, "pve/maps")?["data"]?["maps"]).SelectMany(m => m["accessKeys"] as JsonArray ?? [])
            .Select(k => names.GetValueOrDefault(k?.GetValue<string>() ?? "")).OfType<string>().Select(Catalogue.Norm).ToList();
        void Take(JsonObject quest)
        {
            var id = quest["story"] is not null && quest["wiki"]?["page"]?.GetValue<long>() is { } chapter ? PageKey(chapter) : quest["id"]!.GetValue<string>();
            var mine = wanted.TryGetValue(id, out var known) ? known : wanted[id] = new(StringComparer.Ordinal);
            // Not what it gives: an item to bring that is only a reward here is one the app doesn't name.
            var asked = new JsonObject(quest.Where(kv => !kv.Key.EndsWith("Rewards", StringComparison.Ordinal)).Select(kv => KeyValuePair.Create(kv.Key, kv.Value?.DeepClone())));
            mine.UnionWith(access);
            foreach (Match m in Regex.Matches(asked.ToJsonString(), @"\b[0-9a-f]{24}\b"))
                if (names.TryGetValue(m.Value, out var name))
                    mine.Add(Catalogue.Norm(name));
            foreach (var o in (quest["objectives"] as JsonArray ?? []).OfType<JsonObject>())
                if (o["place"]?["center"] is not null || o["possibleLocations"] is JsonArray { Count: > 0 } || o["zones"] is JsonArray { Count: > 0 } zones && zones[0] is JsonObject)
                    placed.Add(o["id"]!.GetValue<string>());
        }
        foreach (var mode in new[] { "pve", "regular" })
            foreach (var task in QuestRunFacts.Entries(QuestRunPictures.Data(manifest, mode + "/tasks")?["data"]?["tasks"]))
                Take(task);
        var reviewed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var quest in data.Quests.Concat(data.WikiParts))
        {
            Take(quest);
            foreach (var o in (quest["objectives"] as JsonArray ?? []).OfType<JsonObject>())
                if (o["review"]?["reason"]?.GetValue<string>() is { } reason)
                    reviewed[o["id"]!.GetValue<string>()] = reason;
        }
        var (_, credits) = QuestRunPictures.Credits(manifest);
        return
        [
            .. Check(pages, data, read, QuestRunPictures.MapNames(manifest), wanted.ToDictionary(w => w.Key, w => (IReadOnlySet<string>)w.Value, StringComparer.Ordinal),
                credits.Where(c => c.Value is not { FilePage: not null, Uploader: not null, Licence: not null }).Select(c => c.Key).ToHashSet(StringComparer.Ordinal),
                names.Values.Select(Catalogue.Norm).ToHashSet(StringComparer.Ordinal), Held(manifest, corrections, pages, names)),
            .. Objectives(pages, data, read, placed, reviewed),
        ];
    }

    // Every key an objective of the page's quests needs, finds or hands over, in the data the app has with the corrections.
    private static Dictionary<long, IReadOnlySet<string>> Held(QuestRunManifest manifest, string corrections, List<QuestPage> pages, IReadOnlyDictionary<string, string> names)
    {
        var tasks = QuestRunCorrections.Loaded(manifest).SelectMany(l => QuestCorrections.Apply(l.Value, corrections, l.Key == "pve" ? GameMode.Pve : GameMode.Pvp).Tasks.Values).ToLookup(t => t.Id);
        return pages.ToDictionary(p => p.Page, p => (IReadOnlySet<string>)p.Quests.SelectMany(q => tasks[q.Id]).SelectMany(t => t.Objectives ?? [])
            .SelectMany(o => (o.RequiredKeys ?? []).SelectMany(k => k).Concat(o.Type is "giveItem" or "plantItem" or "findItem" ? o.Items ?? [] : []))
            .Select(k => names.GetValueOrDefault(k)).OfType<string>().Select(Catalogue.Norm).ToHashSet(StringComparer.Ordinal));
    }

    /// <summary>A page's sections as a review needs them: the anchor, the story parts it tells of or why it is not read.</summary>
    public static string Sections(QuestRunManifest manifest, string corrections, long id)
    {
        var facts = File.ReadLines(manifest.FactsPath!).Where(l => l.Length > 0).Select(l => JsonSerializer.Deserialize<QuestFact>(l, QuestRunReader.Json)!).ToList();
        var page = Pages(manifest, QuestRunPictures.Quests(manifest, facts, QuestRunWikiRead.Of(corrections))).FirstOrDefault(p => p.Page == id)
            ?? throw new InvalidOperationException("No such page of a current quest.");
        var text = new StringBuilder();
        foreach (var s in page.Sections.Skip(1))
            text.AppendLine($"{new string(' ', 2 * s.Level - 2)}{s.Anchor} | {WikiSections.Words(s.Body).Length.ToString(CultureInfo.InvariantCulture)} letters, "
                + $"{WikiSections.Pictures(s).Count.ToString(CultureInfo.InvariantCulture)} pictures | "
                + (s.LeftOut ?? string.Join(' ', page.Quests.Where(q => q.Scope?.Any(o => o.Hash == s.Hash && o.Heading == s.Heading) == true).Select(q => q.Id))));
        return text.ToString();
    }

    /// <summary>The run's quest pages, story pages and guide templates the wiki has another revision of now: run quest-run first.</summary>
    public static async Task<List<string>> MovedAsync(QuestRunManifest manifest, WikiApi wiki)
    {
        var current = QuestRunPictures.Quests(manifest).Select(q => q.Page).Concat(QuestRunStoryBriefs.Pages(manifest).Select(p => p.Page)).ToHashSet();
        var read = manifest.Items.Where(i => i.Source == "wiki").Select(i => (Item: i, Page: i.Key.StartsWith("page:", StringComparison.Ordinal) ? long.Parse(i.Key[5..], CultureInfo.InvariantCulture)
                : i.Key.StartsWith(QuestRunReader.TemplateKey, StringComparison.Ordinal) ? -long.Parse(i.Key[QuestRunReader.TemplateKey.Length..], CultureInfo.InvariantCulture) : 0))
            .Where(p => p.Page < 0 || current.Contains(p.Page)).Select(p => (p.Item, Page: Math.Abs(p.Page))).ToList();
        var now = await wiki.PageRevisionsAsync(read.Select(r => r.Page).ToList());
        return read.Where(r => now.GetValueOrDefault(r.Page)?.RevId.ToString(CultureInfo.InvariantCulture) != r.Item.Revision)
            .Select(r => $"{r.Item.Title} ({r.Page.ToString(CultureInfo.InvariantCulture)})").ToList();
    }

    /// <summary>The newest finished run's manifest.</summary>
    public static QuestRunManifest Newest(string root)
    {
        var runs = Path.Combine(root, "runs");
        foreach (var number in (Directory.Exists(runs) ? Directory.GetDirectories(runs) : []).Select(d => int.TryParse(Path.GetFileName(d), out var n) ? n : 0).Where(n => n > 0).OrderDescending())
            if (Path.Combine(runs, number.ToString(CultureInfo.InvariantCulture), "manifest.json") is var path && File.Exists(path)
                && JsonSerializer.Deserialize<QuestRunManifest>(File.ReadAllText(path), QuestRunReader.Json) is { Finished: true } manifest)
                return manifest;
        throw new InvalidOperationException("No finished quest-run; run quest-run first.");
    }
}
