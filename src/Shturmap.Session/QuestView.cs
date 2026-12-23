using System.Globalization;
using System.Runtime.CompilerServices;
using Shturmap.Core;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

/// <summary>
/// The quest view's state chips (docs/QUESTVIEW.md §3, *State filters*). Available and Locked are not offered: the logs
/// give no quest either state; Could start takes Available's place (owner, 2026-12-18), and Locked has no rule.
/// </summary>
public enum QuestChip
{
    Active,
    CouldStart,
    Done,
    Kappa,
}

/// <summary>What the logs say of a quest, as the quest view marks it (docs/QUESTVIEW.md §3, §11).</summary>
public enum QuestMark
{
    /// <summary>No resolved observation, and a quest need the logs don't show met: Not seen yet, without a state mark
    /// (owner, 2026-12-18).</summary>
    NotSeen,

    /// <summary>No resolved observation, every quest need met by the states the logs show: an estimate from the quest
    /// data, never Available; level and loyalty never decide it (owner, 2026-12-18).</summary>
    CouldStart,
    Active,

    /// <summary>Completed in the log, or implied by a later quest that needs it.</summary>
    Done,

    /// <summary>Failed in the log: the word Failed, in none of the state chips (owner, 2026-12-13).</summary>
    Failed,

    /// <summary>A story chapter or step the logs haven't shown and no screenshot shows done: its story progress (§19,
    /// <see cref="QuestRow.Progress"/>) stands where a state would, with no state mark and in no state chip or goal count
    /// (§3, *Honest states*). A story quest the logs do show keeps its state.</summary>
    Story,
}

/// <summary>The list's filters: any number of chips (OR), one trader or <see cref="Story"/> (null for all), the search's
/// text, a map (the key of <see cref="QuestMapChoice"/>, null for all maps) and an item chosen among the search's
/// suggestions, its token (§18); they combine with AND (docs/QUESTVIEW.md §3).</summary>
public sealed record QuestFilter(IReadOnlySet<QuestChip> Chips, string? Trader, string Search, string? Map = null, string? Item = null)
{
    public string? Chapter { get; init; }

    public static QuestFilter None { get; } = new(new HashSet<QuestChip>(), null, "");

    /// <summary>The Story button's value in the trader's slot (§3): only the Story group. Story replaces a portrait and a
    /// portrait replaces it.</summary>
    public const string Story = "story";

    /// <summary>The search's text as it matches: trimmed.</summary>
    public string Query => Search.Trim();

    public QuestFilter WithChip(QuestChip chip)
    {
        var chips = new HashSet<QuestChip>(Chips);
        if (!chips.Remove(chip))
            chips.Add(chip);
        return this with { Chips = chips };
    }

    /// <summary>A portrait clicked: that trader's quests, or all again when it is the one held.</summary>
    public QuestFilter WithTrader(string trader) => this with { Trader = Trader == trader && Chapter is null ? null : trader, Chapter = null };

    public QuestFilter WithChapter(string chapter) => this with { Trader = Story, Chapter = Chapter == chapter ? null : chapter };

    /// <summary>The map menu's choice: a map's key, or null for All maps.</summary>
    public QuestFilter WithMap(string? map) => this with { Map = map };

    /// <summary>Whether a chip, a trader or a map is set: Clear filters shows (§3).</summary>
    public bool Filtered => Chips.Count > 0 || Trader is not null || Map is not null || Chapter is not null;

    /// <summary>Clear filters: the trader, the map and the chips lifted together, the search kept (§3).</summary>
    public QuestFilter Cleared() => this with { Chips = new HashSet<QuestChip>(), Trader = null, Map = null, Chapter = null };

    public bool Equals(QuestFilter? other) =>
        other is not null && Chips.SetEquals(other.Chips) && Trader == other.Trader && Search == other.Search && Map == other.Map && Item == other.Item && Chapter == other.Chapter;

    public override int GetHashCode() => HashCode.Combine(Chips.Count, Trader, Search, Map, Item, Chapter);
}

/// <summary>A map of the map menu (§3): every map an objective names, in the data's language; variants drawn with one
/// artwork (Ground Zero and Ground Zero 21+) are one choice.</summary>
public sealed record QuestMapChoice(string Key, string Name)
{
    /// <summary>The map the menu's choice draws in the middle (§3): the group's map with the shortest name.</summary>
    public string NormalizedName { get; init; } = Key;
}

/// <summary>A quest as a row of the list shows it.</summary>
/// <param name="Name">Its name, with what tells it apart where two quests share one (§3, *Two quests with one name*).</param>
/// <param name="Level">The player level it opens at; 0 where the data names none.</param>
/// <param name="Kappa">In Kappa's set by the game's 1.0 rule (§6), never tarkov.dev's mark.</param>
/// <param name="TraderId">Its trader; null for a story chapter or step, whose <paramref name="TraderName"/> is Story.</param>
public sealed record QuestRow(string QuestId, string Name, ObjectiveKind Kind, string? TraderId, string TraderName, int Level, QuestMark Mark,
    bool Kappa, bool Lightkeeper)
{
    /// <summary>A story chapter or step: in the Story group, never a trader's, whatever trader the data names (§3).</summary>
    public bool Story { get; init; }

    /// <summary>A story chapter's row in the Story group: how many steps it holds (its "15 steps" line), 0 for any other
    /// row.</summary>
    public int Steps { get; init; }

    /// <summary>A chapter's row: its steps stand under it.</summary>
    public bool Open { get; init; }

    /// <summary>A step standing under its open chapter in the Story group: that chapter's id.</summary>
    public string? Chapter { get; init; }

    /// <summary>Counted done because a later quest that needs it completed is done or active, though the log shows it
    /// active or not seen (an answer's row, build ruling, 2026-12-18).</summary>
    public bool DoneByLater { get; init; }

    /// <summary>The lines under the name in the list: "Could start · needs level 42" for a quest that could start, and
    /// "3 objectives on this map" while a map is chosen (§3); a story quest's progress where it isn't in a block (§19).</summary>
    public IReadOnlyList<string> Notes { get; init; } = [];

    /// <summary>A story chapter or part the logs don't show: its chapter's line and its state as read (§19); null for every
    /// other row. A chapter's, or a part's standing anywhere but under its open chapter, possibly out of date stands in a
    /// block with a dotted Amber rule.</summary>
    public StoryNote? Progress { get; init; }

    /// <summary>Its place on the way through a story chapter with endings (§21); null for every other row.</summary>
    public QuestWay? Way { get; init; }

    // Records compare their lists by reference; a row's notes compare by their words.
    public bool Equals(QuestRow? other) =>
        other is not null && QuestId == other.QuestId && Name == other.Name && Kind == other.Kind && TraderId == other.TraderId
        && TraderName == other.TraderName && Level == other.Level && Mark == other.Mark && Kappa == other.Kappa && Lightkeeper == other.Lightkeeper
        && DoneByLater == other.DoneByLater && Story == other.Story && Steps == other.Steps && Open == other.Open && Chapter == other.Chapter
        && Progress == other.Progress && Way == other.Way && Notes.SequenceEqual(other.Notes);

    public override int GetHashCode() => HashCode.Combine(QuestId, Name, Mark, Notes.Count);
}

/// <summary>A row of a story chapter with endings (§21, *The list*): a part, a decision or an ending.</summary>
/// <param name="Key">What a click shows: "part:…", "fork:…", "end:…".</param>
/// <param name="Over">The small heads over the row: its stretch's title, and for which answer it holds.</param>
/// <param name="Said">What a screen reader says of it.</param>
public sealed record QuestWay(string Key, IReadOnlyList<string> Over, string Said)
{
    /// <summary>A part's number and word; null for a decision or an ending.</summary>
    public EndingsRow? Step { get; init; }

