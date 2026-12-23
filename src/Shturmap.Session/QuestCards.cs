using Shturmap.Core;
using Shturmap.Core.Planning;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <param name="Where">Map names, "any map", or empty for work at the trader.</param>
/// <param name="ItemId">An item the objective is about, to picture next to it.</param>
/// <param name="Live">In a raid on this objective's map: how far and which way from the last fix ("121 m · NE"); empty
/// for an objective ticked as done.</param>
/// <param name="Done">The player ticked it as done (<see cref="ObjectiveTicks"/>).</param>
/// <param name="Ticked">Where "done" comes from, in the place of <paramref name="Live"/>: "Done · ticked by you, 4 Oct".</param>
/// <param name="Tickable">Its tick box shows: the quest is active, or the objective is ticked (a tick can always be
/// taken back).</param>
/// <param name="Handover">What its hand-over mark's tooltip says ("Hand over ×3 to Therapist"), when a hand-over of the
/// quest gives what this objective gets (<see cref="Handovers"/>); empty otherwise.</param>
public sealed record CardObjective(string QuestId, string ObjectiveId, ObjectiveKind Kind, string Text, string Where, string? ItemId, string Live,
    bool Done = false, string Ticked = "", bool Tickable = false, string Handover = "")
{
    public string Typed { get; init; } = "";

    public IReadOnlyList<string> QuestIds => [QuestId];

    /// <summary>The item whose icon pictures <see cref="ItemId"/>: a gun's default preset, else the item itself
    /// (<see cref="ItemSources.PictureId"/>).</summary>
    public string? PictureId { get; init; } = ItemId;

    /// <summary>How many of what it gets go to the trader after the raid; 0 without a hand-over.</summary>
    public int HandoverCount { get; init; }

    /// <summary>The trader it goes to (the quest's), pictured in the hand-over mark; null without a hand-over.</summary>
    public string? HandoverTraderId { get; init; }

    /// <summary>What the map's "?" means for it: "One of 4 places it can be"; empty where it has one place, or is done.</summary>
    public string Possible { get; init; } = "";

    /// <summary>The quest item it stashes and where that is got, as the raid card says it: "With: Lab journal, found on
    /// Factory" (<see cref="Planning.QuestItemFrom"/>); empty for any other objective, or one that is done.</summary>
    public string With { get; init; } = "";

    /// <summary>The items of a worded hand-over or find of more than three, any of which will do, behind "Show the
    /// items" ("Hand over 5 of these 38 items"); empty where its words name them (docs/QUESTVIEW.md §7).</summary>
    public IReadOnlyList<string> Alternatives { get; init; } = [];

    /// <summary>Whether two rows say the same, their items too: then the one on screen stays (the app's RowLists).</summary>
    public static bool Same(CardObjective a, CardObjective b) =>
        a == b with { Alternatives = a.Alternatives } && a.Alternatives.SequenceEqual(b.Alternatives);
}

/// <summary>A key or an item to take into the raid for this quest.</summary>
/// <param name="Where">What it is for and where: "to plant · on Streets of Tarkov".</param>
/// <param name="Source">The easiest way to get it ("Prapor LL1 · 18,936 ₽"), or empty.</param>
public sealed record CardNeed(string QuestId, RequirementKind Kind, string ItemId, string Text, string Where, string Source = "")
{
    public IReadOnlyList<string> QuestIds => [QuestId];

    /// <summary>The item whose icon pictures <see cref="ItemId"/>: a gun's default preset, the assembled gun, else the
    /// item itself (<see cref="ItemSources.PictureId"/>; owner, 2026-10-19).</summary>
    public string PictureId { get; init; } = ItemId;

    /// <summary>How many of it the quest needs (the "×3" in <see cref="Text"/>).</summary>
    public int Count { get; init; } = 1;

    /// <summary>What Shturmap learned of having it ("Given with the quest · 25 Sep"; <see cref="StashMarks"/>), or empty.
    /// With a mark, <see cref="Source"/> says where to get the rest, if any.</summary>
    public string Mark { get; init; } = "";

    /// <summary>The mark arrived this moment: its line glows in on the card, as on the BRING row.</summary>
    public bool Fresh { get; init; }

    /// <summary>
    /// Every item the row stands for ("A or B", gear worn together, a weapon class): it is each of them for the linked
    /// highlight, though it pictures <see cref="ItemId"/>, the first. One item for a plain row.
    /// </summary>
    public IReadOnlyList<string> Alternatives { get; init; } = [ItemId];

