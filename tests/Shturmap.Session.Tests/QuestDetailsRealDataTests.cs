using System.Text.RegularExpressions;
using Shturmap.Core;
using Shturmap.Core.Logs;
using Shturmap.Core.Planning;
using Shturmap.Core.Quests;
using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;
using Shturmap.Map;

namespace Shturmap.Session.Tests;

// The quest view's details over the real catalogue (docs/QUESTVIEW.md §7): tarkov.dev's quests from the local cache with
// the repository's corrections file laid over them, story chapters and steps included. Every quest's details build,
// every objective reads as a sentence, every need and unlock names a quest, and no section stands empty. Made-up story
// quests passed while the real ones read "Trader" for each objective; this reads what the player gets. Skipped without
// the cache; nothing of the data is printed but ids and the app's own words.
public partial class QuestDetailsRealDataTests
{
    private sealed class Offline : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            throw new HttpRequestException("offline: the test reads the cache only");
    }

    private static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Shturmap.slnx")))
                return dir.FullName;
        throw new DirectoryNotFoundException("Repository root not found from " + AppContext.BaseDirectory);
    }

    private static async Task<GameData> CachedData(GameMode mode)
    {
        var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Shturmap", "cache", "tarkov-dev");
        if (!File.Exists(Path.Combine(cache, GameData.Slug(mode) + "_tasks.json")))
            Assert.Skip($"No tarkov.dev cache at {cache}: run Shturmap or shturmap-cli once to download it.");
        // The repository's corrections file as the build's copy; a downloaded copy of an earlier run gives way to it.
        var file = Path.Combine(RepositoryRoot(), "data", "quest-corrections.json");
        try
        {
            return await new GameDataLoader(new CachedHttp(new HttpClient(new Offline()), cache), file).LoadAsync(mode, "en", TestContext.Current.CancellationToken);
        }
        catch (HttpRequestException e)
        {
            Assert.Skip("The tarkov.dev cache is incomplete: " + e.Message);
            throw;
        }
    }

    [GeneratedRegex("^[0-9a-f]{24}$")]
    private static partial Regex GameId();

    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public async Task On_the_real_data_every_quest_s_details_read_whole(GameMode mode)
    {
        var data = await CachedData(mode);
        Assert.True(QuestList.HasStory(data), "The corrections file's story chapters didn't reach the catalogue.");
        var kindWords = Enum.GetValues<ObjectiveKind>().Select(QuestTaxonomy.Label).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var problems = new List<string>();
        var none = new Dictionary<string, QuestStatus>();
        foreach (var task in data.Tasks.Values)
        {
            var name = $"{QuestList.NameOf(data, task.Id)} ({task.Id})";
            if (QuestList.Details(data, null, none, task.Id) is not { } details)
            {
                problems.Add($"{name}: no details");
                continue;
            }
            foreach (var o in details.Card.Objectives)
                if (string.IsNullOrWhiteSpace(o.Text) || kindWords.Contains(o.Text.Trim()) || GameId().IsMatch(o.Text.Trim())
                    || o.Text.Contains(SessionTexts.ObjectiveNoDescription, StringComparison.Ordinal))
                    problems.Add($"{name}: objective {o.ObjectiveId} reads \"{o.Text}\"");
            // tarkov.dev leaves some quest items out; the corrections file names those a source names.
            foreach (var o in details.Card.Objectives.Concat(details.Parts.SelectMany(p => p.Objectives)))
                if (o.Text.Contains(data.ItemName(""), StringComparison.Ordinal))
                    problems.Add($"{name}: objective {o.ObjectiveId} reads \"{o.Text}\"");
            // What goes to the trader reads as a hand-over where the app words it, never as a find.
            foreach (var o in details.Card.Objectives.Concat(details.Parts.SelectMany(p => p.Objectives)))
                if (data.Tasks[o.QuestId].Objectives?.FirstOrDefault(x => x.Id == o.ObjectiveId) is { } api && string.IsNullOrWhiteSpace(api.Description)
                    && (api.Type == "giveItem" || o.HandoverCount > 0) && !o.Text.StartsWith("Hand over", StringComparison.Ordinal))
                    problems.Add($"{name}: hand-over {o.ObjectiveId} reads \"{o.Text}\"");
            // More than three items to choose from: the count in its words and the names behind Show the items.
            foreach (var o in details.Card.Objectives.Concat(details.Parts.SelectMany(p => p.Objectives)))
                if (data.Tasks[o.QuestId].Objectives?.FirstOrDefault(x => x.Id == o.ObjectiveId) is { Type: "giveItem" or "findItem" } api
                    && string.IsNullOrWhiteSpace(api.Description) && (api.Items ?? []).Distinct().Count() is > 3 and var many
                    && (o.Alternatives.Count != many || o.ItemId is not null || !o.Text.Contains($"these {many} items", StringComparison.Ordinal)))
                    problems.Add($"{name}: {o.ObjectiveId} of {many} items reads \"{o.Text}\" with {o.Alternatives.Count} behind its link");
            foreach (var link in details.Needs.Concat(details.Opens))
                if (string.IsNullOrWhiteSpace(link.Text) || GameId().IsMatch(link.Text.Split(':')[0].Trim()))
                    problems.Add($"{name}: a need or unlock reads \"{link.Text}\"");
            // Objectives: a quest whose data has some shows them, or the line that its conditions are the game's own; a
            // chapter shows its parts.
            if (task.Story is { Steps.Count: > 0 })
            {
                if (details.Parts.Count == 0)
                    problems.Add($"{name}: a chapter without its parts");
            }
            else if ((task.Objectives ?? []).Count > 0 && details.Card.Objectives.Count == 0 && details.Unseen.Length == 0)
                problems.Add($"{name}: no objective shown");
            foreach (var part in details.Parts)
                if (string.IsNullOrWhiteSpace(part.Link.Text) || GameId().IsMatch(part.Link.Text)
                    || part.Objectives.Count == 0 && part.Unseen.Length == 0)
                    problems.Add($"{name}: part {part.Link.QuestId} reads \"{part.Link.Text}\" with {part.Objectives.Count} objectives");
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
    }

    // Work on a map is in that map's lists, whatever type the data gives it: every objective of a story part that names a
    // map or a place there is drawn and listed on the map, the part is planned for it and can be marked for a raid there.
    // What is done nowhere on a map, a hand-over or a condition to reach, is no map's work even where its words name one.
    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public async Task On_the_real_data_every_story_part_with_something_to_do_on_a_map_is_listed_and_can_be_marked_there(GameMode mode)
    {
        var data = await CachedData(mode);
        var problems = new List<string>();
        var checks = 0;
        foreach (var part in data.Tasks.Values.Where(t => t.Story is { Chapter: not null }))
        {
            var name = $"{QuestList.NameOf(data, part.Id)} ({part.Id})";
            var plans = Planning.Suggest(data, [part.Id]);
            foreach (var o in part.Objectives ?? [])
            {
                if (o is { Type: "giveItem" } or { Type: "condition", Condition: not "CompletableItem" })
                {
                    if (QuestTaxonomy.InRaid(o.Kind))
                        problems.Add($"{name}: {o.Id}, done nowhere on a map, counts as {o.Kind}");
                    continue;
                }
                foreach (var map in (o.Maps ?? []).Concat((o.Zones ?? []).Select(z => z.Map)).Concat((o.PossibleLocations ?? []).Select(l => l.Map))
                    .OfType<string>().Distinct().Where(m => data.Maps.TryGetValue(m, out var known) && data.DefinitionFor(known.NormalizedName) is not null))
                {
                    checks++;
                    if (!QuestTaxonomy.InRaid(o.Kind))
                        problems.Add($"{name}: {o.Id} on {data.Maps[map].Name} counts as {o.Kind}");
                    if (Shturmap.Map.MapContentBuilder.Build(data, map, [part.Id], new HashSet<string>()).Objectives.All(x => x.Objective.Id != o.Id))
                        problems.Add($"{name}: {o.Id} isn't in {data.Maps[map].Name}'s list");
                    if (!Planning.CanMark(plans, [], Planning.PickKey(data, data.Maps[map].NormalizedName), part.Id))
                        problems.Add($"{name} can't be marked on {data.Maps[map].Name}");
                }
            }
        }
        Assert.True(checks > 200, $"Only {checks} objectives on a map: is the corrections file read?");
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
    }

    // "One of 3 places it can be" never counts fewer places than the maps the objective names, and the line stands exactly
    // where the map has a "?".
    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public async Task On_the_real_data_no_number_of_places_is_smaller_than_the_objective_s_maps(GameMode mode)
    {
        var data = await CachedData(mode);
        var problems = new List<string>();
        var several = new List<string>();
        foreach (var task in data.Tasks.Values)
        {
            var rows = QuestList.Details(data, null, new Dictionary<string, QuestStatus>(), task.Id)?.Card.Objectives.ToDictionary(r => r.ObjectiveId) ?? [];
            foreach (var o in task.Objectives ?? [])
            {
                if (!rows.TryGetValue(o.Id, out var row))
                    continue;
                var maps = (o.Maps ?? []).Select(m => data.Maps.GetValueOrDefault(m)?.NormalizedName).OfType<string>()
                    .Select(m => data.DefinitionFor(m)?.Key ?? m).Distinct().Count();
                if (Number().Match(row.Possible) is { Success: true } number && int.Parse(number.Value) < maps)
                    problems.Add($"{task.Id} {o.Id}: \"{row.Possible}\" on {maps} maps");
                if (row.Possible == SessionTexts.QuestSeveralPlaces)
                    several.Add(o.Id);
                var marks = (o.PossibleLocations ?? []).Select(l => l.Map).OfType<string>().Where(data.Maps.ContainsKey).Distinct()
                    .SelectMany(m => MapContentBuilder.Build(data, m, [task.Id], new HashSet<string>()).Markers).Where(m => m.Id.StartsWith($"objective:{o.Id}:", StringComparison.Ordinal)).ToList();
                if (marks.Count > 0 && marks.Any(m => m.Kind == MarkerKind.PossibleLocation) != row.Possible.Length > 0)
                    problems.Add($"{task.Id} {o.Id}: \"{row.Possible}\" doesn't go with its {marks.Count} markers");
            }
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
        // Batya's patch, which lies on four maps, three of them with a known place.
        Assert.Contains("68dea804e88b45b0ecefa10d", several);
    }

    [GeneratedRegex(@"\d+")]
    private static partial Regex Number();

    // A story part's row in Plan says what is open there, in the words NEXT says in a raid; the same phrases make the
    // raid's row and the short card.
    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public async Task On_the_real_data_every_story_part_s_row_says_what_is_open_there(GameMode mode)
    {
        var data = await CachedData(mode);
        var quests = data.Tasks.Values.Select(Planning.ToPlan).ToList();
        var problems = new List<string>();
        var said = new Dictionary<string, string>();
        foreach (var map in Planning.Maps(data))
        {
            var plan = RaidPlanner.Plan(quests, map);
            var planned = plan.Finish.Concat(plan.Progress).ToList();
            foreach (var (row, quest) in Planning.Rows(data, planned, map).Zip(planned))
            {
                var task = data.Tasks[row.QuestId];
                if (task.Story is null)
                    continue;
                var objectives = quest.Objectives.Select(o => task.Objectives!.First(a => a.Id == o.Id)).ToList();
                var next = objectives.Select(o => GameSession.ObjectiveText(o, optional: false, data, task)).Distinct().ToList();
                var phrases = Planning.ObjectiveSynopses(data, objectives.Select(o => new ObjectiveOnMap(task, o, [], false)), map.MapIds.ToHashSet());
                if (row.Synopsis.Length == 0 || row.Synopsis.Contains(SessionTexts.ObjectiveNoDescription, StringComparison.Ordinal)
                    || next is [var only] && row.Synopsis != only
                    || !objectives.All(o => phrases.GetValueOrDefault(o.Id) == GameSession.ObjectiveText(o, optional: false, data, task)))
                    problems.Add($"{map.Name}: {row.Name} says \"{row.Synopsis}\", NEXT \"{string.Join("\", \"", next)}\"");
                said[row.QuestId] = row.Synopsis;
            }
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));
        Assert.Equal("Get Bogatyrs patch", said.GetValueOrDefault("68d6894a05ab6c954c01f65e"));
    }

    // What the details draw beside the quest's own data, from the corrections file: where the sources differ, the raid
    // brief and the pictures, at home and in a raid on each map. A kind of fact these can't read throws, and the pane
    // stays empty.
    [Theory]
    [InlineData(GameMode.Pve)]
    [InlineData(GameMode.Pvp)]
    public async Task On_the_real_data_what_every_quest_s_details_draw_from_the_corrections_file_reads(GameMode mode)
    {
        var data = await CachedData(mode);
        string?[] maps = [null, .. data.Maps.Keys];
        var problems = new List<string>();
        foreach (var quest in data.Tasks.Keys)
        {
            try
            {
                foreach (var difference in QuestSources.Of(data, quest))
                    if (difference.Mark.Length == 0 || difference.Line.Split(' ', '.', ',', ':', '"').Any(w => GameId().IsMatch(w)))
                        problems.Add($"{quest}: sources differ in {difference.Kind} as \"{difference.Line}\"");
                var brief = data.RaidBrief(quest, "en");
                if (brief is not null && brief.Lines.Any(l => string.IsNullOrWhiteSpace(l.Text)))
                    problems.Add($"{quest}: an empty line in its brief");
                var sets = data.PictureSets(quest);
                var details = QuestList.Details(data, null, new Dictionary<string, QuestStatus>(), quest);
                foreach (var map in maps)
                {
                    // Each picture once under the rows, and none of a picture's objectives with a row left without all of them.
                    if (details is not null)
                    {
                        var rows = details.Card.Objectives.Select(o => o.ObjectiveId).ToList();
                        var laid = QuestWikiPlaces.Ordered(data, quest, sets, map).Where(s => rows.Contains(s.Objective)).ToList();
                        var once = QuestPictureShelf.Once(QuestPictureShelf.Plan(laid, _ => null, offline: false, inRaid: map is not null), rows).Sets.SelectMany(s => s.Frames).Select(f => f.Picture.File).ToList();
                        if (once.Count != once.Distinct(StringComparer.OrdinalIgnoreCase).Count()
                            || !once.ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(laid.SelectMany(s => s.Pictures).Select(p => p.File)))
                            problems.Add($"{quest}: its pictures aren't each shown once on {map}");
                    }
                    // In a raid no key is lost from what to keep, and a row never leads with another map's while one is for this.
                    if (map is not null && details is not null)
                    {
                        var ids = data.MapIdsSharing(data.Maps[map].NormalizedName);
                        var keep = RaidDetails.Keep(details, data, ids);
                        if (keep.Count != details.Card.Needs.Count
                            || !keep.SelectMany(n => n.Alternatives).ToHashSet().SetEquals(details.Card.Needs.SelectMany(n => n.Alternatives)))
                            problems.Add($"{quest}: what to keep loses items on {map}");
                        foreach (var need in keep.Where(n => n.Kind == RequirementKind.Key && n.Maps.Any(ids.Contains)))
                            if (need.Alternatives.Any(k => Opens(k, ids)) && !Opens(need.ItemId, ids))
                                problems.Add($"{quest}: {need.Text} leads with another map's key on {map}");
                    }
                    if (brief is not null && QuestWikiPlaces.Ordered(data, brief, map).Lines.Count != brief.Lines.Count)
                        problems.Add($"{quest}: its brief loses lines on {map}");
                    if (QuestWikiPlaces.Ordered(data, quest, sets, map).Sum(s => s.Pictures.Count) != sets.Sum(s => s.Pictures.Count))
                        problems.Add($"{quest}: its pictures don't all show on {map}");
                }
            }
            catch (Exception e)
            {
                problems.Add($"{quest}: {e.GetType().Name}: {e.Message}");
            }
        }
        Assert.True(problems.Count == 0, $"{problems.Count} problems:\n" + string.Join("\n", problems.Take(60)));

        bool Opens(string key, IReadOnlySet<string> ids) => ids.Any(id => (data.Maps[id].Locks ?? []).Any(l => l.Key == key));
    }
}