    /// <summary>A decision: it decides the ending; null for a part or an ending.</summary>
    public bool? Decides { get; init; }

    /// <summary>The line under a decision or an ending.</summary>
    public string? Line { get; init; }

    public bool Equals(QuestWay? other) =>
        other is not null && Key == other.Key && Said == other.Said && Step == other.Step && Decides == other.Decides && Line == other.Line && Over.SequenceEqual(other.Over);

    public override int GetHashCode() => HashCode.Combine(Key, Line);
}

/// <summary>A group of the list (docs/QUESTVIEW.md §3): <see cref="QuestList.ActiveGroup"/>,
/// <see cref="QuestList.StoryGroup"/>, or a trader's ("trader:" and its id). The id stays the same whatever language the
/// head is in (§12, *Row identity*).</summary>
public sealed record QuestGroup(string Id, string Head, IReadOnlyList<QuestRow> Rows)
{
    /// <summary>The line under the head: the Story group's how-to (§19, *The overview*); null for the others.</summary>
    public string? Note { get; init; }
}

/// <summary>Something a trader sells or barters once a quest is done (docs/QUESTVIEW.md §4, §7).</summary>
public sealed record QuestUnlock(string ItemId, string ItemName, bool Barter, string TraderId, string TraderName, int Loyalty, string QuestId,
    string QuestName)
{
    /// <summary>The item whose icon pictures it: a gun's default preset, else the item itself.</summary>
    public string PictureId { get; init; } = ItemId;

    /// <summary>"Prapor · loyalty 2 · after Gunsmith", the search's Unlocks row.</summary>
    public string Line => SessionTexts.QuestViewUnlockLine(trader: TraderName, level: Loyalty, quest: QuestName);

    /// <summary>"for sale at Prapor, loyalty 2" or "barter at Prapor, loyalty 2", the details' Unlocks row.</summary>
    public string Offer => Barter ? SessionTexts.QuestViewBarterAt(trader: TraderName, level: Loyalty) : SessionTexts.QuestViewForSaleAt(trader: TraderName, level: Loyalty);
}

/// <summary>A goal's count (docs/QUESTVIEW.md §3, *Goal rows*): its marked quests done, of all of them.</summary>
public sealed record QuestGoal(int Done, int All)
{
    public int Left => All - Done;
}

/// <summary>The list as the filters leave it.</summary>
/// <param name="Groups">Active first, then Story, then one per trader in the strip's order; none empty.</param>
/// <param name="Unlocks">While a search is typed, the unlocks it matches, in the catalogue's order.</param>
/// <param name="Matching">The quests the filters and the search leave, once each.</param>
/// <param name="SearchLine">"3 quests and 1 unlock match "flare"" while a search is typed, else null.</param>
/// <param name="Kappa">Kappa's count, or null where the data marks no quest for it.</param>
/// <param name="Lightkeeper">Lightkeeper's count, or null where the data marks no quest for him (tarkov.dev marks none).</param>
/// <param name="KappaGoal">The quest whose reward is the Kappa container (§6), or null: What's left? asks for it.</param>
public sealed record QuestListView(
    IReadOnlyList<QuestGroup> Groups,
    IReadOnlyList<QuestUnlock> Unlocks,
    IReadOnlySet<string> Matching,
    string? SearchLine,
    QuestGoal? Kappa,
    QuestGoal? Lightkeeper,
    string? KappaGoal = null)
{
    /// <summary>While a map is chosen and no search typed: "3 quests active or could start with objectives on Reserve".</summary>
    public string? MapLine { get; init; }

    /// <summary>While a map is chosen: the note under the groups, that every objective counts as open.</summary>
    public bool MapNote { get; init; }

    /// <summary>A filter or a search leaves nothing: "No quests match. Clear search or filters to return."</summary>
    public bool Empty { get; init; }

    /// <summary>The unlocks' head while an item is chosen: "Unlock {item}" (§18); null for today's UNLOCKS.</summary>
    public string? UnlockHead { get; init; }
}

/// <summary>A quest named in the details (what it needs, what it opens), to choose.</summary>
/// <param name="Text">Its name, or "Shady Business: Started or Completed" where the need accepts other states than
/// completion (docs/QUESTVIEW.md §5, §13).</param>
/// <param name="Known">The data has the quest: a chip chooses it. A missing reference stays a named need (§5).</param>
/// <param name="Number">"Part 53" after a story part's short title (§21); empty for a quest by its name.</param>
public sealed record QuestLink(string QuestId, string Text, ObjectiveKind Kind, QuestMark Mark, bool Known = true, string Number = "");

/// <summary>The details of the chosen quest out of a raid (docs/QUESTVIEW.md §7): the quest card's view, and what the
/// view adds to it.</summary>
/// <param name="State">"Active · from the game log, 1 Jan", "Done · because … needs it", "Could start · start it at
/// Prapor", "Not seen yet · needs …" (§7).</param>
/// <param name="NeedsLevel">"Level 15 · Prapor loyalty 2", the player and trader gates where the quest has them; empty
/// otherwise.</param>
public sealed record QuestDetails(QuestCardView Card, string State, QuestMark Mark, IReadOnlyList<QuestLink> Needs, string NeedsLevel,
    IReadOnlyList<QuestLink> Opens, IReadOnlyList<QuestUnlock> TraderUnlocks)
{
    /// <summary>Its name, told apart from a quest of the same name (§3).</summary>
    public string Name { get; init; } = Card.Name;

    /// <summary>"Prapor · from level 10 · loyalty 2 · needed for Kappa" (§7), Kappa by the game's 1.0 rule; Story in the
    /// trader's place for a story chapter or step.</summary>
    public string Facts { get; init; } = Card.Facts;

    /// <summary>A story chapter or step: the head shows the book glyph in the portrait's place (§7).</summary>
    public bool Story { get; init; }

    /// <summary>A story part, or a chapter by any of its parts, that has begun: the pictures of where the chapter starts are
    /// behind the player and fold away (§10).</summary>
    public bool Begun { get; init; }

    /// <summary>"Its conditions are tracked by the game out of sight" where the quest has objectives but none to show, or is a story step without any
    /// (a story step's game variables, <see cref="QuestCards.OutOfSight"/>); empty otherwise.</summary>
    public string Unseen { get; init; } = "";

    /// <summary>A story chapter's parts in their order, each with its objectives (§7); empty for any other quest.</summary>
    public IReadOnlyList<QuestPart> Parts { get; init; } = [];

    /// <summary>A story chapter or part the logs don't show: its progress from the player's screenshots (§19), the state
    /// line then its <see cref="StoryNote.State"/> (possibly out of date, the part's word alone, empty for a chapter, and
    /// the line in its block); null for any other quest.</summary>
    public StoryNote? Progress { get; init; }

    /// <summary>What a chapter with several endings and each of its parts say beyond that (§21); null for any other quest,
    /// and outside Quests.</summary>
    public EndingsInDetails? Endings { get; init; }
}

/// <summary>A part of a story chapter in the chapter's details: the step (its name and state; a click chooses it), its
/// objectives' rows, and <see cref="QuestDetails.Unseen"/>'s line where it has none to show.</summary>
public sealed record QuestPart(QuestLink Link, IReadOnlyList<CardObjective> Objectives, string Unseen)
{
    public string MapNote { get; init; } = "";