    /// <summary>The maps it is needed on, by id, as <see cref="Where"/> names them; empty where the quest says none.</summary>
    public IReadOnlyList<string> Maps { get; init; } = [];

    /// <summary>Whether two rows say the same, their items too: then the one on screen stays (the app's RowLists).</summary>
    public static bool Same(CardNeed a, CardNeed b) =>
        a == b with { Alternatives = a.Alternatives, Maps = a.Maps } && a.Alternatives.SequenceEqual(b.Alternatives);
}

/// <summary>A quest named on a card (e.g. one this quest unlocks), to point at for its own card.</summary>
public sealed record CardQuest(string QuestId, string Name, ObjectiveKind Kind, string? TraderId);

/// <summary>Everything the quest card shows: who, what, where, what to bring, and why Shturmap thinks it's active.</summary>
/// <param name="Facts">"Prapor · from level 10 · needed for Kappa".</param>
/// <param name="Status">"Active · from the game log, 26 Sep": where the state came from (docs/DESIGN.md §4.6).</param>
/// <param name="UnlocksMore">"and 3 more" when not all unlocked quests are listed, or empty.</param>
public sealed record QuestCardView(
    string QuestId,
    string Name,
    ObjectiveKind Kind,
    string? TraderId,
    string Facts,
    string Status,
    QuestState State,
    IReadOnlyList<CardObjective> Objectives,
    IReadOnlyList<CardNeed> Needs,
    IReadOnlyList<CardQuest> Unlocks,
    string UnlocksMore,
    string? WikiLink)
{
    public string Eyebrow { get; init; } = "";
    public bool Story { get; init; }

    public string OwnWords { get; init; } = "";
    public string MapNote { get; init; } = "";

    /// <summary>"From the wiki · CC BY-NC-SA" on a story part only the wiki tells of; empty otherwise.</summary>
    public string FromWiki { get; init; } = "";

    public IReadOnlyList<string> QuestIds => [QuestId];

    /// <summary>The player's notes on the quest in this mode, newest first (<see cref="QuestNotes"/>; owner, 2026-10-15);
    /// empty when it has none.</summary>
    public IReadOnlyList<QuestNote> Notes { get; init; } = [];
}

public static partial class QuestCards
{
    private const int ShownUnlocks = 5;

    /// <param name="live">Distance and direction for an objective id, in a raid on its map; null or empty otherwise.</param>
    /// <param name="sources">Where items come from, for one line under each thing to bring.</param>
    /// <param name="ticks">The objectives the player ticked as done, each with its day (<see cref="ObjectiveTicks"/>):
    /// they read as done and say why, and BRING lists only what the open objectives need.</param>
    /// <param name="notes">The player's notes in this mode by quest id (<see cref="SessionSnapshot.QuestNotes"/>): the
    /// card carries its quest's, newest first.</param>
    public static QuestCardView? Build(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, string questId,
        Func<string, string?>? live = null, ItemSources? sources = null, IReadOnlyDictionary<string, DateOnly>? ticks = null,
        IReadOnlyDictionary<string, IReadOnlyList<QuestNote>>? notes = null, StoryView? story = null)
    {
        if (!data.Tasks.TryGetValue(questId, out var task))
            return null;
        var status = quests.GetValueOrDefault(questId);
        story ??= StoryView.None;
        var progress = story.Note(data, quests, task);
        var ownWords = (task.Objectives ?? []).Any(o => story.Words(data, task, o.Id) is not null);
        var objectives = (task.Objectives ?? []).Select(o => story.Words(data, task, o.Id) is { } text ? o with { Description = text } : o).ToList();

        var facts = new List<string> { data.TraderName(task.Trader) };
        if (task.MinPlayerLevel is > 1 and var level)
            facts.Add(SessionTexts.QuestFromLevel(level: level));
        if (task.KappaRequired)
            facts.Add(SessionTexts.QuestForKappa);
        if (task.LightkeeperRequired)
            facts.Add(SessionTexts.QuestForLightkeeper);

        var unlocks = data.Tasks.Values
            .Where(t => t.TaskRequirements?.Any(r => r.Task == questId) == true)
            .OrderBy(t => t.Name, StringComparer.Create(UiLanguage.Culture, ignoreCase: false))
            .Select(t => Reference(data, t, story))
            .ToList();

        return new QuestCardView(
            task.Id,
            task.Story is not null ? story.Name(data, task) : task.Name,
            KindOf(data, task),
            task.Story is not null ? null : task.Trader,
            string.Join(" · ", facts.Where(f => f.Length > 0)),
            progress is null ? StatusText(status) : string.Join(" · ", new[] { progress.Part, progress.Stale ? SessionTexts.StoryStale : null, progress.Line }.OfType<string>()),
            status?.State ?? QuestState.NotStarted,
            // A hand-over of what another objective gets is that objective's mark, not a row of its own; a condition the
            // game keeps out of sight has none.
            objectives.Where(o => !Handovers.Folds(task, o.Id) && !OutOfSight(o))
                .Select(o =>
                {
                    var row = Objective(data, task, o, live?.Invoke(o.Id) ?? "", status?.State == QuestState.Active, ticks, sources);
                    if (story.Words(data, task, o.Id) is not null && task.Objectives!.First(x => x.Id == o.Id) is { } typed)
                    {
                        var fallback = Objective(data, task, typed, "", false, ticks, sources).Text;
                        row = row with { Typed = fallback == row.Text ? "" : fallback };
                    }
                    return row;
                }).ToList(),
            Needs(data, task, sources, quests, ticks),
            unlocks.Take(ShownUnlocks).ToList(),
            unlocks.Count > ShownUnlocks ? SessionTexts.QuestUnlocksMore(count: unlocks.Count - ShownUnlocks) : "",
            task.WikiLink)
        {
            Eyebrow = task.Story is not null
                ? SessionTexts.QuestHeadStory(chapter: task.Story.Chapter is { } chapter && data.Tasks.TryGetValue(chapter, out var head) ? head.Name : task.Name)
                : SessionTexts.QuestHeadTrader(trader: data.TraderName(task.Trader)),
            Story = task.Story is not null,
            Notes = notes?.GetValueOrDefault(questId) ?? [],
            OwnWords = ownWords ? SessionTexts.StoryAsYourGame : "",
            MapNote = task.Story is { Chapter: not null } && objectives.Count == 0
                ? SessionTexts.StoryMapMissing : "",
            FromWiki = task.Story?.WikiLicence is { } licence ? SessionTexts.QuestViewBriefCredit(licence: licence) : "",
        };
    }

