using System.Runtime.CompilerServices;
using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>
/// What the quest view reads once per catalogue and language (docs/QUESTVIEW.md §3, §6): Kappa's set by the game's 1.0
/// rule, the names that tell two quests of one name apart, the map menu's maps and what each quest leads to.
/// </summary>
internal sealed class QuestFacts
{
    /// <summary>The Kappa container's item id: the quest whose reward it is gives Kappa (§6, owner, 2026-12-18).</summary>
    public const string KappaContainer = "5c093ca986f7740a1867ab12";

    private static readonly ConditionalWeakTable<GameData, QuestFacts> Cache = new();

    /// <summary>A map of the menu: its key, its name and the map ids it stands for.</summary>
    public sealed record MapGroup(string Key, string Name, IReadOnlySet<string> Ids, string NormalizedName);

    private QuestFacts(GameData data)
    {
        Language = UiLanguage.Code;
        KappaGoal = data.Tasks.Values.FirstOrDefault(t => t.FinishRewards?.Items?.Any(i => i.Item == KappaContainer) == true)?.Id;
        Kappa = KappaGoal is null ? new HashSet<string>(StringComparer.Ordinal) : Before(data, KappaGoal);
        LeadsTo = data.Tasks.Values
            .SelectMany(t => (t.TaskRequirements ?? []).Select(r => r.Task).Distinct(StringComparer.Ordinal).Select(need => (need, t.Id)))
            .ToLookup(x => x.need, x => x.Id, StringComparer.Ordinal);
        Chapters = data.Tasks.Values.Where(t => t.Story is { Chapter: null })
            .ToDictionary(c => c.Id, c => StoryPartOrder.Order(c.Id,
                (c.Story!.Steps ?? []).Where(s => data.Tasks.GetValueOrDefault(s)?.Story?.Chapter == c.Id).ToList(),
                id => (data.Tasks[id].TaskRequirements ?? []).Select(r => r.Task), id => data.Tasks[id].Story!.WikiLicence is not null), StringComparer.Ordinal);
        ChapterOf = Chapters.SelectMany(c => c.Value.Select(step => (step, c.Key))).DistinctBy(x => x.step)
            .ToDictionary(x => x.step, x => x.Key, StringComparer.Ordinal);
        StoryWaits = Waits(data, Chapters);
        Story = StoryList(data, Chapters);
        var labels = TwinLabels(data);
        foreach (var (id, label) in StepLabels(data, Chapters))
            labels[id] = label;
        Labels = labels;
        Maps = MapGroups(data);
    }

    public string Language { get; }

    /// <summary>The quest whose reward is the Kappa container, the first in catalogue order; null where none is.</summary>
    public string? KappaGoal { get; }

    /// <summary>Kappa's 1.0 set: that quest, its direct needs and everything they need (§6).</summary>
    public IReadOnlySet<string> Kappa { get; }

    /// <summary>For each quest, the quests that need it, in catalogue order.</summary>
    public ILookup<string, string> LeadsTo { get; }

    /// <summary>The names of quests that share theirs with another, and of story steps, as the view shows them (§3).</summary>
    public IReadOnlyDictionary<string, string> Labels { get; }

    public IReadOnlyList<MapGroup> Maps { get; }

    /// <summary>The Story group's quests in order (§3): each chapter in catalogue order with its steps after it in the
    /// chapter's order, then any story quest no chapter lists, in catalogue order.</summary>
    public IReadOnlyList<string> Story { get; }

    /// <summary>Each story chapter's steps in play order.</summary>
    public IReadOnlyDictionary<string, IReadOnlyList<string>> Chapters { get; }

    /// <summary>The chapter that lists a story step.</summary>
    public IReadOnlyDictionary<string, string> ChapterOf { get; }

    /// <summary>
    /// For a story part, the parts of its chapter that end by its start (§19): a part whose only objective is that this one
    /// starts, as while a trader takes his time. While one of those is active, this part can't have started.
    /// </summary>
    public ILookup<string, string> StoryWaits { get; }