    /// <summary>"From the wiki · CC BY-NC-SA" on a part only the wiki tells of; empty otherwise.</summary>
    public string FromWiki { get; init; } = "";
    /// <summary>The part's state beside its chip (§19): "Done", "Active", "Probably active · last seen 2 h ago", "Done (a
    /// later quest shows it)"; empty where unknown or where the logs show its state (its mark says it).</summary>
    public string State { get; init; } = "";
}

/// <summary>
/// The quest view's list, search and details out of a raid (docs/QUESTVIEW.md §3, §4, §7), from the data and the quest
/// states the logs gave alone.
/// </summary>
public static class QuestList
{
    /// <summary>The Kappa container's item id: the quest whose reward it is, with all it needs, is Kappa's set (§6).</summary>
    public const string KappaContainer = QuestFacts.KappaContainer;

    /// <summary>The Active group's id (§12, *Row identity*).</summary>
    public const string ActiveGroup = "active";

    /// <summary>The Story group's id.</summary>
    public const string StoryGroup = "story";

    /// <summary>The group of the quests that need a chosen item (§18).</summary>
    public const string NeedGroup = "need";

    /// <summary>A trader's group's id.</summary>
    public static string TraderGroup(string traderId) => "trader:" + traderId;

    /// <summary>The group a quest's ordinary row stands in, besides Active: Story for a story chapter or step, else its
    /// trader's; null where it names no trader.</summary>
    public static string? GroupOf(ApiTask task) =>
        task.Story is not null ? StoryGroup : task.Trader is { } trader ? TraderGroup(trader) : null;

    /// <summary>Whether the data holds story chapters or steps: the Story button and group show only then (§3's build
    /// ruling, 2026-12-18).</summary>
    public static bool HasStory(GameData data) => QuestFacts.Of(data).Story.Count > 0;

    /// <summary>A quest's mark from its resolved state.</summary>
    public static QuestMark MarkOf(QuestStatus? status) => status?.State switch
    {
        QuestState.Active => QuestMark.Active,
        QuestState.Completed => QuestMark.Done,
        QuestState.Failed => QuestMark.Failed,
        _ => QuestMark.NotSeen,
    };