    internal static CardQuest Reference(GameData data, ApiTask task, StoryView? story = null) => new(task.Id, task.Story is null ? task.Name : (story ?? StoryView.None).Name(data, task), KindOf(data, task), task.Trader);

    // What the player goes out to do: as the story's record says of a part (docs/QUESTVIEW.md §22), else as the objectives do.
    internal static ObjectiveKind KindOf(GameData data, ApiTask task)
    {
        if (task.Story is not null)
            foreach (var endings in data.QuestCorrections?.StoryEndings ?? [])
                if (endings.Kinds.TryGetValue(task.Id, out var kind))
                    return kind;
        return QuestTaxonomy.QuestKind((task.Objectives ?? []).Select(o => o.Kind));
    }

    private static string StatusText(QuestStatus? status)
    {
        if (status is null)
            return SessionTexts.QuestNotStarted;
        var state = status.State switch
        {
            QuestState.Active => SessionTexts.QuestActive,
            QuestState.Completed => SessionTexts.QuestDone,
            QuestState.Failed => SessionTexts.QuestLost,
            _ => SessionTexts.QuestNotStarted,
        };
        var day = status.At is { } at ? UiLanguage.DayMonth(at) : null;
        var source = status.Source switch
        {
            ObservationSource.Log => SessionTexts.QuestStateFromLog(day: day),
            _ when status.ImpliedBy is { } later => SessionTexts.QuestStateImplied(quest: later),
            _ => null,
        };
        return source is null ? state : $"{state} · {source}";
    }

    /// <summary>"Done · ticked by you, 4 Oct": where an objective's "done" comes from (docs/DESIGN.md §4, "Says why").</summary>
    public static string TickedText(DateOnly day) =>
        day == default ? SessionTexts.TickedByYou : SessionTexts.TickedByYouOn(day: UiLanguage.DayMonth(day));

    /// <summary>
    /// "1 Jan 15:40" (German "1. Jan., 15:40"): when a note was written, in this PC's time, as the language in use
    /// writes a day with its time, as the stash's marks do. Notes aren't edited, so it is when its words were written
    /// (owner, 2026-10-15; docs/DESIGN.md §4, "Quest cards", <i>Notes</i>).
    /// </summary>
    public static string NoteStamp(DateTimeOffset at) => UiLanguage.DayMonthTime(at.LocalDateTime);

