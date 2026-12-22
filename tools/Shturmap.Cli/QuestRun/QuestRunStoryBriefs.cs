using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.WikiMaps;
using Shturmap.Core.Quests;

namespace Shturmap.Cli.QuestRun;

/// <summary>Story parts' briefs and galleries, using the objective lines the story cross-check actually matched.
/// Guide headings match those lines' words, including combined headings and headings joining objectives with a slash. A matched heading's
/// subsections belong to it until another matched heading takes over. What no rule gives a part, a review does, and
/// <see cref="QuestRunWikiLeftOut"/> names it until then.</summary>
internal static class QuestRunStoryBriefs
{
    /// <summary>The story pages, a guide a page keeps in templates of its own put in where it takes them in.</summary>
    internal static List<StoryPage> Pages(QuestRunManifest manifest)
    {
        var members = manifest.WikiIndex?.Categories.FirstOrDefault(c => c.Title == WikiMissing.StoryCategory)?.Members
            .Where(m => !m.Subcategory).Select(m => m.PageId).ToHashSet() ?? [];
        var templates = manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith(QuestRunReader.TemplateKey, StringComparison.Ordinal) && File.Exists(i.Path))
            .Select(i => JsonSerializer.Deserialize<WikiPageSource>(QuestRunFacts.ReadSource(i))!).ToDictionary(p => p.Title, p => p.Content, StringComparer.Ordinal);
        return manifest.Items.Where(i => i.Source == "wiki" && i.Key.StartsWith("page:", StringComparison.Ordinal)
                && members.Contains(long.Parse(i.Key[5..], CultureInfo.InvariantCulture)) && File.Exists(i.Path))
            .Select(i => JsonSerializer.Deserialize<WikiPageSource>(QuestRunFacts.ReadSource(i))!)
            .Select(p => new StoryPage(p.PageId, p.RevId, p.Title, WikiSections.Expand(p.Content, templates))).OrderBy(p => p.Page).ToList();
    }

    private static bool Guide(string root) => root.Equals("Guide", StringComparison.OrdinalIgnoreCase)
        || root.EndsWith(" Guide", StringComparison.OrdinalIgnoreCase) || root.Equals("Notes", StringComparison.OrdinalIgnoreCase);

    private static bool Objectives(string root) => WikiSections.IsObjectives(root);

    // The words a part is briefed from: a guide's, and what a chapter's requirements say is done where to start it.
    private static bool Told(string root) => Guide(root) || WikiSections.IsRequirements(root);

    private static List<(string Section, GalleryPicture Picture)> Pictures(WikiSection section) =>
        WikiSections.Pictures(section).Select(p => (section.Anchor, p)).ToList();

    internal static bool Covers(string heading, string line)
    {
        var words = QuestRunStory.TextKey(line).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var headingWords = QuestRunStory.TextKey(heading).Split(' ', StringSplitOptions.RemoveEmptyEntries).ToHashSet(StringComparer.Ordinal);
        if (words.Length == 0 || words.All(headingWords.Contains))
            return words.Length > 0;
        // Another verb for the same thing; where one name is all that is left, no longer heading that only names it too.
        return words.Length > 1 && words.Skip(1).All(headingWords.Contains)
            && (words.Skip(1).Count(w => w.Length > 3) > 1 || headingWords.Count <= words.Length);
    }

    /// <summary>The possible story gallery files for the credits snapshot, before the cross-check has run.</summary>
    internal static List<(string Section, GalleryPicture Picture)> Gallery(string content) => WikiSections.Parse(content)
        .Where(s => s.LeftOut is null).SelectMany(Pictures).DistinctBy(g => g.Picture.File).ToList();

    /// <summary>
    /// The chapters' parts with the sections of their page that tell of them. A section belongs to the parts its heading's
    /// words match among the page's objective lines, and its sub-sections with it; one a matched section sends the reader to
    /// ("see requirements") belongs to that one's parts too; any left belongs to the parts whose objective's item it names,
    /// where that is an item of theirs alone. <paramref name="read"/> holds the sections a review gave their parts by hand
    /// (page and section, <see cref="QuestRunWikiRead"/>), which stand over the rules.
    /// </summary>
    /// <param name="items">Item names by id.</param>
    public static List<WikiQuest> Parts(SptStory story, IReadOnlyList<StoryPage> pages, IReadOnlyList<QuestFact> facts,
        IReadOnlyDictionary<string, string> maps, IReadOnlyDictionary<string, string> traders, IReadOnlyDictionary<string, List<GameZone>> zones,
        IReadOnlyDictionary<string, string>? items = null, QuestRunWikiRead? read = null)
    {
        var parts = new List<WikiQuest>();
        foreach (var page in pages)
        {
            var lines = WikiText.ObjectiveLines(WikiText.Section(page.Source, "Objectives") ?? "");
            var sourceSections = WikiSections.Parse(page.Source);
            var matched = facts.Where(f => f.Kind == QuestRunStory.Objective && story.Steps.ContainsKey(f.Quest)
                    && f.Target is { } id && story.Steps[f.Quest].Objectives.Any(o => o.Id == id)
                    && f.Values.Wiki is { Display: not null } wiki
                    && wiki.From["page"]?.GetValue<long>() == page.Page && wiki.From["rev"]?.GetValue<long>() == page.Revision)
                .Select(f => (Fact: f, Line: int.Parse(f.Values.Wiki!.Display![5..], CultureInfo.InvariantCulture) - 1))
                .Where(m => m.Line >= 0 && m.Line < lines.Count).ToList();
            if (matched.Count == 0)
                continue;
            var steps = matched.Select(m => story.Steps[m.Fact.Quest].Chapter).Distinct().Select(c => story.Chapters.First(x => x.Id == c))
                .SelectMany(c => c.Steps).Select(id => story.Steps[id]).ToList();
            var selected = Matched(lines, sourceSections, matched.Select(m => (m.Fact.Quest, m.Line)).ToList());
            SentOn(page, sourceSections, selected);
            ByItem(sourceSections, selected, steps, items ?? new Dictionary<string, string>());
            var ours = (read?.Parts ?? []).Where(p => p["wiki"]?["page"]?.GetValue<long>() == page.Page).ToList();
            ByAnchor(sourceSections, selected, ours);
            // Requirements no rule gives the first part a review names say where the chapter starts: their pictures are the
            // start's, not an objective's. Another part it names is done there.
            var starts = new Dictionary<WikiSection, string>(ReferenceEqualityComparer.Instance);
            foreach (var section in sourceSections)
                if (read?.PartsOf(page.Page, section) is { } given)
                {
                    if (WikiSections.IsRequirements(section.Root) && steps.FirstOrDefault(s => given.Contains(s.Id)) is { } first
                        && selected.GetValueOrDefault(section)?.Contains(first.Id) != true)
                        starts[section] = first.Id;
                    selected[section] = [.. given.Where(id => steps.Any(s => s.Id == id) || ours.Any(p => IdOf(p) == id))];
                }
            var onlyObjectives = !sourceSections.Any(s => Told(s.Root) && s.LeftOut is null && QuestRunBriefs.SectionText(s.Body).Length >= 20)
                && sourceSections.Where(s => Objectives(s.Root)).All(s => QuestRunBriefs.SectionText(s.Body).Split('•')
                    .Where(l => l.Trim().Length > 0).All(l => lines.Any(o => QuestRunStory.TextKey(o.Plain) == QuestRunStory.TextKey(l))));
            foreach (var step in steps)
            {
                var group = matched.Where(m => m.Fact.Quest == step.Id).ToList();
                // The same words under two of a guide's tabs are one section.
                var scoped = sourceSections.Where(s => selected.GetValueOrDefault(s)?.Contains(step.Id) == true)
                    .DistinctBy(s => (s.Heading, s.Hash)).ToList();
                if (group.Count == 0 && scoped.Count == 0)
                    continue;
                var myLines = group.Select(m => m.Line).Distinct().Order().ToList();
                var sections = new List<(string Section, string Text)>();
                if (myLines.Count > 0)
                    sections.Add(("Objectives", string.Join("\n", myLines.Select(i => "• " + lines[i].Plain))));
                sections.AddRange(scoped.Where(s => Told(s.Root)).Select(s => (s.Anchor, Text: QuestRunBriefs.SectionText(WikiSections.WithoutConditions(s.Body)))).Where(s => s.Text.Length >= 20));
                IReadOnlyList<string> MapsOf(SptObjective o) => facts.FirstOrDefault(f => f.Quest == step.Id && f.Kind == QuestRunStory.Maps && f.Target == o.Id)
                    ?.Result.Value is JsonArray decided ? decided.Select(m => m!.GetValue<string>()).ToList()
                    : QuestRunStory.MapsOf(o, QuestRunStory.PlaceOf(o, zones), zones);
                // A part none of the page's lines is matched to is told by what its objectives want.
                string Wanted(SptObjective o) => group.Count > 0 || o.Items.Count is 0 or > 3 ? o.Type
                    : $"{o.Type}: {string.Join(" or ", o.Items.Select(i => items?.GetValueOrDefault(i)).OfType<string>().Distinct())}".TrimEnd(':', ' ');
                var objectives = step.Objectives
                    .Select(o => new JsonObject
                    {
                        ["id"] = o.Id, ["type"] = o.Type,
                        // SPT's readable objective text stays in memory; the question uses the matched wiki line.
                        ["text"] = group.FirstOrDefault(m => m.Fact.Target == o.Id).Fact is { } f
                            ? lines[int.Parse(f.Values.Wiki!.Display![5..], CultureInfo.InvariantCulture) - 1].Plain : Wanted(o),
                        ["maps"] = new JsonArray([.. MapsOf(o).Select(m => (JsonNode)(maps.GetValueOrDefault(m) ?? m))]),
                    }).ToList();
                var chapter = story.Chapters.First(c => c.Steps.Contains(step.Id));
                parts.Add(new WikiQuest(step.Id, step.Name ?? chapter.Name ?? step.Id, step.Trader is { } t ? traders.GetValueOrDefault(t) ?? t : "",
                    page.Page, page.Revision, page.Title, "", objectives)
                {
                    Story = true, OnlyObjectives = onlyObjectives && group.Count > 0,
                    Anchor = scoped.FirstOrDefault(s => Guide(s.Root))?.Anchor
                        ?? scoped.FirstOrDefault(s => Told(s.Root) || Objectives(s.Root) && s.Level > 2)?.Anchor,
                    Steps = group.Count > 0 ? [.. myLines.Select(i => lines[i].Plain)] : [.. step.Objectives.Select(Wanted)], BriefSections = sections,
                    Scope = scoped,
                    Items = [.. scoped.SelectMany(s => WikiText.ItemTables(s.Body)).Select(QuestRunPictures.Named).Where(i => i.Name.Length > 0).Distinct()],
                    Pictures = QuestRunPictures.OnceEach(scoped.Where(s => starts.GetValueOrDefault(s) != step.Id).SelectMany(Pictures)),
                    Start = [.. scoped.Where(s => starts.GetValueOrDefault(s) == step.Id)],
                    ZoneCandidates = chapter.Steps.SelectMany(id => story.Steps[id].Objectives).SelectMany(o =>
                        QuestRunStory.MapsOf(o, QuestRunStory.PlaceOf(o, zones), zones).SelectMany(m => o.Zones.Select(z =>
                            (Map: m, Candidate: new MarkCandidate(z, "zone", o.Id, o.Type, null)))))
                        .GroupBy(c => c.Map).ToDictionary(g => g.Key, g => g.Select(c => c.Candidate).ToList(), StringComparer.Ordinal),
                });
            }
            foreach (var part in ours)
            {
                var scoped = sourceSections.Where(s => selected.GetValueOrDefault(s)?.Contains(IdOf(part)) == true).DistinctBy(s => (s.Heading, s.Hash)).ToList();
                if (scoped.Count == 0)
                    continue;
                // Its objectives keep only their words' fingerprints: the page's own line has the words.
                string TextOf(JsonObject o) => o["wordHashes"]?.ToJsonString() is { } words
                    && lines.FirstOrDefault(l => new JsonArray([.. StoryObjectiveFingerprint.Create(l.Plain).Select(h => (JsonNode)h)]).ToJsonString() == words) is { } line ? line.Plain
                    : $"{o["type"]}: {string.Join(" or ", (o["items"] as JsonArray ?? []).Select(i => items?.GetValueOrDefault(i!.GetValue<string>())).OfType<string>().Distinct())}".TrimEnd(':', ' ');
                var objectives = (part["objectives"] as JsonArray ?? []).OfType<JsonObject>().Select(o => new JsonObject
                {
                    ["id"] = o["id"]!.GetValue<string>(), ["type"] = o["type"]!.GetValue<string>(), ["text"] = TextOf(o),
                    ["maps"] = new JsonArray([.. (o["maps"] as JsonArray ?? []).Select(m => (JsonNode)(maps.GetValueOrDefault(m!.GetValue<string>()) ?? m!.GetValue<string>()))]),
                }).ToList();
                parts.Add(new WikiQuest(IdOf(part), page.Title, part["trader"]?.GetValue<string>() is { } trader ? traders.GetValueOrDefault(trader) ?? trader : "",
                    page.Page, page.Revision, page.Title, "", objectives)
                {
                    Story = true, Ours = true, OnlyObjectives = false, Anchor = scoped[0].Anchor, Scope = scoped, BriefSections = [],
                    Steps = [.. objectives.Select(o => o["text"]!.GetValue<string>())], Pictures = QuestRunPictures.OnceEach(scoped.SelectMany(Pictures)),
                });
            }
        }
        return parts.OrderBy(p => p.Id, StringComparer.Ordinal).ToList();
    }

    // The sections whose headings match the objective lines of a part, and their sub-sections.
    private static Dictionary<WikiSection, HashSet<string>> Matched(IReadOnlyList<WikiObjectiveLine> lines, IReadOnlyList<WikiSection> sections,
        IReadOnlyList<(string Quest, int Line)> matched)
    {
        var owners = matched.GroupBy(m => m.Line).ToDictionary(g => g.Key, g => g.Select(m => m.Quest).ToHashSet(StringComparer.Ordinal));
        var candidates = owners.Keys.Select(i => (Id: i.ToString(CultureInfo.InvariantCulture), Text: (string?)lines[i].Plain)).ToList();
        var headingCandidates = owners.Keys.Where(i => lines[i].Heading is not null)
            .Select(i => (Id: i.ToString(CultureInfo.InvariantCulture), Text: lines[i].Heading)).ToList();
        var selected = new Dictionary<WikiSection, HashSet<string>>(ReferenceEqualityComparer.Instance);
        var parents = new Stack<(int Level, HashSet<string> Parts)>();
        foreach (var section in sections)
        {
            while (parents.TryPeek(out var parent) && parent.Level >= section.Level)
                parents.Pop();
            var mine = new HashSet<string>(StringComparer.Ordinal);
            if (section.LeftOut is null && (Guide(section.Root) || Objectives(section.Root)))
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
            }
            if (mine.Count > 0)
                selected[section] = mine;
            parents.Push((section.Level, mine));
        }
        return selected;
    }

    private static void SentOn(StoryPage page, IReadOnlyList<WikiSection> sections, Dictionary<WikiSection, HashSet<string>> selected)
    {
        foreach (var from in sections.Where(selected.ContainsKey).ToList())
            foreach (var anchor in WikiSections.SentTo(from, page.Title))
                if (sections.FirstOrDefault(s => s.Anchor.Equals(anchor, StringComparison.OrdinalIgnoreCase)) is { LeftOut: null } to && to != from)
                    foreach (var s in sections.SkipWhile(s => s != to).TakeWhile(s => s == to || s.Level > to.Level).Where(s => s.LeftOut is null))
                        Of(selected, s).UnionWith(selected[from]);
    }

    private static void ByItem(IReadOnlyList<WikiSection> sections, Dictionary<WikiSection, HashSet<string>> selected, IReadOnlyList<SptQuest> steps,
        IReadOnlyDictionary<string, string> items)
    {
        // An objective's own item by its name: the parts that want it, where they are at most two (one gets it, one reads it).
        var wanted = steps.SelectMany(s => s.Objectives.Where(o => o.Items.Count is > 0 and <= 3).SelectMany(o => o.Items).Distinct()
                .Select(i => items.GetValueOrDefault(i)).OfType<string>().Select(n => (Name: Catalogue.Norm(n), s.Id)))
            .GroupBy(w => w.Name, StringComparer.Ordinal).Select(g => (Name: g.Key, Parts: g.Select(w => w.Id).ToHashSet(StringComparer.Ordinal)))
            .Where(w => w.Parts.Count <= 2).ToDictionary(w => w.Name, w => w.Parts, StringComparer.Ordinal);
        var parents = new Stack<(int Level, HashSet<string> Parts)>();
        foreach (var section in sections)
        {
            while (parents.TryPeek(out var parent) && parent.Level >= section.Level)
                parents.Pop();
            var mine = new HashSet<string>(StringComparer.Ordinal);
            if (section.LeftOut is null && Told(section.Root))
            {
                // A heading only the whole page's guide stands under tells nothing of its parts.
                foreach (var link in section.Level > 2 || WikiSections.IsRequirements(section.Root) ? WikiText.Links(section.Heading + " " + section.Body) : [])
                    if ((wanted.GetValueOrDefault(Catalogue.Norm(link.Target)) ?? wanted.GetValueOrDefault(Catalogue.Norm(link.Shown))) is { } found)
                        mine.UnionWith(found);
                if (mine.Count == 0 && !selected.ContainsKey(section) && parents.TryPeek(out var above))
                    mine.UnionWith(above.Parts);
                if (mine.Count > 0 && (!selected.ContainsKey(section) || WikiSections.IsRequirements(section.Root)))
                    Of(selected, section).UnionWith(mine);
                else if (selected.ContainsKey(section))
                    mine.Clear();
            }
            parents.Push((section.Level, mine));
        }
    }

    private static string IdOf(JsonObject part) => part["id"]!.GetValue<string>();

    // Parts under ids of ours stand at a section of their own, with its sub-sections.
    private static void ByAnchor(IReadOnlyList<WikiSection> sections, Dictionary<WikiSection, HashSet<string>> selected, IReadOnlyList<JsonObject> ours)
    {
        static string Bare(string heading) => heading.TrimEnd('*', ' ');
        foreach (var part in ours)
            if (part["wiki"]?["anchor"]?.GetValue<string>() is { } anchor)
                foreach (var at in sections.Where(s => s.LeftOut is null && Bare(s.Heading) == Bare(anchor)))
                    foreach (var s in sections.SkipWhile(s => s != at).TakeWhile(s => s == at || s.Level > at.Level).Where(s => s.LeftOut is null))
                        Of(selected, s).Add(IdOf(part));
    }

    private static HashSet<string> Of(Dictionary<WikiSection, HashSet<string>> selected, WikiSection section) =>
        selected.TryGetValue(section, out var parts) ? parts : selected[section] = new(StringComparer.Ordinal);
}