    /// <summary>The list with its filters, the search's unlocks and the goals' counts.</summary>
    /// <param name="open">The story chapters the player opened (§3's build ruling, 2026-12-19: folded by default).</param>
    /// <param name="story">The story chapters' progress from the player's screenshots (§19); null as with none read.</param>
    public static QuestListView Build(GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests, QuestFilter filter,
        IReadOnlySet<string>? open = null, StoryView? story = null)
    {
        story ??= StoryView.None;
        quests = StoryProgress.WithActive(data, quests, story);
        var pieces = Pieces(filter.Query);
        var unlocks = Unlocks(data, sources);
        var unlockNames = unlocks.ToLookup(u => u.QuestId, u => u.ItemName);
        var map = filter.Map is { } key ? QuestFacts.Of(data).Maps.FirstOrDefault(m => m.Key == key) : null;
        var item = filter.Item is { } chosen && data.ItemNames.ContainsKey(chosen) ? chosen : null;
        var needing = item is null ? null : QuestSearchSuggestions.Needing(data, item);
        var rows = data.Tasks.Values.Select(t => ListRow(data, quests, t, map, story)).ToList();

        // A quest shows when it matches any chosen chip, the trader, the map, the item and the search (§3, §18). With a
        // map, the quests active or that could start with an objective there.
        bool Shows(QuestRow row) =>
            (filter.Chips.Count == 0 || filter.Chips.Any(c => Chip(c, row)))
            && (filter.Trader is null || Slot(row) == filter.Trader)
            && (filter.Chapter is null || row.QuestId == filter.Chapter || QuestFacts.Of(data).ChapterOf.GetValueOrDefault(row.QuestId) == filter.Chapter)
            && (map is null || row.Mark is QuestMark.Active or QuestMark.CouldStart && OnMap(data.Tasks[row.QuestId], map.Ids) > 0)
            && (needing is null || needing.Contains(row.QuestId))
            && (pieces.Count == 0 || Matches(pieces, Haystack(data, data.Tasks[row.QuestId], unlockNames[row.QuestId])));
        var shown = rows.Where(Shows).ToList();
        // Each match says what matched where its name doesn't (§18).
        if (pieces.Count > 0)
        {
            var lines = shown.Select(r => (r.QuestId, Line: MatchLine(data, data.Tasks[r.QuestId], unlocks, pieces))).Where(x => x.Line is not null)
                .ToDictionary(x => x.QuestId, x => x.Line!, StringComparer.Ordinal);
            QuestRow WithLine(QuestRow r) => lines.TryGetValue(r.QuestId, out var line) ? r with { Notes = [.. r.Notes, line] } : r;
            rows = rows.Select(WithLine).ToList();
            shown = shown.Select(WithLine).ToList();
        }
        // Counts take a quest as done where a later one that needs it completed is done or active (build ruling).
        var later = DoneByLater(data, quests);
        bool Done(QuestRow row) => row.Mark == QuestMark.Done || later.Contains(row.QuestId);

        var groups = new List<QuestGroup>();
        // An item chosen: the quests that need it in one group, and the unlocks of its offers (§18).
        if (item is not null)
        {
            var itemName = data.ItemName(item);
            var need = ByLevel(data, shown);
            if (need.Count > 0)
                groups.Add(new QuestGroup(NeedGroup, SessionTexts.QuestViewNeedItem(item: itemName), need));
            var offers = unlocks.Where(u => u.ItemId == item && (pieces.Count == 0 || Matches(pieces, $"{u.ItemName}\n{u.TraderName}\n{KindWord(u)}"))).ToList();
            var itemLine = pieces.Count == 0 ? null : SessionTexts.QuestViewSearchCount(quests: shown.Count, unlocks: offers.Count, text: filter.Query);
            return new QuestListView(groups, offers, shown.Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal),
                itemLine, Goal(rows.Where(r => r.Kappa && r.Mark != QuestMark.Story), Done), Goal(rows.Where(r => r.Lightkeeper && r.Mark != QuestMark.Story), Done),
                QuestFacts.Of(data).KappaGoal)
            {
                MapLine = map is null || itemLine is not null ? null : SessionTexts.QuestViewMapCount(count: shown.Count, map: map.Name),
                MapNote = map is not null && shown.Count > 0,
                Empty = shown.Count == 0 && offers.Count == 0,
                UnlockHead = SessionTexts.QuestViewUnlockItem(item: itemName),
            };
        }
        // The Story button shows only the Story group (§3).
        List<QuestRow> active = filter.Trader == QuestFilter.Story ? [] : ByLevel(data, shown.Where(r => r.Mark == QuestMark.Active));
        if (active.Count > 0)
            groups.Add(new QuestGroup(ActiveGroup, SessionTexts.QuestViewActive, active));
        // Story: outside every trader's count (§3); its chapters folded (build ruling, 2026-12-19).
        var storyRows = StoryRows(data, rows, shown, open,
            narrowed: pieces.Count > 0 || filter.Chips.Count > 0 || filter.Map is not null || filter.Chapter is not null, chapter => StoryPath.Of(data, story, quests, chapter));
        // Its head the overview of the chapters' progress, its how-to under it (§19).
        if (storyRows.Count > 0)
            groups.Add(new QuestGroup(StoryGroup, story.Overview(data), storyRows) { Note = SessionTexts.StoryHowTo });
        // One group per trader in the strip's order (tarkov.dev's), a trader the list doesn't know after them; its head
        // counts all its quests, whatever the filters (§3, *Counts and ties*).
        var order = data.Traders.Keys.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i, StringComparer.Ordinal);
        var traderRows = rows.Where(r => !r.Story).ToList();
        foreach (var trader in traderRows.Select(r => r.TraderId ?? "").Distinct().OrderBy(t => order.GetValueOrDefault(t, int.MaxValue)))
        {
            var all = traderRows.Where(r => (r.TraderId ?? "") == trader).ToList();
            var mine = ByLevel(data, shown.Where(r => !r.Story && (r.TraderId ?? "") == trader));
            if (mine.Count == 0)
                continue;
            var name = all[0].TraderName.Length > 0 ? all[0].TraderName : trader;
            groups.Add(new QuestGroup(TraderGroup(trader), SessionTexts.QuestViewTraderHead(trader: name, done: all.Count(Done), count: all.Count), mine));
        }

        var matchedUnlocks = pieces.Count == 0 ? [] : unlocks.Where(u => Matches(pieces, $"{u.ItemName}\n{u.TraderName}\n{KindWord(u)}")).ToList();
        var line = pieces.Count == 0 ? null : SessionTexts.QuestViewSearchCount(quests: shown.Count, unlocks: matchedUnlocks.Count, text: filter.Query);
        return new QuestListView(groups, matchedUnlocks, shown.Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal),
            line, Goal(rows.Where(r => r.Kappa && r.Mark != QuestMark.Story), Done), Goal(rows.Where(r => r.Lightkeeper && r.Mark != QuestMark.Story), Done),
            QuestFacts.Of(data).KappaGoal)
        {
            MapLine = map is null || line is not null ? null : SessionTexts.QuestViewMapCount(count: shown.Count, map: map.Name),
            MapNote = map is not null && shown.Count > 0,
            Empty = shown.Count == 0 && matchedUnlocks.Count == 0 && (filter.Filtered || pieces.Count > 0),
        };
    }

    /// <summary>The map menu's maps (§3): every map an objective names, in the data's order, variants drawn with one
    /// artwork as one.</summary>
    public static IReadOnlyList<QuestMapChoice> Maps(GameData data) => QuestFacts.Of(data).Maps.Select(m => new QuestMapChoice(m.Key, m.Name) { NormalizedName = m.NormalizedName }).ToList();

    /// <summary>"502 quests · 11 traders", the catalogue's count at the header's right (§4): every quest, story chapters
    /// and steps included; the traders of the quests outside Story, so a trader only story steps name is none (§3).</summary>
    public static string Catalogue(GameData data) =>
        SessionTexts.QuestViewCatalogue(quests: data.Tasks.Count, traders: data.Tasks.Values.Where(t => t.Story is null).Select(t => t.Trader ?? "").Distinct().Count());

    /// <summary>
    /// The quest chosen when the data changed (§2, *View memory*): the one chosen (pinned, §15) while the data still has
    /// it, else none; none without a catalogue. **Replaced by §15**: no longer the catalogue's first quest.
    /// </summary>
    public static string? Reconcile(string? chosen, GameData? data) =>
        data is not null && chosen is not null && data.Tasks.ContainsKey(chosen) ? chosen : null;

    /// <summary>A trader filter whose trader the data no longer has lets go, and so does a map it no longer has (§2,
    /// *View memory*).</summary>
    public static QuestFilter ReconcileFilter(QuestFilter filter, GameData? data)
    {
        if (data is null)
            return filter;
        if (filter.Trader is { } trader && (trader == QuestFilter.Story ? !HasStory(data) : data.Tasks.Values.All(t => t.Story is not null || t.Trader != trader)))
            filter = filter with { Trader = null };
        if (filter.Chapter is { } chapter && !QuestFacts.Of(data).Chapters.ContainsKey(chapter))
            filter = filter with { Chapter = null };
        if (filter.Map is { } map && QuestFacts.Of(data).Maps.All(m => m.Key != map))
            filter = filter with { Map = null };
        return filter;
    }

    /// <summary>
    /// The filters with a quest card's link (§2): each that would hide the quest is cleared, the others stay.
    /// </summary>
    public static QuestFilter Reveal(QuestFilter filter, string questId, GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests)
    {
        if (!data.Tasks.TryGetValue(questId, out var task))
            return filter;
        var row = Row(data, quests, task);
        if (filter.Chapter is { } chapter && task.Id != chapter && QuestFacts.Of(data).ChapterOf.GetValueOrDefault(task.Id) != chapter)
            filter = filter with { Chapter = null };
        if (filter.Chips.Count > 0 && !filter.Chips.Any(c => Chip(c, row)))
            filter = filter with { Chips = new HashSet<QuestChip>() };
        if (filter.Trader is not null && filter.Trader != Slot(row))
            filter = filter with { Trader = null };
        if (filter.Map is { } key && (row.Mark is not (QuestMark.Active or QuestMark.CouldStart)
                || QuestFacts.Of(data).Maps.FirstOrDefault(m => m.Key == key) is not { } map || OnMap(task, map.Ids) == 0))
            filter = filter with { Map = null };
        if (filter.Item is { } item && !QuestSearchSuggestions.Needing(data, item).Contains(questId))
            filter = filter with { Item = null };
        var pieces = Pieces(filter.Query);
        if (pieces.Count > 0 && !Matches(pieces, Haystack(data, task, Unlocks(data, sources).Where(u => u.QuestId == questId).Select(u => u.ItemName))))
            filter = filter with { Search = "" };
        return filter;
    }

    /// <summary>The details of a quest (§7), or null where the data has none of that id.</summary>
    public static QuestDetails? Details(GameData data, ItemSources? sources, IReadOnlyDictionary<string, QuestStatus> quests, string questId,
        IReadOnlyDictionary<string, DateOnly>? ticks = null, StoryView? story = null)
    {
        story ??= StoryView.None;
        quests = StoryProgress.WithActive(data, quests, story);
        if (QuestCards.Build(data, quests, questId, sources: sources, ticks: ticks, story: story) is not { } card)
            return null;
        var task = data.Tasks[questId];
        var needs = (task.TaskRequirements ?? []).Select(r => Need(data, quests, r, task, story)).ToList();
        var opens = ByLevel(data, data.Tasks.Values.Where(t => t.TaskRequirements?.Any(r => r.Task == questId) == true).Select(t => Row(data, quests, t, story)))
            .Select(r => new QuestLink(r.QuestId, r.Name, r.Kind, r.Mark))
            .ToList();
        // "Level 15 · Prapor loyalty 2": the player's and the traders' gates, each a whole entry (§7).
        var gates = PlayerGates(data, task, details: true);
        // For a story chapter or step Story stands for the trader (§7).
        var facts = new List<string> { task.Story is not null ? SessionTexts.QuestViewStory : data.TraderName(task.Trader) };
        if (task.MinPlayerLevel is > 1 and var level)
            facts.Add(SessionTexts.QuestFromLevel(level: level));
        if (OwnLoyalty(task) is { } loyalty)
            facts.Add(SessionTexts.QuestViewFactLoyalty(loyaltyLevel: loyalty));
        if (QuestFacts.Of(data).Kappa.Contains(questId))
            facts.Add(SessionTexts.QuestForKappa);
        if (task.LightkeeperRequired)
            facts.Add(SessionTexts.QuestForLightkeeper);
        // A story chapter lists its parts in order, each with its objectives (§7).
        var parts = (QuestFacts.Of(data).Chapters.GetValueOrDefault(task.Id) ?? []).Where(data.Tasks.ContainsKey)
            .Select(id => (Step: data.Tasks[id], Card: QuestCards.Build(data, quests, id, sources: sources, ticks: ticks, story: story)!))
            .Select(p => new QuestPart(new QuestLink(p.Step.Id, story.Name(data, p.Step), QuestCards.KindOf(data, p.Step), Mark(data, quests, p.Step)),
                p.Card.Objectives, Unseen(p.Step, p.Card)) { State = PartState(data, quests, p.Step, story), MapNote = p.Card.MapNote, FromWiki = p.Card.FromWiki })
            .ToList();
        if (parts.Any(p => p.Objectives.Any(o => o.Typed.Length > 0)))
            card = card with { OwnWords = SessionTexts.StoryAsYourGame };
        // A story quest's progress (§19): the part's word or the chapter's line; possibly out of date, the line stands in
        // its block under the part's word.
        var progress = story.Note(data, quests, task);
        var state = progress is { Stale: true } ? progress.Part ?? "" : progress?.State ?? StateLine(data, quests, task);
        return new QuestDetails(card, state, Mark(data, quests, task), needs, string.Join(" · ", gates), opens,
            Unlocks(data, sources).Where(u => u.QuestId == questId).ToList())
        {
            Name = story.Name(data, task),
            Facts = string.Join(" · ", facts.Where(f => f.Length > 0)),
            Story = task.Story is not null,
            Begun = StoryProgress.Begun(data, quests, story, task),
            Unseen = Unseen(task, card),
            Parts = parts,
            Progress = progress,
        };
    }

    // A chapter's part's state beside its chip (§19): its progress word, or Done (a later quest shows it) where the logs
    // imply it; empty where unknown or where the logs show it.
    private static string PartState(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask step, StoryView story) =>
        story.Note(data, quests, step)?.Part
        ?? (quests.GetValueOrDefault(step.Id) is { IsImplied: true, State: QuestState.Completed } ? SessionTexts.QuestViewDoneByLater : "");

    // The line in place of objectives where a quest has some but none to show, or a story step the data gives none
    // (the game finishes it by itself); a chapter's are its parts.
    private static string Unseen(ApiTask task, QuestCardView card) =>
        card.Objectives.Count == 0 && ((task.Objectives ?? []).Count > 0 || task.Story is { Chapter: not null })
            ? SessionTexts.QuestViewOutOfSight : "";

    /// <summary>
    /// The details' state line (§7): "Active · from the game log, 1 Jan", "Done · from the game log, 1 Jan", "Done ·
    /// because … needs it", "Failed · from the game log, 1 Jan"; for a quest the logs never showed "Could start · start it
    /// at Prapor" where its quest needs are met, else "Not seen yet · needs …" with the quests it still needs, or the
    /// level where it names one (owner, 2026-12-18).
    /// </summary>
    public static string StateLine(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task)
    {
        var status = quests.GetValueOrDefault(task.Id);
        if (status is null || status.State == QuestState.NotStarted)
        {
            if (task.Story is not null)
                return SessionTexts.StoryNotRead;
            if (Mark(data, quests, task) == QuestMark.CouldStart)
                return SessionTexts.QuestViewCouldStartAt(trader: data.TraderName(task.Trader));
            var unmet = (task.TaskRequirements ?? []).Where(r => data.Tasks.ContainsKey(r.Task) && !Met(data, quests, r))
                .Select(r => Label(data, data.Tasks[r.Task])).Distinct().ToList();
            if (unmet.Count > 0)
                return SessionTexts.QuestViewNotSeenNeeds(quests: List(unmet));
            return task.MinPlayerLevel is > 1 and var level ? SessionTexts.QuestViewNotSeenLevel(playerLevel: level) : SessionTexts.QuestViewNotSeen;
        }
        return StateLine(status);
    }

    /// <summary>The state line of a quest the logs showed (§7); <see cref="StateLine(GameData, IReadOnlyDictionary{string, QuestStatus}, ApiTask)"/>
    /// for one they didn't.</summary>
    public static string StateLine(QuestStatus? status)
    {
        if (status is null || status.State == QuestState.NotStarted)
            return SessionTexts.QuestViewNotSeen;
        var state = status.State switch
        {
            QuestState.Active => SessionTexts.QuestActive,
            QuestState.Completed => SessionTexts.QuestViewDone,
            _ => SessionTexts.QuestLost,
        };
        var source = status.Source switch
        {
            ObservationSource.Log => SessionTexts.QuestStateFromLog(day: status.At is { } at ? UiLanguage.DayMonth(at) : null),
            _ when status.ImpliedBy is { } later => SessionTexts.QuestStateImplied(quest: later),
            _ => null,
        };
        return source is null ? state : $"{state} · {source}";
    }

    /// <summary>The word a state names in a tooltip and a screen reader's name: Active, Could start, Not seen yet, Done,
    /// Failed, or for a story quest no screenshot read, Not read yet.</summary>
    public static string StateWord(QuestMark mark) => mark switch
    {
        QuestMark.Active => SessionTexts.QuestActive,
        QuestMark.Done => SessionTexts.QuestViewDone,
        QuestMark.Failed => SessionTexts.QuestLost,
        QuestMark.CouldStart => SessionTexts.QuestViewCouldStart,
        QuestMark.Story => SessionTexts.StoryNotRead,
        _ => SessionTexts.QuestViewNotSeen,
    };

    /// <summary>A row's state word: a story quest's progress (§19) where it has one, else its mark's.</summary>
    public static string StateWord(QuestRow row) => row.Progress?.State ?? StateWord(row.Mark);

    /// <summary>
    /// Every unlock: a trader's sale or barter with a quest that unlocks it, the quest in the data, once per
    /// (item, sale or barter, trader, loyalty, quest), in the catalogue's order: the items' sales, then the barters (§4).
    /// </summary>
    public static IReadOnlyList<QuestUnlock> Unlocks(GameData data, ItemSources? sources)
    {
        if (sources is null)
            return [];
        var list = new List<QuestUnlock>();
        var seen = new HashSet<(string, bool, string, int, string)>();
        void Add(string itemId, bool barter, string trader, int loyalty, string? questId)
        {
            if (questId is null || !data.Tasks.TryGetValue(questId, out var task) || !seen.Add((itemId, barter, trader, loyalty, questId)))
                return;
            list.Add(new QuestUnlock(itemId, data.ItemName(itemId), barter, trader, data.TraderName(trader) is { Length: > 0 } name ? name : trader, loyalty,
                questId, Named(data, task)) { PictureId = sources.PictureId(itemId) });
        }
        foreach (var item in sources.Items.Values)
            foreach (var offer in item.BuyFromTrader ?? [])
                Add(item.Id, false, offer.Trader, offer.MinTraderLevel, offer.TaskUnlock);
        foreach (var barter in sources.Barters.SelectMany(g => g))
            if (barter.OfferedItem is { } offered)
                Add(offered.Item, true, barter.Trader, barter.MinTraderLevel, barter.TaskUnlock);
        return list;
    }

    // ---- the parts ----

    // A story chapter or step stands as Story, not as the trader the data may name (§3).
    // Its story progress from the player's screenshots where it is a story quest the logs don't show (§19).
    internal static QuestRow Row(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task, StoryView? story = null) =>
        new(task.Id, (story ?? StoryView.None).Name(data, task), QuestCards.KindOf(data, task), task.Story is not null ? null : task.Trader,
            task.Story is not null ? SessionTexts.QuestViewStory : data.TraderName(task.Trader), task.MinPlayerLevel ?? 0,
            Mark(data, quests, task), QuestFacts.Of(data).Kappa.Contains(task.Id), task.LightkeeperRequired)
        {
            Story = task.Story is not null,
            Progress = (story ?? StoryView.None).Note(data, quests, task),
        };

    // The value of the trader's slot that shows a row: Story for a story quest, else its trader (§3).
    private static string? Slot(QuestRow row) => row.Story ? QuestFilter.Story : row.TraderId;

    // A row of the list: a quest that could start names its level and trader gates under its name, and while a map is
    // chosen, how many of its objectives are there (§3).
    /// <summary>
    /// The Story group's rows (build ruling, 2026-12-19): each chapter folded to one row with its step count and its line
    /// once (§19); an open chapter's steps under it in its order, with their states and without the line again. A chapter stands where
    /// it or a step of it is shown; while a search, a chip or a map narrows the list, a chapter with a step shown opens.
    /// Story quests no chapter lists come last.
    /// </summary>
    private static List<QuestRow> StoryRows(GameData data, IReadOnlyList<QuestRow> rows, IReadOnlyList<QuestRow> shown, IReadOnlySet<string>? open,
        bool narrowed, Func<string, StoryPath?> path)
    {
        var facts = QuestFacts.Of(data);
        var all = rows.Where(r => r.Story).ToDictionary(r => r.QuestId, StringComparer.Ordinal);
        var showing = shown.Where(r => r.Story).Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal);
        var list = new List<QuestRow>();
        foreach (var (chapter, steps) in facts.Chapters)
        {
            var stepsShown = steps.Where(showing.Contains).ToList();
            if (!showing.Contains(chapter) && stepsShown.Count == 0)
                continue;
            var isOpen = open?.Contains(chapter) == true || narrowed && stepsShown.Count > 0;
            var row = all[chapter];
            list.Add(row with { Steps = steps.Count, Open = isOpen, Notes = [SessionTexts.QuestViewStorySteps(count: steps.Count), .. row.Notes] });
            if (isOpen && path(chapter) is { } ways)
                list.AddRange(EndingsList.Rows(ways, stepsShown.Select(id => all[id]).ToList(), all: stepsShown.Count == steps.Count));
            else if (isOpen)
                list.AddRange(stepsShown.Select(id => all[id] with { Chapter = chapter, Notes = all[id].Notes.Where(n => n != all[id].Progress?.Line).ToList() }));
        }
        list.AddRange(facts.Story.Where(id => !facts.Chapters.ContainsKey(id) && !facts.ChapterOf.ContainsKey(id) && showing.Contains(id)).Select(id => all[id]));
        return list;
    }

    /// <summary>The chapter that lists a story step, or null: a step chosen from elsewhere opens it (§3's build ruling,
    /// 2026-12-19).</summary>
    public static string? ChapterOf(GameData data, string questId) => QuestFacts.Of(data).ChapterOf.GetValueOrDefault(questId);

    private static QuestRow ListRow(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task, QuestFacts.MapGroup? map, StoryView story)
    {
        var row = Row(data, quests, task, story);
        var notes = new List<string>();
        // A story quest's progress under its name, in the state's place (§19): a part's state word, then its chapter's
        // line where it isn't in a block.
        if (row.Progress is { } progress)
        {
            if (progress.Part is { } part)
                notes.Add(part);
            if (!progress.Stale)
                notes.Add(progress.Line);
        }
        if (row.Mark == QuestMark.CouldStart)
            notes.Add(PlayerGates(data, task) is { Count: > 0 } gates ? SessionTexts.QuestViewCouldStartNeeds(list: List(gates)) : SessionTexts.QuestViewCouldStart);
        if (map is not null && OnMap(task, map.Ids) is > 0 and var count)
            notes.Add(SessionTexts.QuestViewMapObjectives(count: count));
        return notes.Count == 0 ? row : row with { Notes = notes };
    }

    private static bool Chip(QuestChip chip, QuestRow row) => chip switch
    {
        QuestChip.Active => row.Mark == QuestMark.Active,
        QuestChip.CouldStart => row.Mark == QuestMark.CouldStart,
        QuestChip.Done => row.Mark == QuestMark.Done,
        _ => row.Kappa,
    };

    /// <summary>
    /// A quest's mark (§3): what the logs say of it; a quest they never showed could start where each of its quest needs
    /// is met by the states they show (each need's accepted statuses), else it is not seen yet. Level and loyalty never
    /// decide it (owner, 2026-12-18). A story chapter or step they haven't shown is <see cref="QuestMark.Story"/>.
    /// </summary>
    internal static QuestMark Mark(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task)
    {
        var seen = MarkOf(quests.GetValueOrDefault(task.Id));
        if (seen != QuestMark.NotSeen)
            return seen;
        // The logs can't follow the story: a chapter or step they haven't shown says so, and no estimate (§3).
        if (task.Story is not null)
            return QuestMark.Story;
        return (task.TaskRequirements ?? []).All(r => Met(data, quests, r)) ? QuestMark.CouldStart : QuestMark.NotSeen;
    }

    internal static QuestMark Mark(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, string questId) =>
        data.Tasks.TryGetValue(questId, out var task) ? Mark(data, quests, task) : QuestMark.NotSeen;

    /// <summary>
    /// Whether the logs show a quest need met: the needed quest in one of the states it accepts ("complete" by done,
    /// "active" by active, "failed" by failed, "notstarted" by not seen). A need the data can't resolve, or one naming no
    /// state, is never met: an absent status list does not mean complete (§5).
    /// </summary>
    internal static bool Met(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTaskRequirement need)
    {
        if (!data.Tasks.ContainsKey(need.Task) || need.Status is not { Count: > 0 } statuses)
            return false;
        var mark = MarkOf(quests.GetValueOrDefault(need.Task));
        return statuses.Any(s => Accepts(s, mark));
    }

    internal static bool Accepts(string status, QuestMark mark) => status.ToLowerInvariant() switch
    {
        "complete" => mark == QuestMark.Done,
        "active" => mark == QuestMark.Active,
        "failed" => mark == QuestMark.Failed,
        "notstarted" => mark is QuestMark.NotSeen or QuestMark.CouldStart,
        _ => false,
    };

    /// <summary>A quest's name as the view shows it, told apart from another of the same name (§3); its id where the data
    /// lacks it.</summary>
    public static string NameOf(GameData data, string questId, StoryView? story = null) => data.Tasks.TryGetValue(questId, out var task) ? (story ?? StoryView.None).Name(data, task) : questId;

    /// <summary>A quest's name where a notice or a row outside the quest view names it: its own, a story step's
    /// "{chapter} · part {number}" (§3; build ruling, 2026-12-19: a step has no name in the data); the id where the data
    /// lacks the quest.</summary>
    public static string Named(GameData data, string questId, StoryView? story = null) => data.Tasks.TryGetValue(questId, out var task) ? Named(data, task, story) : questId;

    /// <summary>A quest or story part named outside the quest view.</summary>
    public static string Named(GameData data, ApiTask task, StoryView? story = null) => task.Story is not null ? (story ?? StoryView.None).Name(data, task) : task.Name;

    /// <summary>A quest's name as the view shows it: told apart from another of the same name (§3).</summary>
    internal static string Label(GameData data, ApiTask task) => QuestFacts.Of(data).Labels.GetValueOrDefault(task.Id) ?? task.Name;

    /// <summary>How many of a quest's objectives name one of the map's ids; one without a map counts for none (§3).</summary>
    internal static int OnMap(ApiTask task, IReadOnlySet<string> mapIds) =>
        (task.Objectives ?? []).Count(o => QuestCards.MapIds(o).Any(mapIds.Contains));

    /// <summary>
    /// A quest's player and trader gates, each a whole entry: "level 42", "Jaeger loyalty 2", "Fence standing at least 3"
    /// (the answer's rows, §6); in the details "Level 42" leads (§7). Level only above one; loyalty and standing only where
    /// the quest's own requirements name them (a comparison the texts don't name is left out).
    /// </summary>
    internal static List<string> PlayerGates(GameData data, ApiTask task, bool details = false)
    {
        var gates = new List<string>();
        if (task.MinPlayerLevel is > 1 and var level)
            gates.Add(details ? SessionTexts.QuestViewNeedsLevel(playerLevel: level) : SessionTexts.QuestViewGateLevel(playerLevel: level));
        foreach (var r in task.TraderRequirements ?? [])
        {
            var trader = data.TraderName(r.Trader) is { Length: > 0 } name ? name : r.Trader ?? "";
            var value = r.Value.ToString("0.##", UiLanguage.Culture);
            var gate = (r.RequirementType?.ToLowerInvariant(), r.CompareMethod) switch
            {
                ("level", ">=") => SessionTexts.QuestViewGateLoyalty(trader: trader, loyaltyLevel: value),
                ("reputation", ">=") => SessionTexts.QuestViewGateStandingAtLeast(trader: trader, value: value),
                ("reputation", "<=") => SessionTexts.QuestViewGateStandingAtMost(trader: trader, value: value),
                ("reputation", "<") => SessionTexts.QuestViewGateStandingBelow(trader: trader, value: value),
                _ => null,
            };
            if (gate is not null)
                gates.Add(gate);
        }
        return gates;
    }

    // The loyalty a quest asks of its own trader, where its requirements name one (§7).
    private static int? OwnLoyalty(ApiTask task) =>
        (task.TraderRequirements ?? []).Where(r => r.Trader == task.Trader && r.RequirementType == "level" && r.CompareMethod == ">=")
            .Select(r => (int?)(int)r.Value).FirstOrDefault();

    /// <summary>A list of names or gates, joined with the language's list separator (§13, *Formatter contract*).</summary>
    internal static string List(IEnumerable<string> entries) => string.Join(SessionTexts.QuestViewListSeparator, entries);

    // By sort level; at one level a quest after the quests it needs in the list, other ties in the catalogue's order (§3).
    internal static List<QuestRow> ByLevel(GameData data, IEnumerable<QuestRow> rows)
    {
        var sorted = new List<QuestRow>();
        foreach (var tie in rows.GroupBy(r => SortLevel(data, r.QuestId)).OrderBy(g => g.Key))
        {
            var left = tie.ToList();
            var ids = left.Select(r => r.QuestId).ToHashSet(StringComparer.Ordinal);
            while (left.Count > 0)
            {
                // The first whose needs here are placed; in a cycle none is, so the first left.
                var next = left.FirstOrDefault(r => data.Tasks[r.QuestId].TaskRequirements?.All(n => !ids.Contains(n.Task)) ?? true) ?? left[0];
                left.Remove(next);
                ids.Remove(next.QuestId);
                sorted.Add(next);
            }
        }
        return sorted;
    }

    // A quest's own level above 0, else the highest sort level among the quests it needs, else 0 (§3, owner,
    // 2026-12-18): it walks levelless needs until a levelled quest, each quest once, so a cycle ends.
    private static int SortLevel(GameData data, string questId)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        int Of(string id)
        {
            if (!seen.Add(id) || !data.Tasks.TryGetValue(id, out var task))
                return 0;
            return task.MinPlayerLevel is > 0 and var own ? own : (task.TaskRequirements ?? []).Select(n => Of(n.Task)).DefaultIfEmpty(0).Max();
        }
        return Of(questId);
    }

    private static QuestGoal? Goal(IEnumerable<QuestRow> marked, Func<QuestRow, bool> done)
    {
        var list = marked.ToList();
        return list.Count == 0 ? null : new QuestGoal(list.Count(done), list.Count);
    }

    /// <summary>
    /// The quests the log shows active, or hasn't shown, while a quest that needs them completed (that state alone) is
    /// done or active: answers and counts take them as done, labelled so (build ruling, 2026-12-18). Never for a need of
    /// an active or failed state.
    /// </summary>
    public static IReadOnlySet<string> DoneByLater(GameData data, IReadOnlyDictionary<string, QuestStatus> quests)
    {
        var later = new HashSet<string>(StringComparer.Ordinal);
        foreach (var task in data.Tasks.Values)
        {
            if (MarkOf(quests.GetValueOrDefault(task.Id)) is not (QuestMark.Done or QuestMark.Active))
                continue;
            foreach (var need in task.TaskRequirements ?? [])
            {
                if (need.Status is { Count: > 0 } statuses && statuses.All(s => s.Equals("complete", StringComparison.OrdinalIgnoreCase))
                    && data.Tasks.ContainsKey(need.Task) && MarkOf(quests.GetValueOrDefault(need.Task)) is QuestMark.Active or QuestMark.NotSeen)
                    later.Add(need.Task);
            }
        }
        return later;
    }

    internal static QuestLink Need(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTaskRequirement requirement, ApiTask? of = null, StoryView? story = null)
    {
        if (!data.Tasks.TryGetValue(requirement.Task, out var task))
            return new QuestLink(requirement.Task, MissingName(of, requirement.Task), ObjectiveKind.Trader, QuestMark.NotSeen, Known: false);
        var statuses = requirement.Status ?? [];
        var name = (story ?? StoryView.None).Name(data, task);
        // A need is the quest done unless it names other states: then they are alternatives, said in words (§5).
        var text = statuses.Count == 0 || statuses.All(s => s.Equals("complete", StringComparison.OrdinalIgnoreCase)) ? name
            : SessionTexts.QuestViewConditionalNeed(quest: name, statuses: string.Join(SessionTexts.QuestViewOr, statuses.Select(StatusWord)));
        return new QuestLink(task.Id, text, QuestCards.KindOf(data, task), Mark(data, quests, task));
    }

    /// <summary>
    /// A need the data lacks, named: its id, except where a story quest needs it: "an earlier story step", never an id
    /// (build ruling, 2026-12-19; the corrections file names no story step the data lacks).
    /// </summary>
    internal static string MissingName(ApiTask? of, string id) => of?.Story is not null ? SessionTexts.QuestViewEarlierStep : id;

    private static string StatusWord(string status) => status.ToLowerInvariant() switch
    {
        "active" => SessionTexts.QuestViewStarted,
        "complete" => SessionTexts.QuestDone,
        "failed" => SessionTexts.QuestLost,
        "notstarted" => SessionTexts.QuestNotStarted,
        _ => status,
    };

    /// <summary>The states a need accepts as the answer's lines say them, lower case, as alternatives: "done", "active
    /// or done" (§6, §13).</summary>
    internal static string Statuses(IReadOnlyList<string>? statuses) =>
        string.Join(SessionTexts.QuestViewOr, (statuses ?? []).Select(s => s.ToLowerInvariant() switch
        {
            "active" => SessionTexts.QuestViewStatusActive,
            "complete" => SessionTexts.QuestViewStatusDone,
            "failed" => SessionTexts.QuestViewStatusFailed,
            "notstarted" => SessionTexts.QuestViewStatusNotStarted,
            _ => s,
        }));

    private static string KindWord(QuestUnlock unlock) => unlock.Barter ? SessionTexts.QuestViewKindBarter : SessionTexts.QuestViewKindSale;

    /// <summary>The search's pieces: the text split on runs of whitespace (§4).</summary>
    public static IReadOnlyList<string> Pieces(string text) => text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    // Every piece somewhere in the haystack, ignoring case as the language in use does.
    private static bool Matches(IReadOnlyList<string> pieces, string haystack)
    {
        var compare = UiLanguage.Culture.CompareInfo;
        return pieces.All(p => compare.IndexOf(haystack, p, CompareOptions.IgnoreCase) >= 0);
    }

    // What a quest's search looks in (§4, §18): its name, its trader, its objectives' texts and places, its raid brief,
    // its objectives' and Bring's items, its maps, and what its completion unlocks; one field a line, so no piece spans two.
    private static string Haystack(GameData data, ApiTask task, IEnumerable<string> unlockNames) =>
        string.Join('\n', QuestSearchSuggestions.Fields(data, task).Select(f => f.Text).Concat(unlockNames));

    /// <summary>
    /// What matched in a quest the search shows, said under its name (§18): the first field, in the order objective, raid
    /// brief, item, map, unlock, that holds a word its name and trader don't; null where they hold every word.
    /// </summary>
    internal static string? MatchLine(GameData data, ApiTask task, IReadOnlyList<QuestUnlock> unlocks, IReadOnlyList<string> pieces)
    {
        var compare = UiLanguage.Culture.CompareInfo;
        var fields = QuestSearchSuggestions.Fields(data, task);
        var name = string.Join('\n', fields.Where(f => f.Field == QuestSearchField.Name).Select(f => f.Text));
        var left = pieces.Where(p => compare.IndexOf(name, p, CompareOptions.IgnoreCase) < 0).ToList();
        if (left.Count == 0)
            return null;
        bool Holds(string text) => left.Any(p => compare.IndexOf(text, p, CompareOptions.IgnoreCase) >= 0);
        foreach (var field in new[] { QuestSearchField.Objective, QuestSearchField.Brief, QuestSearchField.Item, QuestSearchField.Map })
        {
            if (fields.FirstOrDefault(f => f.Field == field && Holds(f.Text)) is { Text: { } text })
            {
                var line = Context(OneLine(text), left.First(p => compare.IndexOf(text, p, CompareOptions.IgnoreCase) >= 0));
                return field switch
                {
                    QuestSearchField.Objective => SessionTexts.QuestMatchObjective(text: line),
                    QuestSearchField.Brief => SessionTexts.QuestMatchBrief(text: line),
                    QuestSearchField.Item => SessionTexts.QuestMatchItem(item: line),
                    _ => SessionTexts.QuestMatchMap(map: line),
                };
            }
        }
        return unlocks.FirstOrDefault(u => u.QuestId == task.Id && Holds(u.ItemName)) is { } unlock ? SessionTexts.QuestMatchUnlock(item: unlock.ItemName) : null;
    }

    private static string OneLine(string text) => string.Join(' ', text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The longest context a match line shows (§18: one line under a name in the rail at 100 %).</summary>
    public const int MatchContext = 44;

    /// <summary>The matched word with its context, at most <see cref="MatchContext"/> characters, cut at words with "…"
    /// where the text is longer.</summary>
    public static string Context(string text, string piece)
    {
        if (text.Length <= MatchContext)
            return text;
        var at = Math.Max(0, UiLanguage.Culture.CompareInfo.IndexOf(text, piece, CompareOptions.IgnoreCase));
        var start = Math.Max(0, Math.Min(at - MatchContext / 4, text.Length - MatchContext));
        if (start > 0 && text.IndexOf(' ', start) is var space and >= 0 && space < at)
            start = space + 1;
        var end = Math.Min(text.Length, start + MatchContext);
        if (end < text.Length && text.LastIndexOf(' ', end) is var cut && cut > at + piece.Length)
            end = cut;
        return (start > 0 ? "…" : "") + text[start..end].Trim() + (end < text.Length ? "…" : "");
    }
}