    private static CardObjective Objective(GameData data, ApiTask task, ApiObjective o, string live, bool active, IReadOnlyDictionary<string, DateOnly>? ticks,
        ItemSources? sources)
    {
        var kind = o.Kind;
        var where = MapNames(data, MapIds(o));
        if (where.Length == 0 && QuestTaxonomy.WorksAnywhere(kind))
            where = SessionTexts.QuestAnyMap;
        var text = string.IsNullOrWhiteSpace(o.Description) ? Words(data, task, o) : o.Description!;
        if (SaysWhere(data, text, where))
            where = "";
        // How many, where the game's sentence leaves it out ("Eliminate any target"), as the lists' few words say it.
        if (o is { Count: > 1 and var times, Description.Length: > 0, Type: not "globalVariable" } && !SaysNumber(text, times))
            text = SessionTexts.ObjectiveTimes(objective: text, count: times.ToString("N0", UiLanguage.Culture));
        // A story objective the wiki was read for and that any map will do for says so, as a trader quest's does.
        if (task.Story is not null && !MapIds(o).Any())
            where = StoryWhere(o, kind);
        if (Handovers.Optional(task, o))
            text = SessionTexts.ObjectiveOptional(objective: text);
        // More than three items will do: no one item's cell, which with the hand-over's count would read as that many of
        // it; the names stand behind Show the items.
        var alternatives = string.IsNullOrWhiteSpace(o.Description) && Alternatives(data, task, o) is { } names ? names : null;
        var item = alternatives is null ? ItemOf(o) : null;
        var handover = HandoverText(data, task, o.Id);
        var count = HandoverCount(task, o.Id);
        // A ticked objective isn't measured any more: where its distance stood, it says that it is done and why. Its
        // hand-over mark stays: what was got still goes to the trader.
        var row = ticks is not null && ticks.TryGetValue(o.Id, out var day)
            ? new CardObjective(task.Id, o.Id, kind, text, where, item, "", Done: true, Ticked: TickedText(day), Tickable: true, Handover: handover)
            : new CardObjective(task.Id, o.Id, kind, text, where, item, live, Tickable: active, Handover: handover);
        // Where its thing can be at several places, the card says what the map's "?" on each of them means.
        var places = Shturmap.Map.MapContentBuilder.PlacesItCanBe(data, o);
        // A quest item to stash is in no BRING row (it is got in the quest); its objective says what it takes instead
        // (owner, 2026-10-13: One Less Loose End's card didn't name the lab journal as needed).
        var with = !row.Done && Planning.QuestItemFrom(data, task, o) is { } from ? SessionTexts.NeedWith(item: from) : "";
        return row with
        {
            HandoverCount = count,
            HandoverTraderId = count > 0 ? task.Trader : null,
            Possible = row.Done ? "" : places is { } number ? number > 1 ? SessionTexts.QuestPossiblePlaces(count: number) : "" : SessionTexts.QuestSeveralPlaces,
            With = with,
            PictureId = item is null ? null : ItemSources.PictureOf(sources, item),
            Alternatives = alternatives ?? [],
        };
    }

    // Whether a sentence names the number for itself, not as part of a caliber or a name ("5.45x39").
    private static bool SaysNumber(string text, int number) =>
        System.Text.RegularExpressions.Regex.IsMatch(System.Text.RegularExpressions.Regex.Replace(text, @"(?<=\d)[ ,.\u00A0](?=\d{3}(?!\d))", ""), $@"(?<![\w.-]){number}(?![\w-]|\.\d)");

    // A story objective without a map says how its thing is got where the wiki or the game told it, and nothing where it
    // is done nowhere on a map (owner, 2026-12-22; docs/QUESTVIEW.md, "Story sources").
    private static string StoryWhere(ApiObjective o, ObjectiveKind kind) => o.NoMap switch
    {
        _ when Placeless(o) => "",
        NoMapReason.Anywhere when QuestTaxonomy.WorksAnywhere(kind) => SessionTexts.QuestAnyMap,
        NoMapReason.Made => SessionTexts.StoryMade,
        NoMapReason.Given => SessionTexts.StoryFromTrader,
        NoMapReason.Story => SessionTexts.StoryGiven,
        NoMapReason.Unpacked => SessionTexts.StoryUnpacked,
        _ => SessionTexts.StoryMapMissing,
    };

