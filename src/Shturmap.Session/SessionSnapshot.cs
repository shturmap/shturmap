using Shturmap.Core;
using Shturmap.Core.Logs;
using Shturmap.Core.Maps;
using Shturmap.Core.Navigation;
using Shturmap.Core.Quests;
using Shturmap.Core.Raid;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Install;
using Shturmap.Map;

namespace Shturmap.Session;

/// <summary>A one-line message for the user and how long it stays.</summary>
/// <param name="OffersReport">The notice asks the player to report it: the UI offers the Report dialog (docs/DESIGN.md §8, "Reports").</param>
public sealed record SessionNotice(string Text, TimeSpan Duration, bool OffersReport = false)
{
    /// <summary>The notice offers UNDO for the desk's page (owner, 2026-10-26: a new page after a raid; the desk's CLEAR,
    /// which had it too, gone 2026-10-27; settings' CLEAR THE DESK, 2026-11-01; a window's ×,
    /// 2026-12-22): what <see cref="GameSession.UndoDeskAsync"/> takes; null for every other notice.</summary>
    public DeskUndoOffer? Undo { get; init; }

    /// <summary>The notice offers UNDO for a story chapter's reading (docs/QUESTVIEW.md §19): what
    /// <see cref="GameSession.UndoStoryAsync"/> takes; null for every other notice.</summary>
    public StoryUndoOffer? StoryUndo { get; init; }
}

/// <summary>A story chapter's reading, as its notice offers to take it back (docs/QUESTVIEW.md §19): the chapter's record
/// before it put back while no other reading of that chapter came.</summary>
/// <param name="Id">Which reading: <see cref="GameSession.UndoStoryAsync"/> takes it back while it is the one held.</param>
public sealed record StoryUndoOffer(int Id);

/// <summary>
/// The desk's page a new page after a raid or settings' CLEAR THE DESK took away, as its notice offers it back (owner,
/// 2026-10-26: "Button + fresh after raid"; 2026-11-01: "add a button to reset the desk"; docs/DESIGN.md §4, *The stash
/// desk*, *A new page after a raid*, *Clearing the page in settings*): UNDO stands while the notice does and no reading
/// came after <paramref name="Reading"/>.
/// </summary>
/// <param name="Id">Which page: <see cref="GameSession.UndoDeskAsync"/> puts it back while it is the one held.</param>
/// <param name="Reading">The desk's reading counter (<see cref="Shturmap.Core.Desk.DeskView.Reading"/>) when it was offered:
/// a view of a later reading ends the offer.</param>
public sealed record DeskUndoOffer(int Id, int Reading);

public enum CueKind
{
    RaidLoading,
    Transit,
    ScavRaid,
    RaidOver,

    /// <summary>The game went back to the menus before the raid began (matching cancelled).</summary>
    LoadCancelled,

    /// <summary>The group's leader picked a raid; its map is shown before loading starts.</summary>
    GroupPick,

    /// <summary>The game's log says a quest was completed (at its trader, between raids): the cue says so and what it
    /// unlocks, and its places on the map ring out and go.</summary>
    QuestComplete,

    /// <summary>A menu screenshot showed items the quests need (docs/DESIGN.md §4, "What you have"): the cue pictures
    /// them (<see cref="ViewCue.Kit"/>, with the counts seen) under SEEN IN YOUR STASH. <see cref="ViewCue.MapName"/>
    /// is empty.</summary>
    StashSeen,

    /// <summary>A raid screenshot just taken showed the game's extract list: YOUR EXTRACTS THIS RAID names them, a row
    /// each, and each row's icon flies to its place (owner, 2026-10-15, from a panel of four: A, "Roll call, then fly-out";
    /// docs/DESIGN.md §4, principle 11). The window makes it from the map's own list (MainWindow.RollCall), not the
    /// session: whether the list is new to the view is the view's. <see cref="ViewCue.MapName"/> is empty.</summary>
    ExitsListed,