/// <summary>What Quests' middle shows (docs/QUESTVIEW.md §15, *The middle in Quests*): the first that holds.</summary>
public enum QuestMiddle
{
    /// <summary>A quest's pictures, open over the middle (§16).</summary>
    Pictures,

    /// <summary>An answer that branches or joins: its goal graph (§6).</summary>
    Graph,

    /// <summary>A map chosen in the map menu (§3): that map.</summary>
    Map,

    /// <summary>A story chapter with several endings, or a part of it (§21): the ways to them.</summary>
    Endings,

    /// <summary>Nothing shown: one line at its top left.</summary>
    Empty,

    /// <summary>A shown quest with quest links: the web around it (§5), under §6's words where a straight answer shows.</summary>
    Web,

    /// <summary>A shown quest with no quest links: the details widen into the middle.</summary>
    Widened,
}

/// <summary>Where a quest's pictures stand over the middle (§16): Plan's map, Quests' middle, or the raid's map room.</summary>
public enum PicturesPlace
{
    Plan,
    Quests,
    Raid,
}

/// <summary>A quest's pictures open (§16): the quest, where, and the quest they opened under (the one in the pane out of a
/// raid, the rail's in one).</summary>
public sealed record PicturesOpen(string Quest, PicturesPlace Place, string? Under);