    /// <summary>
    /// Done nowhere on a map: a hand-over, or a condition such as a level, a loyalty, another quest or one the game keeps
    /// to itself. A note or tape to get and read is a condition too, but it lies somewhere. Told by the condition's kind,
    /// never by a missing map, which would hide a gap.
    /// </summary>
    internal static bool Placeless(ApiObjective o) => o is { Type: "giveItem" } or { Type: "condition", Condition: not "CompletableItem" };

    /// <summary>
    /// A condition the game keeps to itself (a story step's game variable), or a line of the game's that only sums up the
    /// part or waits ("Told", from the wiki): no words or place say anything of it to the player, so it stands as no
    /// objective row (docs/QUESTVIEW.md §7).
    /// </summary>
    public static bool OutOfSight(ApiObjective o) =>
        string.IsNullOrWhiteSpace(o.Description) && o is { Type: "condition", Condition: "GlobalVariableValue" or "Told" };

    /// <summary>
    /// The words of an objective the data gives no text for (a story step's, from the corrections file's facts): what
    /// to do, with its items, count, quest, trader, skill or level, the map left to the line under it ("Find Gas
    /// analyzer ×2 in raid", "Hand over 2,000 Dollars", "Complete Falling Skies · part 2", "Reach loyalty level 2 with
    /// Prapor"). Never a type word; never "Find" for what goes to the trader.
    /// </summary>
    internal static string Words(GameData data, ApiTask task, ApiObjective o)
    {
        // More than three to choose from: how many of how many, or all of them, the names behind "Show the items".
        if (Alternatives(data, task, o) is { } many)
        {
            var all = Math.Max(1, o.Count ?? 1) == many.Count;
            var some = Math.Max(1, o.Count ?? 1).ToString("N0", UiLanguage.Culture);
            var choices = many.Count.ToString("N0", UiLanguage.Culture);
            var inRaid = o.FoundInRaid || Handovers.HandoverOf(task, o.Id)?.FoundInRaid == true;
            return (o.Type == "giveItem" || Handovers.HandoverOf(task, o.Id) is not null, inRaid, all) switch
            {
                (true, true, true) => SessionTexts.ObjectiveWordsHandOverAllInRaid(choices: choices),
                (true, false, true) => SessionTexts.ObjectiveWordsHandOverAll(choices: choices),
                (true, true, false) => SessionTexts.ObjectiveWordsHandOverSomeInRaid(count: some, choices: choices),
                (true, false, false) => SessionTexts.ObjectiveWordsHandOverSome(count: some, choices: choices),
                (false, true, true) => SessionTexts.ObjectiveWordsFindAllInRaid(choices: choices),
                (false, false, true) => SessionTexts.ObjectiveWordsFindAll(choices: choices),
                (false, true, false) => SessionTexts.ObjectiveWordsFindSomeInRaid(count: some, choices: choices),
                (false, false, false) => SessionTexts.ObjectiveWordsFindSome(count: some, choices: choices),
            };
        }
        var items = (o.Items ?? []).Distinct().Select(data.ItemName).ToList();
        var item = items.Count == 0 ? null : Planning.Or(items);
        if (item is not null && o.Count is > 1 and var n)
            item = SessionTexts.ItemTimes(item: item, count: n.ToString("N0", UiLanguage.Culture));
        var count = Math.Max(1, o.Count ?? 1);
        var facts = o.ConditionFacts;
        string Quest(string id) => data.Tasks.ContainsKey(id) ? QuestList.NameOf(data, id) : QuestList.MissingName(task, id);
        string Level() => (facts?.Value ?? 0).ToString("0.##", UiLanguage.Culture);
        // What goes to the trader reads as a hand-over, a find whose hand-over folds into it too; money as its amount.
        var handover = o.Type == "findItem" ? Handovers.HandoverOf(task, o.Id) : o.Type == "giveItem" ? o : null;
        var money = (o.Items ?? []) is [var only] && Money.Contains(only)
            ? SessionTexts.ObjectiveWordsHandOverMoney(amount: count.ToString("N0", UiLanguage.Culture), money: data.ItemName(only)) : null;
        return (o.Type, o.Condition) switch
        {
            _ when handover is not null && money is not null => money,
            _ when handover is not null && item is not null => o.FoundInRaid || handover.FoundInRaid
                ? SessionTexts.ObjectiveWordsHandOverInRaid(item: item) : SessionTexts.ObjectiveWordsHandOver(item: item),
            ("visit", _) => SessionTexts.ObjectiveWordsVisit,
            ("findItem", _) when item is not null => o.FoundInRaid ? SessionTexts.ObjectiveWordsFindInRaid(item: item) : SessionTexts.ObjectiveWordsFind(item: item),
            ("plantItem", _) when item is not null => SessionTexts.ObjectiveWordsPlant(item: item),
            ("useItem", _) => item is not null ? SessionTexts.ObjectiveWordsUse(item: item) : SessionTexts.ObjectiveWordsFlare,
            ("shoot", _) => SessionTexts.ObjectiveWordsShoot(count: count),
            ("extract", _) => SessionTexts.ObjectiveWordsExtract(count: count),
            ("condition", "CompletableItem") when item is not null => SessionTexts.ObjectiveWordsGet(item: item),
            ("condition", "Quest") when facts?.Target is { } quest => facts.States switch
            {
                var s when s.Contains("started") => SessionTexts.ObjectiveWordsQuestStart(quest: Quest(quest)),
                var s when s.Contains("completed") && s.Contains("failed") => SessionTexts.ObjectiveWordsQuestEnd(quest: Quest(quest)),
                var s when s.Contains("failed") => SessionTexts.ObjectiveWordsQuestFail(quest: Quest(quest)),
                _ => SessionTexts.ObjectiveWordsQuestComplete(quest: Quest(quest)),
            },
            ("condition", "TraderLoyalty") when data.TraderName(facts?.Target) is { Length: > 0 } trader =>
                SessionTexts.ObjectiveWordsLoyalty(level: Level(), trader: trader),
            ("condition", "Talk") when data.TraderName(facts?.Target) is { Length: > 0 } trader => SessionTexts.ObjectiveWordsTalk(trader: trader),
            ("condition", "TraderStanding") when data.TraderName(facts?.Target) is { Length: > 0 } trader => facts!.Above
                ? SessionTexts.ObjectiveWordsStandingAbove(standing: Level(), trader: trader)
                : SessionTexts.ObjectiveWordsStanding(standing: Level(), trader: trader),
            // The skill by the game's key, its words apart: "StressResistance" is the game's Stress Resistance.
            ("condition", "Skill") when facts?.Target is { } skill =>
                SessionTexts.ObjectiveWordsSkill(skill: SkillWords().Replace(skill, " "), level: Level()),
            ("condition", "HideoutArea") when facts?.Value is not null => SessionTexts.ObjectiveWordsHideout(level: Level()),
            _ => SessionTexts.ObjectiveNoDescription,
        };
    }

