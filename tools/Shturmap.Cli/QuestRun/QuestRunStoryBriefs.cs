using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.WikiMaps;

namespace Shturmap.Cli.QuestRun;

/// <summary>Story parts' briefs and galleries, using the objective lines the story cross-check actually matched.
/// Guide headings match those lines' words, including combined headings and headings joining objectives with a slash. A matched heading's
/// subsections belong to it until another matched heading takes over; unmatched top-level sections supply nothing.</summary>
internal static class QuestRunStoryBriefs
{
    private sealed record Section(int Level, string Heading, string Anchor, string Root, string Body, bool Excluded);

    internal static List<StoryPage> Pages(QuestRunManifest manifest)
    {
        var members = manifest.WikiIndex?.Categories.FirstOrDefault(c => c.Title == WikiMissing.StoryCategory)?.Members
            .Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet() ?? [];
        return manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith("page:", StringComparison.Ordinal)
                && members.Contains(long.Parse(i.Key[5..], CultureInfo.InvariantCulture)) && File.Exists(i.Path))
            .Select(i => JsonSerializer.Deserialize<WikiPageSource>(QuestRunFacts.ReadSource(i))!)
            .Select(p => new StoryPage(p.PageId, p.RevId, p.Title, p.Content)).OrderBy(p => p.Page).ToList();
    }

    private static List<Section> Sections(string content)
    {
        content = Regex.Replace(content.ReplaceLineEndings("\n"), "<!--.*?-->", "", RegexOptions.Singleline);
        var headings = Regex.Matches(content, @"^(=+)\s*(.+?)\s*\1[ \t]*$", RegexOptions.Multiline).ToList();
        var found = new List<Section>();
        var seen = new Dictionary<string, int>(StringComparer.Ordinal);
        var parents = new Stack<(int Level, bool Excluded)>();
        var root = "";
        for (var i = 0; i < headings.Count; i++)
        {
            var h = headings[i];
            var level = h.Groups[1].Value.Length;
            var name = WikiText.StripMarkup(h.Groups[2].Value);
            var occurrence = seen.GetValueOrDefault(name) + 1;
            seen[name] = occurrence;
            var anchor = name + (occurrence == 1 ? "" : "_" + occurrence.ToString(CultureInfo.InvariantCulture));
            if (level == 2)
                root = name;
            while (parents.TryPeek(out var parent) && parent.Level >= level)
                parents.Pop();
            var excluded = name.Equals("Rewards", StringComparison.OrdinalIgnoreCase) || name.Equals("Requirements", StringComparison.OrdinalIgnoreCase)
                || parents.TryPeek(out var above) && above.Excluded;
            parents.Push((level, excluded));
            var end = i + 1 < headings.Count ? headings[i + 1].Index : content.Length;
            found.Add(new Section(level, name, anchor, root, content[(h.Index + h.Length)..end], excluded));
        }
        return found;
    }

    private static bool Guide(string root) => root.Equals("Guide", StringComparison.OrdinalIgnoreCase)
        || root.EndsWith(" Guide", StringComparison.OrdinalIgnoreCase) || root.Equals("Notes", StringComparison.OrdinalIgnoreCase);

    private static bool Objectives(string root) => root.Equals("Objectives", StringComparison.OrdinalIgnoreCase);

    private static List<(string Section, GalleryPicture Picture)> Pictures(Section section) =>
        QuestRunPictures.Gallery("== Guide ==\n=== " + section.Anchor + " ===\n" + section.Body);

    private static bool Covers(string heading, string line)
    {
        var words = QuestRunStory.TextKey(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var headingWords = QuestRunStory.TextKey(heading).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        return words.Length > 0 && (words.All(headingWords.Contains)
            || words.Length > 1 && words.Skip(1).All(headingWords.Contains));
    }

    /// <summary>The possible story gallery files for the credits snapshot, before the cross-check has run.</summary>
    internal static List<(string Section, GalleryPicture Picture)> Gallery(string content) => Sections(content)
        .Where(s => !s.Excluded && (Guide(s.Root) || Objectives(s.Root))).SelectMany(Pictures)
        .DistinctBy(g => g.Picture.File).ToList();

    public static List<WikiQuest> Parts(SptStory story, IReadOnlyList<StoryPage> pages, IReadOnlyList<QuestFact> facts,
        IReadOnlyDictionary<string, string> maps, IReadOnlyDictionary<string, string> traders, IReadOnlyDictionary<string, List<GameZone>> zones)
    {
        var parts = new List<WikiQuest>();
        foreach (var page in pages)
        {
            var lines = WikiText.ObjectiveLines(WikiText.Section(page.Source, "Objectives") ?? "");
            var sourceSections = Sections(page.Source);
            var matched = facts.Where(f => f.Kind == QuestRunStory.Objective && story.Steps.ContainsKey(f.Quest)
                    && f.Target is { } id && story.Steps[f.Quest].Objectives.Any(o => o.Id == id)
                    && f.Values.Wiki is { Display: not null } wiki
                    && wiki.From["page"]?.GetValue<long>() == page.Page && wiki.From["rev"]?.GetValue<long>() == page.Revision)
                .Select(f => (Fact: f, Line: int.Parse(f.Values.Wiki!.Display![5..], CultureInfo.InvariantCulture) - 1))
                .Where(m => m.Line >= 0 && m.Line < lines.Count).ToList();
            if (matched.Count == 0)
                continue;
            var owners = matched.GroupBy(m => m.Line).ToDictionary(g => g.Key, g => g.Select(m => m.Fact.Quest).ToHashSet(StringComparer.Ordinal));
            var candidates = owners.Keys.Select(i => (Id: i.ToString(CultureInfo.InvariantCulture), Text: (string?)lines[i].Plain)).ToList();
            var headingCandidates = owners.Keys.Where(i => lines[i].Heading is not null)
                .Select(i => (Id: i.ToString(CultureInfo.InvariantCulture), Text: lines[i].Heading)).ToList();
            var selected = new Dictionary<string, List<Section>>(StringComparer.Ordinal);
            var parents = new Stack<(int Level, HashSet<string> Parts)>();
            foreach (var section in sourceSections)
            {
                while (parents.TryPeek(out var parent) && parent.Level >= section.Level)
                    parents.Pop();
                var mine = new HashSet<string>(StringComparer.Ordinal);
                if (!section.Excluded && (Guide(section.Root) || Objectives(section.Root)))
                {
                    var fragments = Objectives(section.Root)
                        ? WikiText.ObjectiveLines(section.Body).Select((l, i) => (Line: i, Text: l.Plain)).ToList()
                        : section.Heading.Split('/').Select((text, i) => (Line: i, Text: text)).ToList();
                    var covered = fragments.Where(_ => Guide(section.Root)).Select(f => (f.Line,
                        Ids: candidates.Where(c => Covers(f.Text, c.Text!)).Select(c => c.Id).ToList()))
                        .Where(f => f.Ids.Count > 0).ToDictionary(f => f.Line, f => f.Ids);
                    var matches = QuestRunStory.TextMatches(fragments.Where(f => !covered.ContainsKey(f.Line)).ToList(), candidates);
                    foreach (var (fragment, ids) in QuestRunStory.TextMatches(fragments.Where(f => !matches.ContainsKey(f.Line) && !covered.ContainsKey(f.Line)).ToList(), headingCandidates))
                        matches[fragment] = ids;
                    // Different objective lines covered by one heading each own it; repeated lines still need one owner set.
                    var targetsOf = matches.Values.Concat(covered.Values.SelectMany(ids => ids.GroupBy(id =>
                            QuestRunStory.TextKey(lines[int.Parse(id, CultureInfo.InvariantCulture)].Plain)).Select(g => g.ToList())))
                        .Select(ids => ids.Select(id => owners[int.Parse(id, CultureInfo.InvariantCulture)]).ToList()).ToList();
                    foreach (var targets in targetsOf)
                    {
                        // Repeated words belonging to different sequential parts do not identify a section.
                        if (targets.All(m => m.SetEquals(targets[0])))
                            mine.UnionWith(targets[0]);
                    }
                    // A gallery among objectives needs the whole section to identify one part (or one alternatives set).
                    if (Objectives(section.Root) && (matches.Count != fragments.Count
                        || targetsOf.SelectMany(t => t).Any(t => !t.SetEquals(mine))))
                        mine.Clear();
                    if (mine.Count == 0 && matches.Count == 0 && covered.Count == 0 && parents.TryPeek(out var above))
                        mine.UnionWith(above.Parts);
                    foreach (var id in mine)
                        (selected.TryGetValue(id, out var list) ? list : selected[id] = []).Add(section);
                }
                parents.Push((section.Level, mine));
            }
            var onlyObjectives = !sourceSections.Any(s => Guide(s.Root) && QuestRunBriefs.SectionText(s.Body).Length >= 20)
                && sourceSections.Where(s => Objectives(s.Root)).All(s => QuestRunBriefs.SectionText(s.Body).Split('•')
                    .Where(l => l.Trim().Length > 0).All(l => lines.Any(o => QuestRunStory.TextKey(o.Plain) == QuestRunStory.TextKey(l))));
            foreach (var group in matched.GroupBy(m => m.Fact.Quest))
            {
                var step = story.Steps[group.Key];
                var myLines = group.Select(m => m.Line).Distinct().Order().ToList();
                var sections = new List<(string Section, string Text)>
                {
                    ("Objectives", string.Join("\n", myLines.Select(i => "• " + lines[i].Plain))),
                };
                var scoped = selected.GetValueOrDefault(step.Id) ?? [];
                sections.AddRange(scoped.Where(s => Guide(s.Root)).Select(s => (s.Anchor, Text: QuestRunBriefs.SectionText(s.Body))).Where(s => s.Text.Length >= 20));
                IReadOnlyList<string> MapsOf(SptObjective o) => facts.FirstOrDefault(f => f.Quest == step.Id && f.Kind == QuestRunStory.Maps && f.Target == o.Id)
                    ?.Result.Value is JsonArray decided ? decided.Select(m => m!.GetValue<string>()).ToList()
                    : QuestRunStory.MapsOf(o, QuestRunStory.PlaceOf(o, zones), zones);
                var objectives = step.Objectives
                    .Select(o => new JsonObject
                    {
                        ["id"] = o.Id, ["type"] = o.Type,
                        // SPT's readable objective text stays in memory; the question uses the matched wiki line.
                        ["text"] = group.FirstOrDefault(m => m.Fact.Target == o.Id).Fact is { } f
                            ? lines[int.Parse(f.Values.Wiki!.Display![5..], CultureInfo.InvariantCulture) - 1].Plain : o.Type,
                        ["maps"] = new JsonArray([.. MapsOf(o).Select(m => (JsonNode)(maps.GetValueOrDefault(m) ?? m))]),
                    }).ToList();
                var chapter = story.Chapters.First(c => c.Steps.Contains(step.Id));
                parts.Add(new WikiQuest(step.Id, step.Name ?? chapter.Name ?? step.Id, step.Trader is { } t ? traders.GetValueOrDefault(t) ?? t : "",
                    page.Page, page.Revision, page.Title, "", objectives)
                {
                    Story = true, OnlyObjectives = onlyObjectives,
                    Anchor = scoped.FirstOrDefault(s => Guide(s.Root))?.Anchor
                        ?? scoped.FirstOrDefault(s => Objectives(s.Root) && s.Level > 2)?.Anchor,
                    Steps = [.. myLines.Select(i => lines[i].Plain)], BriefSections = sections,
                    Pictures = scoped.SelectMany(Pictures).DistinctBy(g => g.Picture.File).ToList(),
                    ZoneCandidates = chapter.Steps.SelectMany(id => story.Steps[id].Objectives).SelectMany(o =>
                        QuestRunStory.MapsOf(o, QuestRunStory.PlaceOf(o, zones), zones).SelectMany(m => o.Zones.Select(z =>
                            (Map: m, Candidate: new MarkCandidate(z, "zone", o.Id, o.Type, null)))))
                        .GroupBy(c => c.Map).ToDictionary(g => g.Key, g => g.Select(c => c.Candidate).ToList(), StringComparer.Ordinal),
                });
            }
        }
        return parts.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
    }
}