/// <summary>
/// The quest shown at the right (docs/QUESTVIEW.md §15; owner, 2026-12-22): a click on a quest shows it in the pane, and on
/// the quest already shown does nothing; × closes the pane. One quest for Plan and Quests, kept in the view's memory; a
/// restart or a mode change starts with none. Here is what follows from it: Quests' middle, and whether pictures stay.
/// </summary>
public static class QuestShown
{
    /// <summary>Whether a quest has quest links: it needs a quest the data has, or a quest needs it (§15; the web's
    /// tiles, a need the data lacks being no tile).</summary>
    public static bool HasLinks(GameData data, string questId) =>
        data.Tasks.TryGetValue(questId, out var task)
        && (QuestFacts.Of(data).Chapters.GetValueOrDefault(questId)?.Count > 0
            || QuestFacts.Of(data).ChapterOf.ContainsKey(questId)
            || (task.TaskRequirements ?? []).Any(r => r.Task != questId && data.Tasks.ContainsKey(r.Task))
            || data.Tasks.Values.Any(t => t.Id != questId && (t.TaskRequirements ?? []).Any(r => r.Task == questId)));

    /// <summary>Quests' middle (§15): pictures open, a branching answer's graph, a chosen map, a story chapter's endings
    /// (§21), the line with nothing shown, the web around a shown quest with links, else the widened details.</summary>
    public static QuestMiddle Middle(string? shown, bool pictures, bool branches, bool map, bool links, bool endings = false) =>
        pictures ? QuestMiddle.Pictures
        : branches ? QuestMiddle.Graph
        : map ? QuestMiddle.Map
        : endings ? QuestMiddle.Endings
        : shown is null ? QuestMiddle.Empty
        : links ? QuestMiddle.Web
        : QuestMiddle.Widened;

    /// <summary>
    /// Whether a quest's pictures stay open over the middle (§16, *Closing*): only in the view they opened in (a change
    /// of view, a raid loading or ending closes them) and while the quest they opened under is the same, the one in
    /// the pane out of a raid, the rail's in one. <paramref name="now"/> is null where no
    /// pictures can stand (the desk).
    /// </summary>
    public static bool PicturesStay(PicturesOpen open, PicturesPlace? now, string? under) => open.Place == now && open.Under == under;

}