    /// <summary>The names of a hand-over's or a find's items where more than three will do, in the data's order; null
    /// where its words name them, joined with "or" (build ruling, 2026-12-19).</summary>
    private static List<string>? Alternatives(GameData data, ApiTask task, ApiObjective o) =>
        o.Type is "giveItem" or "findItem" && (o.Items ?? []).Distinct().ToList() is { Count: > 3 } ids
            ? ids.Select(data.ItemName).ToList() : null;

    // Roubles, dollars and euros: handed over as an amount.
    private static readonly HashSet<string> Money = ["5449016a4bdc2d6f028b456f", "5696686a4bdc2da3298b456a", "569668774bdc2da2298b4568"];

    [System.Text.RegularExpressions.GeneratedRegex("(?<=[a-z])(?=[A-Z])")]
    private static partial System.Text.RegularExpressions.Regex SkillWords();

    /// <summary>The item an objective is about, to picture beside it: what it finds, picks up, marks, uses or wears.</summary>
    public static string? ItemOf(ApiObjective o) =>
        o.Items?.FirstOrDefault() ?? o.QuestItem ?? o.MarkerItem ?? o.UseAny?.FirstOrDefault()
        ?? o.Wearing?.FirstOrDefault()?.FirstOrDefault()?.Id ?? o.UsingWeapon?.FirstOrDefault();

    /// <summary>
    /// How many of what an objective gets go to the quest's trader after the raid, when a hand-over of the quest gives
    /// it (<see cref="Handovers"/>); 0 otherwise.
    /// </summary>
    public static int HandoverCount(ApiTask task, string objectiveId) =>
        Handovers.HandoverOf(task, objectiveId) is { } handover ? Math.Max(1, handover.Count ?? 1) : 0;

    /// <summary>
    /// What the hand-over mark on an objective says in its tooltip, when a hand-over of the quest gives what it gets
    /// (<see cref="Handovers"/>): "Hand over ×3 to Therapist". Empty otherwise.
    /// </summary>
    public static string HandoverText(GameData data, ApiTask task, string objectiveId)
    {
        var count = HandoverCount(task, objectiveId);
        return count == 0 ? "" : SessionTexts.HandoverTo(count: count, trader: data.TraderName(task.Trader));
    }