    /// <summary>The facts of a catalogue in the language in use.</summary>
    public static QuestFacts Of(GameData data)
    {
        if (Cache.TryGetValue(data, out var facts) && facts.Language == UiLanguage.Code)
            return facts;
        facts = new QuestFacts(data);
        Cache.AddOrUpdate(data, facts);
        return facts;
    }

    private static ILookup<string, string> Waits(GameData data, IReadOnlyDictionary<string, IReadOnlyList<string>> chapters) =>
        chapters.Values.SelectMany(steps => steps.Select(waiter => (waiter, next: StartsWhenOver(data.Tasks[waiter])))
                .Where(w => w.next is not null && w.next != w.waiter && steps.Contains(w.next)))
            .ToLookup(w => w.next!, w => w.waiter, StringComparer.Ordinal);

    // The quest whose start is all a part waits for: its one objective is met once that quest is started, or already failed.
    private static string? StartsWhenOver(ApiTask task) =>
        task.Objectives is [{ Type: "condition", Condition: "Quest", ConditionFacts: { Target: { } target, States: var states } }]
            && states.Contains("started") && states.All(s => s is "started" or "failed") ? target : null;

    private static List<string> StoryList(GameData data, IReadOnlyDictionary<string, IReadOnlyList<string>> chapters)
    {
        var order = new List<string>();
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (chapter, steps) in chapters)
        {
            if (placed.Add(chapter))
                order.Add(chapter);
            order.AddRange(steps.Where(placed.Add));
        }
        order.AddRange(data.Tasks.Values.Where(t => t.Story is not null && placed.Add(t.Id)).Select(t => t.Id));
        return order;
    }

    // A story step's name (§3): its 1-based place in play order; an unlisted step keeps its own name.
    private static IEnumerable<(string Id, string Label)> StepLabels(GameData data, IReadOnlyDictionary<string, IReadOnlyList<string>> chapters)
    {
        foreach (var (chapter, steps) in chapters)
            for (var i = 0; i < steps.Count; i++)
                yield return (steps[i], SessionTexts.QuestViewStoryPart(chapter: data.Tasks[chapter].Name, number: i + 1));
    }

    // A quest and everything it needs, followed through all its needs, each quest once (so a cycle ends); a need the data
    // lacks is left out.
    private static HashSet<string> Before(GameData data, string questId)
    {
        var set = new HashSet<string>(StringComparer.Ordinal);
        var stack = new Stack<string>([questId]);
        while (stack.Count > 0)
        {
            var id = stack.Pop();
            if (!data.Tasks.TryGetValue(id, out var task) || !set.Add(id))
                continue;
            foreach (var need in task.TaskRequirements ?? [])
                stack.Push(need.Task);
        }
        return set;
    }

    // Every map an objective names, in the data's order; variants drawn with one artwork are one choice, named by the
    // shortest of their names, as the quest card names them.
    private static List<MapGroup> MapGroups(GameData data)
    {
        var named = data.Tasks.Values.SelectMany(t => t.Objectives ?? []).SelectMany(QuestCards.MapIds).ToHashSet(StringComparer.Ordinal);
        return data.Maps.Values.Where(m => named.Contains(m.Id))
            .GroupBy(m => data.DefinitionFor(m.NormalizedName)?.Key ?? m.NormalizedName)
            .Select(g => new MapGroup(g.Key, g.MinBy(m => m.Name.Length)!.Name, g.Select(m => m.Id).ToHashSet(StringComparer.Ordinal), g.MinBy(m => m.Name.Length)!.NormalizedName))
            .ToList();
    }

    /// <summary>
    /// Two quests with one name (owner, 2026-12-18; §3): the name carries what tells them apart. Another trader:
    /// "{quest} · {trader}"; the same trader and factions apart: "· BEAR only" / "· USEC only"; otherwise one level of what
    /// it follows, "· after {needed quest}", the first quest it needs that its twin does not (else its first need); where
    /// that still leaves two equal names, its maps follow, and only where they are equal too the next level of what it
    /// follows comes in (build ruling, 2026-12-18).
    /// </summary>
    private static Dictionary<string, string> TwinLabels(GameData data)
    {
        var labels = new Dictionary<string, string>(StringComparer.Ordinal);
        // Story steps are named by their chapter (StepLabels), and chapters stand in a group of their own.
        foreach (var group in data.Tasks.Values.Where(t => t.Story is null).GroupBy(t => t.Name, StringComparer.Ordinal).Where(g => g.Count() > 1))
        {
            var twins = group.ToList();
            var after = new Dictionary<string, (ApiTask Need, string Label)>(StringComparer.Ordinal);
            foreach (var quest in twins)
            {
                var others = twins.Where(t => t.Id != quest.Id).ToList();
                if (others.All(t => t.Trader != quest.Trader))
                {
                    labels[quest.Id] = SessionTexts.QuestViewTwinTrader(quest: quest.Name, trader: data.TraderName(quest.Trader));
                    continue;
                }
                var sameTrader = others.Where(t => t.Trader == quest.Trader).ToList();
                if (Faction(quest) is { } faction && sameTrader.All(t => Faction(t) != faction))
                {
                    labels[quest.Id] = faction == "BEAR" ? SessionTexts.QuestViewTwinBear(quest: quest.Name) : SessionTexts.QuestViewTwinUsec(quest: quest.Name);
                    continue;
                }
                if (FirstOwnNeed(data, quest, sameTrader) is { } need)
                    after[quest.Id] = (need, SessionTexts.QuestViewTwinAfter(quest: quest.Name, neededQuest: need.Name));
            }

            // Equal labels: the maps follow; equal maps too, the next level of what it follows.
            foreach (var same in after.GroupBy(a => a.Value.Label, StringComparer.Ordinal))
            {
                if (same.Count() == 1)
                {
                    labels[same.First().Key] = same.First().Value.Label;
                    continue;
                }
                var maps = same.ToDictionary(a => a.Key, a => QuestList.List(QuestCards.MapNameList(data, (data.Tasks[a.Key].Objectives ?? []).SelectMany(QuestCards.MapIds))));
                foreach (var (id, (need, label)) in same)
                {
                    var quest = data.Tasks[id];
                    if (maps[id].Length > 0 && same.Count(o => maps[o.Key] == maps[id]) == 1)
                    {
                        labels[id] = SessionTexts.QuestViewTwinAfterMaps(quest: quest.Name, neededQuest: need.Name, maps: maps[id]);
                        continue;
                    }
                    var twinNeeds = same.Where(o => o.Key != id).Select(o => o.Value.Need).ToList();
                    labels[id] = FirstOwnNeed(data, need, twinNeeds) is { } earlier && twinNeeds.All(t => t.Id != need.Id)
                        ? SessionTexts.QuestViewTwinAfterAfter(quest: quest.Name, neededQuest: need.Name, earlierQuest: earlier.Name)
                        : label;
                }
            }
        }
        return labels;
    }

    private static string? Faction(ApiTask task) => task.FactionName is "BEAR" or "USEC" ? task.FactionName : null;

    // The first quest it needs that none of the others needs, by id; else its first need; null where it needs none the data has.
    private static ApiTask? FirstOwnNeed(GameData data, ApiTask quest, IReadOnlyList<ApiTask> others)
    {
        var needs = (quest.TaskRequirements ?? []).Select(r => data.Tasks.GetValueOrDefault(r.Task)).OfType<ApiTask>().ToList();
        var theirs = others.SelectMany(o => o.TaskRequirements ?? []).Select(r => r.Task).ToHashSet(StringComparer.Ordinal);
        return needs.FirstOrDefault(n => !theirs.Contains(n.Id)) ?? needs.FirstOrDefault();
    }
}