    /// <summary>A new version of Shturmap is downloaded (or, with "Tell me only", found): UPDATE READY over the version
    /// with its release's name, and where to restart, the rail's update band (owner, 2026-10-15, from a panel of four: B,
    /// "A cue, then the band"; docs/DESIGN.md §8, "Updates"). The window makes it when <see cref="UpdateCue"/> says it is
    /// due, not the session: the updater is the window's. <see cref="ViewCue.MapName"/> is the version as the title says
    /// it.</summary>
    UpdateReady,

    /// <summary>A menu screenshot of the Tasks screen's OPERATIONAL table brought daily or weekly tasks the set before
    /// didn't have: the cue lists every task its run of screenshots read, a row each, one animation for all of them
    /// (owner, 2026-10-19, after trying the dev build: "the same animation as the other quests"; docs/DESIGN.md §4,
    /// principle 11; <see cref="Shturmap.Core.Operational.OperationalReadings"/>). <see cref="ViewCue.Tasks"/> holds them;
    /// <see cref="ViewCue.MapName"/> is empty.</summary>
    TasksRead,
}

/// <summary>A quest the log just reported completed, for the QUEST COMPLETE cue.</summary>
/// <param name="Unlocks">The quests that need it done, by name (the quest card's UNLOCKS).</param>
public sealed record CompletedQuest(string QuestId, string Name, string? TraderId, string TraderName, IReadOnlyList<string> Unlocks);

/// <summary>A change of view the app makes on its own, announced big in the middle of the map for a few seconds.</summary>
/// <param name="RaidLength">How long the raid lasted (raid over).</param>
/// <param name="Kit">For a raid loading or a group's pick, the first items of the kit reminder, pictured under the map's
/// name (<see cref="Planning.CueKit"/>); for SEEN IN YOUR STASH, the needed items the screenshot showed, with the counts
/// seen. <paramref name="KitMore"/> says how many more ("+3").</param>
/// <param name="Replay">At a raid's end, its replay (<see cref="RaidReplay"/>); the cue plays it when it
/// <see cref="RaidReplay.Plays"/>.</param>
/// <param name="Completed">For QUEST COMPLETE, the quest (<paramref name="MapName"/> is then its name).</param>
/// <param name="Tasks">For a Tasks screenshot's reading, every daily and weekly task its run of screenshots read.</param>
/// <param name="Joins">For a Tasks screenshot's reading, a later one of the run whose cue was called: it joins the cue
/// while that is up, and calls none after it.</param>
public sealed record ViewCue(CueKind Kind, string MapName, TimeSpan? RaidLength = null, IReadOnlyList<CueItem>? Kit = null, int KitMore = 0,
    RaidReplay? Replay = null, CompletedQuest? Completed = null, IReadOnlyList<Shturmap.Core.Operational.OperationalShown>? Tasks = null,
    bool Joins = false);

/// <summary>An item pictured in the big cue: its picture, or its kind's glyph where there is none.</summary>
/// <param name="ForPick">Needed by a quest picked for this raid: the cue shows these first, framed in the pick's colour.</param>
/// <param name="PickSlot">The colour of the first pick that needs it (<see cref="QuestPicks.Slots"/>).</param>
/// <param name="Count">How many of it are needed; the cue says it on the picture from two up.</param>
public sealed record CueItem(string ItemId, Shturmap.Core.Planning.RequirementKind Kind, bool ForPick = false, int PickSlot = 0, int Count = 1);

/// <summary>How one input is doing, for the status chips: "Logs ✓", "Screenshots ✓", "Data 1 h ago".</summary>
public sealed record SourceHealth(bool Ok, string Text);