    /// <summary>
    /// Whether an objective's own text already says where it is: then the line of map names under it would say the
    /// same again ("… on Streets of Tarkov" over "Streets of Tarkov"; the review of 2026-10-04, C2) and is left out.
    /// It does when the sentence names one of the maps as a place, alone or in a list ("on Woods, Ground Zero, or
    /// Customs": <see cref="QuestSynopsis.MapList"/>, which doesn't take "at Factory gate" for the map), and every
    /// name the line would show stands in the text. A text that names only some of its maps keeps the whole line.
    /// The pattern is the data's language's, English or German ("auf Woods, Ground Zero oder Customs"; owner,
    /// 2026-10-11: German cards kept both lines and were several lines longer). In another language both lines stay.
    /// </summary>
    internal static bool SaysWhere(GameData data, string text, string where)
    {
        var shown = where.Split(", ", StringSplitOptions.RemoveEmptyEntries);
        if (shown.Length == 0 || !shown.All(name => text.Contains(name, StringComparison.OrdinalIgnoreCase)))
            return false;
        return QuestSynopsis.MapList(shown, data.Maps.Values.Select(m => m.Name).ToList(), data.Language)?.IsMatch(text) == true;
    }

    internal static IEnumerable<string> MapIds(ApiObjective o) =>
        (o.Maps ?? [])
            .Concat((o.Zones ?? []).Select(z => z.Map))
            .Concat((o.PossibleLocations ?? []).Select(l => l.Map))
            .OfType<string>();

    internal static string MapNames(GameData data, IEnumerable<string> mapIds) => string.Join(", ", MapNameList(data, mapIds));

    // Variants drawn with the same artwork (Ground Zero and Ground Zero 21+) read as one map.
    internal static IReadOnlyList<string> MapNameList(GameData data, IEnumerable<string> mapIds) =>
        mapIds
            .Select(id => data.Maps.GetValueOrDefault(id))
            .OfType<ApiMap>()
            .GroupBy(m => data.DefinitionFor(m.NormalizedName)?.Key ?? m.NormalizedName)
            .Select(g => g.MinBy(m => m.Name.Length)!.Name)
            .Distinct()
            .Order(StringComparer.Create(UiLanguage.Culture, ignoreCase: false))
            .ToList();

    // One thing the quest takes, gathered over its objectives.
    private sealed class Need(RequirementKind kind, IReadOnlyList<string> alternatives)
    {
        public RequirementKind Kind => kind;

        public IReadOnlyList<string> Alternatives => alternatives;

        public int Count { get; set; }

        public List<string> Maps { get; } = [];

        public List<string> Purposes { get; } = [];
    }

    // One row per thing to take, as Plan's BRING counts it (RaidPlanner's requirements): an item used up is added up
    // across the quest's objectives, and a key or item needed on two maps names both. One row per objective, dropped
    // when its text was already there, lost both (the review of 2026-10-04: three "mark" objectives read "MS2000
    // Marker" where Plan said "×3", and a key needed on two maps named the first).
    // An objective ticked as done needs nothing brought any more, and a quest-level key counts only for a map where an
    // open objective is left.
    private static List<CardNeed> Needs(GameData data, ApiTask task, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests,
        IReadOnlyDictionary<string, DateOnly>? ticks = null)
    {
        bool Done(ApiObjective o) => ticks?.ContainsKey(o.Id) == true;
        var anyDone = (task.Objectives ?? []).Any(Done);
        var openMaps = (task.Objectives ?? []).Where(o => !Done(o)).SelectMany(MapIds).ToHashSet(StringComparer.Ordinal);
        var rows = new List<Need>();
        var byKey = new Dictionary<string, Need>(StringComparer.Ordinal);
        void Add(RequirementKind kind, IReadOnlyList<string> alternatives, int count, IEnumerable<string> maps, string purpose)
        {
            if (alternatives.Count == 0)
                return;
            // The same thing again: the same items for the same kind of use. An exit's items are per exit, and what is
            // brought to be used up is one row whatever it is done with ("to plant and to mark").
            var key = $"{kind}:{string.Join("|", alternatives.Order(StringComparer.Ordinal))}{(kind == RequirementKind.Exit ? ":" + purpose : "")}";
            if (!byKey.TryGetValue(key, out var need))
            {
                byKey[key] = need = new Need(kind, alternatives);
                rows.Add(need);
            }
            // Used up each time it is planted or marked: the counts add up. A key, gear and a weapon are taken once,
            // and an exit asks the same whichever objective names it.
            need.Count = kind == RequirementKind.Bring ? need.Count + count : Math.Max(need.Count, count);
            need.Maps.AddRange(maps.Where(m => !need.Maps.Contains(m)).Distinct().ToList());
            if (!need.Purposes.Contains(purpose))
                need.Purposes.Add(purpose);
        }

        foreach (var (o, plan) in (task.Objectives ?? []).Zip(Planning.ToPlan(task, data).Objectives))
        {
            if (Done(o))
                continue;
            var maps = (o.Maps ?? []).Concat((o.Zones ?? []).Select(z => z.Map)).OfType<string>().ToList();
            foreach (var keys in plan.Keys)
                Add(RequirementKind.Key, keys, 1, maps, SessionTexts.PurposeKey);
            foreach (var (item, count) in plan.Bring)
                Add(RequirementKind.Bring, [item], count, maps, o.Type switch
                {
                    "plantItem" => SessionTexts.PurposePlant,
                    "mark" => SessionTexts.PurposeMark,
                    "useItem" => SessionTexts.PurposeUse,
                    _ => SessionTexts.PurposeBring,
                });
            if (plan.Wear is { Count: > 0 } wear)
                Add(RequirementKind.Wear, wear.SelectMany(s => s).Distinct().ToList(), 1, maps, SessionTexts.PurposeWear);
            if (plan.Weapons is { Count: > 0 } weapons)
                Add(RequirementKind.Weapon, weapons, 1, maps, SessionTexts.PurposeUse);
            if (plan.Mods is { Count: > 0 } mods)
                Add(RequirementKind.WeaponMods, mods.SelectMany(s => s).Distinct().ToList(), 1, maps, SessionTexts.PurposeFit);
            foreach (var (item, count) in plan.ExitItems ?? [])
                Add(RequirementKind.Exit, [item], count, maps, SessionTexts.PurposeLeave(exit: plan.Exit));
        }
        // A key an objective names is that objective's row above, with its alternatives ("306 or 308"); the quest's own
        // list repeats those keys one by one, so only a key no objective names is added from it (Planning.QuestOnlyKeys;
        // the review of 2026-10-04, A33: "306 or 308" stood beside "306" and "308").
        var named = (task.Objectives ?? []).SelectMany(o => o.RequiredKeys ?? []).SelectMany(k => k).ToHashSet(StringComparer.Ordinal);
        foreach (var needed in task.NeededKeys ?? [])
        {
            if (anyDone && needed.Map is not null && !openMaps.Contains(needed.Map))
                continue;
            foreach (var key in (needed.Keys ?? []).Where(k => !named.Contains(k)))
                Add(RequirementKind.Key, [key], 1, needed.Map is null ? [] : [needed.Map], SessionTexts.PurposeKey);
        }

        var needs = new List<CardNeed>();
        foreach (var need in rows)
        {
            var names = need.Alternatives.Select(data.ItemName).Distinct().ToList();
            var text = need.Kind switch
            {
                RequirementKind.Wear or RequirementKind.WeaponMods => Planning.GearText(data, need.Alternatives),
                RequirementKind.Weapon => Planning.WeaponText(data, sources, need.Alternatives),
                _ => Planning.OneOf(names),
            };
            if (need.Count > 1)
                text = SessionTexts.ItemTimes(count: need.Count.ToString("N0", UiLanguage.Culture), item: text);
            var where = MapNames(data, need.Maps);
            var why = string.Join(" · ", new[] { Planning.And(need.Purposes), where.Length > 0 ? SessionTexts.QuestNeedOn(maps: where) : "" }.Where(p => p.Length > 0));
            // Two lists that read the same (a weapon class given twice with one preset more) stay one row.
            if (!needs.Any(n => n.Kind == need.Kind && n.Text == text && n.Where == why))
            {
                needs.Add(new CardNeed(task.Id, need.Kind, need.Alternatives[0], text, why, ItemCards.BestOf(data, sources, need.Alternatives, quests))
                {
                    Alternatives = need.Alternatives.Distinct(StringComparer.Ordinal).ToList(),
                    Count = Math.Max(1, need.Count),
                    Maps = need.Maps,
                    PictureId = ItemSources.PictureOf(sources, need.Alternatives[0]),
                });
            }
        }
        return needs;
    }
}