/// <summary>An objective on the rail's map (the raid's own in a raid, else the shown one), measured from the last position fix.</summary>
/// <param name="HeightDifference">Metres above (+) or below (−) the player, when it matters (over 3 m).</param>
/// <param name="Needs">Keys or items this objective needs, e.g. "Key: Dorm room 114 key", or null.</param>
/// <param name="MapBearing">Degrees clockwise from map-up, from the last fix; stays true when the facing goes stale.</param>
/// <param name="TraderId">The quest giver, for the portrait.</param>
/// <param name="NeedKey">The key <paramref name="Needs"/> stands for, when it names exactly one (<see cref="Planning.NeedKey"/>).</param>
public sealed record ObjectiveView(
    string QuestId,
    string QuestName,
    string Trader,
    string ObjectiveId,
    string Text,
    bool Done,
    bool HasPlace,
    double? Distance,
    RelativeDirection? Direction,
    double? HeightDifference,
    ObjectiveKind Kind,
    string? Needs,
    double? MapBearing = null,
    string? TraderId = null,
    string? NeedKey = null)
{
    /// <summary>
    /// The objective in a few words, as Plan's synopsis says it ("Mark Stryker"), for the raid card's lines; null
    /// when the data isn't in English (<see cref="Planning.ObjectiveSynopses"/>): then <see cref="Text"/> stands.
    /// </summary>
    public string? Short { get; init; }

    /// <summary>Those few words as a phrase, for a list of several (<see cref="QuestSynopsis.Join"/>); null where the
    /// quest's name carries the player's own screenshots' words or there are none.</summary>
    public SynopsisPhrase? Phrase { get; init; }

    /// <summary>
    /// What the hand-over mark's tooltip says ("Hand over to Therapist"), when a hand-over of the quest gives what this
    /// objective gets (<see cref="Shturmap.Data.TarkovDev.Handovers"/>); empty otherwise. It goes to the quest's
    /// trader, <see cref="TraderId"/>.
    /// </summary>
    public string Handover { get; init; } = "";

    /// <summary>How many of what it gets go to the trader after the raid; 0 without a hand-over.</summary>
    public int HandoverCount { get; init; }

    /// <summary>The item it is about (<see cref="QuestCards.ItemOf"/>), pictured beside a hand-over's mark; or null.</summary>
    public string? ItemId { get; init; }

    /// <summary>tarkov.dev's sentence alone, without the "(optional)" <see cref="Text"/> adds; null where only
    /// <see cref="Text"/> is known.</summary>
    public string? Description { get; init; }

    /// <summary>Whether it reads as optional, which <see cref="Text"/> says (SessionTexts.ObjectiveOptional).</summary>
    public bool Optional { get; init; }

    /// <summary>
    /// <see cref="Text"/> as the raid card on <paramref name="mapName"/> says it: "… on Streets of Tarkov" says nothing
    /// while on Streets of Tarkov, so it goes (tarkov.dev's English; a sentence in another language stays whole), and an
    /// optional objective keeps its "(optional)" in the language in use. Made from the parts, not by cutting the words
    /// off <see cref="Text"/>: another language puts "(optional)" where its grammar wants it.
    /// </summary>
    public string TextOn(string? mapName)
    {
        if (Description is not { } text)
            return Text;
        var suffix = " on " + mapName;
        if (mapName is not null && text.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
            text = text[..^suffix.Length];
        return Optional ? SessionTexts.ObjectiveOptional(objective: text) : text;
    }
}

/// <summary>The raid at a glance: length, bosses, the in-raid time of day from the last screenshot.</summary>
public sealed record RaidInfo(int RaidMinutes, IReadOnlyList<string> Bosses, double? ClockHours);

/// <summary>The raid that just ended, for one line in Plan (<see cref="RaidStatus.LastRaid"/> words it).</summary>
/// <param name="Duration">How long it ran, when <see cref="LengthKnown"/>; zero otherwise.</param>
/// <param name="EndedAt">When the log ended it; for an end the log never told, the last the log said of it.</param>
public sealed record LastRaidView(string MapName, TimeSpan Duration, RaidSide Side, DateTime EndedAt)
{
    /// <summary>
    /// False for a raid whose end never reached the log (the game was closed or crashed in it): it is over, but
    /// nothing says how long it ran, so no length is shown (review of 2026-10-04).
    /// </summary>
    public bool LengthKnown { get; init; } = true;
}

/// <param name="MapBearing">Degrees clockwise from map-up, from the last fix; stays true when the facing goes stale.</param>
/// <param name="Needs">What it takes to leave here ("Pay 5,000 ₽"), or empty.</param>
/// <param name="NeedItemId">An item to hand over, or the key to its door, to picture next to it.</param>
public sealed record ExtractView(string Id, string Name, MarkerKind Kind, double? Distance, RelativeDirection? Direction, double? MapBearing = null,
    string Needs = "", string? NeedItemId = null)
{
    /// <summary>Whether the game's own list names it this raid, once a screenshot showed that list (<see cref="ExitState"/>).</summary>
    public ExitState State { get; init; }

    /// <summary>What is so of it, said muted under its needs (<see cref="ExtractRules.Notes"/>; <see cref="ExtractRules.NoteLine"/>
    /// words them as the raid's clock stands).</summary>
    public IReadOnlyList<ExitNote> Notes { get; init; } = [];
}

/// <summary>A fact about an extract's availability or time, said muted (<see cref="ExtractRules.Notes"/>).</summary>
/// <param name="Text">"may be closed", "Train from 16 min left · stays 7 min", in the language in use.</param>
public sealed record ExitNote(string Text)
{
    /// <summary>Said only until the game's extract list was read this raid ("may be closed"): its marks say it then.</summary>
    public bool UntilListed { get; init; }

    /// <summary>The raid clock's minutes left from which its window has passed (a train's latest leaving), or null.</summary>
    public int? PassedAtLeft { get; init; }

    /// <summary>The raid's minutes in from which what it waits for has come (The Way Up open), or null.</summary>
    public int? PassedAtIn { get; init; }
}

/// <summary>Everything the UI shows, replaced as a whole whenever something changes.</summary>
public sealed record SessionSnapshot
{
    public RaidState Raid { get; init; } = new();

    /// <summary>Whether the logs told the raid's side; if not, the side is the player's say (or unknown, shown as PMC).</summary>
    public bool SideFromLogs { get; init; }

    public GameMode Mode { get; init; } = GameMode.Pve;

    /// <summary>What the game's log said about the mode, for the status bar's tooltip.</summary>
    public ModeReading ModeReading { get; init; } = new();

    /// <summary>
    /// The map on screen: the raid's map while in a raid, unless the player looks at another one (the MAP list; the
    /// next position brings the raid's back), otherwise the last raid's or the one picked. What the map view draws
    /// (<see cref="Definition"/>, <see cref="Content"/>, <see cref="Fix"/>, <see cref="Trail"/>, <see cref="Floor"/>)
    /// is this map's.
    /// </summary>
    public MapIdentity? Map { get; init; }

    /// <summary>
    /// The raid's own map while one loads or runs, as the game's log names it; null in the menus, and in a raid on a
    /// map the data doesn't know (<see cref="RaidMapUnknown"/>). What the rail and the status words say in a raid
    /// (<see cref="Objectives"/>, <see cref="Extracts"/>, <see cref="MapPlan"/>, <see cref="RaidInfo"/>,
    /// <see cref="RaidFix"/>) is this map's, whatever map is on screen.
    /// </summary>
    public MapIdentity? RaidMap { get; init; }

    /// <summary>A raid loads or runs on a map the data doesn't know: no map is named for it and no position is plotted.</summary>
    public bool RaidMapUnknown => Raid.Phase != RaidPhase.Menu && RaidMap is null;

    /// <summary>
    /// In a raid, another map than the raid's is on screen (picked in the MAP list): the rail stays the raid's, the map
    /// shows no "you", and the next position brings the raid's map back.
    /// </summary>
    public bool LooksAtAnotherMap => Raid.Phase != RaidPhase.Menu && RaidMap is not null && Map is not null && RaidMap.Id != Map.Id;

    public MapDefinition? Definition { get; init; }

    /// <summary>The last position as the map draws it: only while the map it was taken on is on screen.</summary>
    public PlayerFix? Fix { get; init; }

    public IReadOnlyList<WorldPoint> Trail { get; init; } = [];

    /// <summary>The floor of <see cref="Fix"/> on the shown map.</summary>
    public MapLayer? Floor { get; init; }

    /// <summary>
    /// The last position in this raid, whatever map is on screen: what the rail's distances, the fix's age and the
    /// status bar's "fix … ago" are about. (With no game logs to follow, the last position on the shown map.)
    /// </summary>
    public PlayerFix? RaidFix { get; init; }

    /// <summary>The floor of <see cref="RaidFix"/> on its map.</summary>
    public MapLayer? RaidFloor { get; init; }

    public GameData? Data { get; init; }

    /// <summary>Where items come from; arrives a little after <see cref="Data"/>.</summary>
    public ItemSources? Sources { get; init; }

    public IReadOnlyDictionary<string, QuestStatus> Quests { get; init; } = new Dictionary<string, QuestStatus>();

    /// <summary>The story chapters' progress from the player's screenshots (docs/QUESTVIEW.md §19); the story parts read as
    /// done are done in <see cref="Quests"/> too.</summary>
    public StoryView Story { get; init; } = StoryView.None;

    public MapContent? Content { get; init; }

    public IReadOnlyList<ObjectiveView> Objectives { get; init; } = [];

    public IReadOnlyList<ExtractView> Extracts { get; init; } = [];

    public GameLocations? Locations { get; init; }

    /// <summary>Discovery found no game on this PC (not while still looking): the no-game state.</summary>
    public bool NoGameFound => Locations is { Install: null };

    /// <summary>The game is found but has no log sessions yet: it hasn't run on this PC.</summary>
    public bool GameNotRunYet => Locations is { Install: not null, LogsFolder: null };

    /// <summary>"Choose game folder…" can work: discovery isn't overridden by a fake game.</summary>
    public bool CanChooseGameFolder { get; init; }

    /// <summary>The folder the player chose for the game, as saved (it may no longer hold the game), or null: then
    /// settings offer FIND AUTOMATICALLY.</summary>
    public string? ChosenGameFolder { get; init; }

    public SourceHealth Logs { get; init; } = new(false, SessionTexts.ChipLookingForGame);

    public SourceHealth Screenshots { get; init; } = new(false, SessionTexts.ChipLookingForScreenshots);

    public SourceHealth DataHealth { get; init; } = new(false, SessionTexts.ChipLoadingData);

    /// <summary>Why there is no game data, in plain words, or null.</summary>
    public LoadProblem? DataProblem { get; init; }

    /// <summary>The game's language code, as its settings say it ("ge"), or null when unknown.</summary>
    public string? GameLanguage { get; init; }

    /// <summary>The language Shturmap shows and loads the game data in, and the "Language" setting behind it.</summary>
    public LanguageView Language { get; init; } = LanguageView.Default;

    /// <summary>Whether the study log is being kept this session.</summary>
    public bool StudyLogOn { get; init; }

    /// <summary>Whether "Detailed log" is ticked (off unless ticked; owner, 2026-11-01): the app log writes its DEBUG lines.
    /// <c>--verbose</c> writes them whatever it says.</summary>
    public bool DetailedLog { get; init; }

    /// <summary>Whether "Delete screenshots after reading" is ticked: each new one is deleted once it was read.</summary>
    public bool DeleteScreenshots { get; init; }

    /// <summary>Whether "Read the extract list from screenshots" is ticked (on unless unticked).</summary>
    public bool ReadExits { get; init; } = true;

    /// <summary>
    /// When the screenshot was taken that last showed the game's extract list this raid; null while none did. With
    /// it, each of <see cref="Extracts"/> says whether the list names it.
    /// </summary>
    public DateTime? ExitsReadAt { get; init; }

    /// <summary>The language Windows reads the list in ("en-US"), once a raid's screenshot asked for it; else null.</summary>
    public string? ExitReaderLanguage { get; init; }

    /// <summary>Windows has no text recognition language, so no list can be read (known once a raid's screenshot asked).</summary>
    public bool ExitReaderMissing { get; init; }

    /// <summary>What is known of the player's possessions, by item id (<see cref="Shturmap.Core.Stash.StashLedger"/>):
    /// marks for BRING's rows and the item card, never a claim.</summary>
    public IReadOnlyDictionary<string, Shturmap.Core.Stash.StashMark> Marks { get; init; } = new Dictionary<string, Shturmap.Core.Stash.StashMark>();

    /// <summary>Whether "Read your stash from menu screenshots" is ticked (on unless unticked).</summary>
    public bool ReadStash { get; init; } = true;

    /// <summary>Whether BRING shows the note that teaches the screenshot once: until the first mark from one.</summary>
    public bool StashNoteShown { get; init; }

    /// <summary>The language Windows reads the stash's labels in ("en-US"), once a menu screenshot asked for it; else null.</summary>
    public string? StashReaderLanguage { get; init; }

    /// <summary>Windows has no text recognition language, so no menu screenshot can be read (known once one asked).</summary>
    public bool StashReaderMissing { get; init; }

    /// <summary>The game's screenshot keys, named when shown (<see cref="Shturmap.Game.Settings.GameKey.Name"/>).</summary>
    public IReadOnlyList<Shturmap.Game.Settings.GameKey> ScreenshotKeys { get; init; } = [];

    /// <summary>Every key or combination the game's Control.ini binds, for the global hotkeys' clash warning.</summary>
    public IReadOnlyList<Shturmap.Game.Settings.GameKey> GameBoundKeys { get; init; } = [];

    /// <summary>Every map with work on it for the next raid, best first: the maps with picks, most picks first, then
    /// the planner's order. NEXT RAID lists them all (owner, 2026-10-09; until then its best four), and the MAP list
    /// says what each holds (owner, 2026-10-08).</summary>
    public IReadOnlyList<MapPlanView> Plan { get; init; } = [];

    /// <summary>The quests picked for the coming raid on the map the rail is about: the raid's map in a raid, the map
    /// shown otherwise (<see cref="QuestPicks"/>; picks are kept per map). The marker marks for this map.</summary>
    public IReadOnlySet<string> Picks { get; init; } = new HashSet<string>();

    /// <summary>The map <see cref="Picks"/> are of, by <see cref="Planning.PickKey"/>; null where there is none to mark for.</summary>
    public string? PickMap { get; init; }

    /// <summary>Whether a quest can be marked on that map, or its mark taken off (docs/QUESTVIEW.md §15, *Marking*).</summary>
    public bool CanMark(string questId) =>
        Picks.Contains(questId) || PickMap is { } map && Planning.CanMark(Plan, AnyMap, map, questId);

    /// <summary>Which colour each of those picks has (<see cref="QuestPicks.Slots"/>), in the order they were picked.</summary>
    public IReadOnlyDictionary<string, int> PickSlots { get; init; } = new Dictionary<string, int>();

    /// <summary>Every map's picks in this mode, by <see cref="Planning.PickKey"/>: Plan's list shows each map's own.</summary>
    public IReadOnlyDictionary<string, IReadOnlySet<string>> PicksByMap { get; init; } = new Dictionary<string, IReadOnlySet<string>>();

    /// <summary>Every map's picks' colours, by <see cref="Planning.PickKey"/>.</summary>
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, int>> PickSlotsByMap { get; init; } = new Dictionary<string, IReadOnlyDictionary<string, int>>();

    private static readonly IReadOnlySet<string> NoPicks = new HashSet<string>();
    private static readonly IReadOnlyDictionary<string, int> NoSlots = new Dictionary<string, int>();

    /// <summary>The picks of a map (any of its variants' names).</summary>
    public IReadOnlySet<string> PicksOn(string? map) =>
        map is not null && PicksByMap.TryGetValue(Planning.PickKey(Data, map), out var picks) ? picks : NoPicks;

    /// <summary>The colours of a map's picks.</summary>
    public IReadOnlyDictionary<string, int> PickSlotsOn(string? map) =>
        map is not null && PickSlotsByMap.TryGetValue(Planning.PickKey(Data, map), out var slots) ? slots : NoSlots;

    /// <summary>
    /// The objectives the player ticked as done in this mode, each with the day it was set (<see cref="ObjectiveTicks"/>).
    /// The plans, the rail and the map already leave them out; the cards show them as done and say why.
    /// </summary>
    public IReadOnlyDictionary<string, DateOnly> Ticks { get; init; } = new Dictionary<string, DateOnly>();

    /// <summary>The ticked objectives' ids.</summary>
    public IReadOnlySet<string> Done { get; init; } = new HashSet<string>();

    /// <summary>
    /// The player's notes in this mode, by quest id, each quest's newest first (<see cref="Shturmap.Session.QuestNotes"/>;
    /// owner, 2026-10-15); empty when there are none. The quest card shows its quest's (<see cref="QuestCardView.Notes"/>).
    /// The player's own words: never in the diagnostics or a report.
    /// </summary>
    public IReadOnlyDictionary<string, IReadOnlyList<QuestNote>> QuestNotes { get; init; } = new Dictionary<string, IReadOnlyList<QuestNote>>();

    /// <summary>Active quests that can be worked on in any raid (kills anywhere, found-in-raid items).</summary>
    public IReadOnlyList<PlanQuestView> AnyMap { get; init; } = [];

    /// <summary>
    /// The daily and weekly operational tasks of this mode, as the last screenshot of the Tasks screen showed them, in
    /// its order, less those that ran out (owner, 2026-10-19: from a panel of four, B; GameSession.Operational): Plan's
    /// list rows and open card and the raid card show them where their map's work is. Empty when none were read.
    /// </summary>
    public IReadOnlyList<Shturmap.Core.Operational.OperationalShown> Operational { get; init; } = [];

    /// <summary>When the tasks were read: the last screenshot of the table ("As of 14:02"), or null.</summary>
    public DateTimeOffset? OperationalReadAt { get; init; }

    /// <summary>Tasks that ran out since that screenshot ("1 ended at 22:35. Screenshot your tasks for the new one."), or null.</summary>
    public Shturmap.Core.Operational.OperationalEnded? OperationalEnded { get; init; }

    /// <summary>The maps with operational work and none of your quests, by name: they join the end of NEXT RAID's list
    /// (the planner's order and score unchanged).</summary>
    public IReadOnlyList<MapPlanView> OperationalPlans { get; init; } = [];

    /// <summary>
    /// The stash desk's page in hand for this mode, with its values (docs/DESIGN.md §4, "Screen anatomy", *The stash desk*;
    /// <see cref="Shturmap.Core.Desk.DeskView"/>): null before the mode's first stash or GEAR screenshot was read for it.
    /// </summary>
    public Shturmap.Core.Desk.DeskView? Desk { get; init; }

    /// <summary>A menu screenshot is being read (owner, 2026-11-04, decision page: D1 C + D): the status bar's SCREENSHOTS says
    /// READING from the moment the file is seen until its readings are taken, whatever it turns out to show.</summary>
    public bool ScreenshotReading { get; init; }

    /// <summary>
    /// The in-raid glance's reading: the last raid screenshot of an inventory screen this raid, its page with its values
    /// and totals (ON YOU, LOOT; <see cref="Shturmap.Core.Desk.RaidGlance"/>), for the plate; null out of a raid and
    /// before one was read. Never kept: it goes with the raid.
    /// </summary>
    public Shturmap.Core.Desk.RaidGlance? Glance { get; init; }

    /// <summary>A raid screenshot of an inventory screen is being read for the glance (owner, 2026-12-22), from the moment it
    /// is told as one until its glance is there or its reading ended without one; null otherwise, and never for a picture of
    /// the world or of the extract list.</summary>
    public Shturmap.Core.Desk.GlanceUnderway? GlanceUnderway { get; init; }

    /// <summary>
    /// The last code of screenshot taps this raid (two taps or three; owner, 2026-11-04, decision page: D2 A, "Screenshot
    /// taps"; docs/DESIGN.md §4, "Screen anatomy", *Screenshot taps*), for the map's view and its plate: a new one each
    /// code, the same run's third overriding its second. Null out of a raid.
    /// </summary>
    public ScreenshotTapCode? TapCode { get; init; }

    /// <summary>The plan for the raid's map in a raid, else for the map on screen (ranked or not): the raid view is this plan, live.</summary>
    public MapPlanView? MapPlan { get; init; }

    public RaidInfo? RaidInfo { get; init; }

    public LastRaidView? LastRaid { get; init; }

    /// <summary>
    /// The last raid's replay, from its end until the next raid loads; in memory only, so gone at a restart. Plan's
    /// last-raid line offers REPLAY when it <see cref="RaidReplay.Plays"/>.
    /// </summary>
    public RaidReplay? Replay { get; init; }

    public int ActiveQuestCount => Quests.Values.Count(q => q.State == QuestState.Active);
}
