using System.Globalization;
using System.Text.Json.Nodes;
using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;
using Shturmap.Map;

namespace Shturmap.Session;

/// <summary>How far a story chapter's last reading can be trusted (docs/QUESTVIEW.md §19, *Freshness of a chapter*).</summary>
public enum StoryFreshness
{
    /// <summary>No reading: "Not read yet"</summary>
    NotRead,

    /// <summary>Since its screenshot no raid ended, no story-related log event came and fewer than 7 days passed.</summary>
    Fresh,

    /// <summary>Possibly out of date: a raid ended, a story-related log event came, 7 days passed, or the logs show
    /// progress the reading doesn't (drift).</summary>
    Stale,
}

/// <summary>A story chapter's kept reading (§19, *What is kept*): the screenshot file's time (UTC) and each part's state as
/// read, by its step's id; a part never read has none.</summary>
public sealed record StoryRecord(DateTime ShotAt, IReadOnlyDictionary<string, StoryPartState> Parts)
{
    public IReadOnlyDictionary<string, string> ObjectiveWords { get; init; } = new Dictionary<string, string>();
}

/// <summary>A chapter's state as the view shows it: how fresh, its reading, how old it is, the raids ended since and
/// whether the logs show progress it doesn't.</summary>
public sealed record StoryChapterState(StoryFreshness Freshness, StoryRecord? Record, TimeSpan Age, int RaidsSince, bool Drift)
{
    public static StoryChapterState NotRead { get; } = new(StoryFreshness.NotRead, null, TimeSpan.Zero, 0, false);

    /// <summary>"From your screenshot · 2 h", "From your screenshot · 2 h · 3 raids since", or "Not read yet" (§19).</summary>
    public string Line => Freshness switch
    {
        StoryFreshness.NotRead => SessionTexts.StoryNotRead,
        StoryFreshness.Stale when RaidsSince > 0 => SessionTexts.StoryFromScreenshotRaids(age: StoryProgress.AgeText(Age), count: RaidsSince),
        _ => SessionTexts.StoryFromScreenshot(age: StoryProgress.AgeText(Age)),
    };
}

/// <summary>
/// What a story chapter or part the logs don't show carries wherever it stands (§19, *What the player sees*): its chapter's
/// line and freshness, and a part's state word ("Active", "Probably active · last seen 2 h ago"; null where unknown).
/// </summary>
/// <param name="Drift">The logs show progress the reading doesn't: the block says so.</param>
public sealed record StoryNote(StoryFreshness Freshness, string Line, string? Part, bool Drift)
{
    /// <summary>Possibly out of date: the line stands in a block with a dotted Amber rule and POSSIBLY OUT OF DATE.</summary>
    public bool Stale => Freshness == StoryFreshness.Stale;

    /// <summary>The state where one word stands (an answer's meta, a tile, a tooltip): the part's word, else the line, or
    /// "Possibly out of date" while the line stands in its block.</summary>
    public string State => Part ?? (Stale ? SessionTexts.StoryStale : Line);

    /// <summary>A tile's state line under its POSSIBLY OUT OF DATE (§19): the part's word, else the chapter's line.</summary>
    public string Word => Part ?? Line;

    /// <summary>The Muted line under <see cref="State"/> where it is the part's word and the chapter's line isn't in a block.</summary>
    public string? Under => !Stale && Part is not null ? Line : null;

    /// <summary>The drift's sentence, in the block under the line; null without drift.</summary>
    public string? DriftLine => Drift ? SessionTexts.StoryDrift : null;
}

/// <summary>A chapter filter's name and progress marks.</summary>
public sealed record StoryChapterChip(string Id, string Name, bool Active, StoryFreshness Freshness, string State);

/// <summary>The story chapters' states for the view (§19), from their readings, the logs and the time.</summary>
public sealed class StoryView(IReadOnlyDictionary<string, StoryChapterState> chapters)
{
    /// <summary>No chapter read.</summary>
    public static StoryView None { get; } = new(new Dictionary<string, StoryChapterState>());

    public IReadOnlyDictionary<string, StoryChapterState> Chapters { get; } = chapters;

    public StoryChapterState Of(string chapterId) => Chapters.GetValueOrDefault(chapterId) ?? StoryChapterState.NotRead;

    public string? Words(GameData data, ApiTask task, string objectiveId) =>
        task.Story?.Chapter is not null && QuestFacts.Of(data).ChapterOf.GetValueOrDefault(task.Id) is { } chapter
            && Of(chapter).Record?.ObjectiveWords.GetValueOrDefault(objectiveId) is { } words
            && StoryChapterReader.CleanObjectiveWords(words) is { Length: > 0 } clean ? clean : null;

    /// <summary>Whether a part's name carries an objective the player's screenshots gave: its rows then say no more, in Plan
    /// and in a raid.</summary>
    public bool Titles(GameData data, ApiTask task) => (task.Objectives ?? []).Any(o => Words(data, task, o.Id) is not null);

    public string Name(GameData data, ApiTask task)
    {
        var title = (task.Objectives ?? []).OrderBy(o => o.Optional).Select(o => Words(data, task, o.Id)).FirstOrDefault(w => w is not null);
        return title is not null && QuestFacts.Of(data).ChapterOf.GetValueOrDefault(task.Id) is { } chapter
            ? data.Tasks[chapter].Name + " · " + title : QuestList.Label(data, task);
    }

    public IReadOnlyList<StoryChapterChip> Chips(GameData data, IReadOnlyDictionary<string, QuestStatus> quests) =>
        QuestFacts.Of(data).Chapters.Select(c =>
        {
            var state = Of(c.Key);
            var active = !(state.Record is { } record && StoryProgress.Finished(data, c.Key, record, quests)) && c.Value.Any(id => quests.GetValueOrDefault(id)?.State == QuestState.Active
                || (quests.GetValueOrDefault(id) is null or { State: QuestState.NotStarted }
                    && state.Record?.Parts.GetValueOrDefault(id) is StoryPartState.Active or StoryPartState.ProbablyStarted));
            var word = state.Freshness switch
            {
                StoryFreshness.Fresh => SessionTexts.StoryUpToDate,
                StoryFreshness.Stale => SessionTexts.StoryStale,
                _ => SessionTexts.StoryNotRead,
            };
            return new StoryChapterChip(c.Key, data.Tasks[c.Key].Name, active, state.Freshness,
                active ? SessionTexts.QuestActive + " · " + word : word);
        }).ToList();

    /// <summary>
    /// What a story quest carries (§19): a chapter its line; a part its chapter's line and its state as read: Done, Active,
    /// Not started, Probably started · not on the screen, or Waiting for part 6; possibly out of date, Probably active or Probably not
    /// started with the reading's age; none where
    /// unread. Null for any other quest, and for a story quest the logs show (it keeps the logs' state).
    /// </summary>
    public StoryNote? Note(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, ApiTask task)
    {
        if (task.Story is not { } story)
            return null;
        var status = quests.GetValueOrDefault(task.Id);
        if (status is { State: not QuestState.NotStarted } && status.Source != ObservationSource.StoryScreenshot)
            return null;
        if (story.Chapter is null)
        {
            var own = Of(task.Id);
            return new StoryNote(own.Freshness, own.Line, null, own.Drift);
        }
        var chapter = QuestFacts.Of(data).ChapterOf.GetValueOrDefault(task.Id) is { } id ? Of(id) : StoryChapterState.NotRead;
        var stale = chapter.Freshness == StoryFreshness.Stale;
        var age = StoryProgress.AgeText(chapter.Age);
        StoryPartState? read = chapter.Record?.Parts.TryGetValue(task.Id, out var r) == true ? r : null;
        var part = status is { Source: ObservationSource.StoryScreenshot, State: QuestState.Completed } ? SessionTexts.QuestViewDone : read switch
        {
            StoryPartState.Done => SessionTexts.QuestViewDone,
            StoryPartState.Active => stale ? SessionTexts.StoryProbablyActive(age: age) : SessionTexts.QuestActive,
            StoryPartState.NotStarted => stale ? SessionTexts.StoryProbablyNotStarted(age: age) : SessionTexts.QuestNotStarted,
            StoryPartState.ProbablyStarted => status?.WaitsForPart is { } number ? SessionTexts.StoryWaitsForPart(number: number) : SessionTexts.StoryProbablyStarted,
            StoryPartState.Failed => SessionTexts.QuestLost,
            _ => null,
        };
        // A part read as done stays done: no block of its own, its chapter's line under the word.
        var done = status is { Source: ObservationSource.StoryScreenshot, State: QuestState.Completed } || read == StoryPartState.Done;
        return new StoryNote(done && stale ? StoryFreshness.Fresh : chapter.Freshness, chapter.Line, part, chapter.Drift && !done);
    }

    /// <summary>"Story · 2 up to date · 1 possibly out of date · 9 not read yet", the Story group's head (§19, *The
    /// overview*): counts of the data's chapters, a zero left out.</summary>
    public string Overview(GameData data)
    {
        var states = QuestFacts.Of(data).Chapters.Keys.Select(c => Of(c).Freshness).ToList();
        var parts = new List<string> { SessionTexts.QuestViewStory };
        if (states.Count(f => f == StoryFreshness.Fresh) is > 0 and var fresh)
            parts.Add(SessionTexts.StoryOverviewFresh(count: fresh));
        if (states.Count(f => f == StoryFreshness.Stale) is > 0 and var stale)
            parts.Add(SessionTexts.StoryOverviewStale(count: stale));
        if (states.Count(f => f == StoryFreshness.NotRead) is > 0 and var unread)
            parts.Add(SessionTexts.StoryOverviewUnread(count: unread));
        return string.Join(" · ", parts);
    }
}

/// <summary>What a reading did to its chapter: the record to keep, and its notice's words (§19, *After a reading*).</summary>
public sealed record StoryTaken(string ChapterId, StoryRecord Record, string Notice);

/// <summary>
/// Story progress from screenshots (docs/QUESTVIEW.md §19): a reading taken into its chapter's record, the chapters'
/// freshness, drift and lines. Pure: the session gives it the data, the records, the logs' states and events, the raids'
/// ends and the time, all times UTC.
/// </summary>
public static class StoryProgress
{
    /// <summary>A reading is possibly out of date after this long, whatever the logs say (owner, 2026-12-19; N a spec
    /// ruling): it catches progress the logs don't tell, a long break or play on another PC.</summary>
    public static readonly TimeSpan StaleAfter = TimeSpan.FromDays(7);

    /// <summary>
    /// A reading taken into its chapter's record (§19): each part as read by id, in play order; a part read as
    /// done before stays done, a failed one failed while off the screen, and an unread part (or one the reading lacks) keeps its last state. Null for a reading of no
    /// chapter the data has, or of none at all: nothing changes.
    /// </summary>
    public static StoryTaken? Take(GameData data, StoryChapterReading reading, StoryRecord? before, DateTime shotAt)
    {
        if (reading.Failure is not null || reading.ChapterId is not { } id || !QuestFacts.Of(data).Chapters.TryGetValue(id, out var steps))
            return null;
        var parts = new Dictionary<string, StoryPartState>(StringComparer.Ordinal);
        List<int> done = [], active = [];
        for (var i = 0; i < steps.Count; i++)
        {
            var read = reading.PartStates.Count > 0 ? reading.PartStates.GetValueOrDefault(steps[i], StoryPartState.Unread)
                : i < reading.Parts.Count ? reading.Parts[i] : StoryPartState.Unread;
            StoryPartState? had = before?.Parts.TryGetValue(steps[i], out var h) == true ? h : null;
            // A failed part that has left the screen reads as not started: it stays failed until the game shows it again.
            var now = had == StoryPartState.Done ? StoryPartState.Done
                : read == StoryPartState.Unread || had == StoryPartState.Failed && read is StoryPartState.NotStarted or StoryPartState.ProbablyStarted ? had : read;
            if (now is not { } state || state == StoryPartState.Unread)
                continue;
            parts[steps[i]] = state;
            if (state == StoryPartState.Done && had != StoryPartState.Done)
                done.Add(i + 1);
            if (state == StoryPartState.Active && had != StoryPartState.Active)
                active.Add(i + 1);
        }
        var changes = Changes(done, active);
        if (done.Count == 0 && active.Count == 0)
        {
            var current = reading.CurrentParts.Count > 0 ? reading.CurrentParts
                : reading.Parts.Select((state, i) => (state, number: i + 1)).Where(p => p.state == StoryPartState.Active).Select(p => p.number).ToList();
            if (current.Count > 0)
                changes = QuestList.List(current.Select(n => SessionTexts.StoryOnPart(number: n)));
        }
        var notice = SessionTexts.StoryReadNotice(chapter: QuestList.NameOf(data, id), changes: changes);
        var words = new Dictionary<string, string>(before?.ObjectiveWords ?? new Dictionary<string, string>(), StringComparer.Ordinal);
        foreach (var step in steps)
            foreach (var objective in data.Tasks[step].Objectives ?? [])
                if (reading.ObjectiveWords.TryGetValue(objective.Id, out var text) && !string.IsNullOrWhiteSpace(text))
                    words[objective.Id] = text;
        return new StoryTaken(id, new StoryRecord(shotAt, parts) { ObjectiveWords = words }, notice);
    }

    /// <summary>"parts 1–4 done, part 6 done, part 7 now active", or "nothing new" (§19): runs of parts newly done, then
    /// each part newly active, joined by the list formatter.</summary>
    public static string Changes(IReadOnlyList<int> done, IReadOnlyList<int> active)
    {
        var said = new List<string>();
        for (var i = 0; i < done.Count;)
        {
            var j = i;
            while (j + 1 < done.Count && done[j + 1] == done[j] + 1)
                j++;
            said.Add(j > i ? SessionTexts.StoryPartsDone(first: done[i], last: done[j]) : SessionTexts.StoryPartDone(number: done[i]));
            i = j + 1;
        }
        said.AddRange(active.Select(n => SessionTexts.StoryPartActive(number: n)));
        return said.Count == 0 ? SessionTexts.StoryNothingNew : QuestList.List(said);
    }

    /// <summary>
    /// The chapters' states (§19): fresh while, since a chapter's screenshot, no raid ended, no story-related log event came
    /// (a start, completion or failure of one of its parts, a quest a part needs or a quest that needs a part) and fewer
    /// than 7 days passed; possibly out of date once any of these happened, or where the logs show a part done that the
    /// reading has as active or not started (drift).
    /// </summary>
    /// <param name="logQuests">The quests' states from the logs alone, completions a later quest implies included.</param>
    /// <param name="lastLogEvent">Each quest's newest log event, UTC.</param>
    /// <param name="raidEnds">When the mode's raids ended, UTC.</param>
    public static StoryView View(GameData data, IReadOnlyDictionary<string, StoryRecord> records, IReadOnlyDictionary<string, QuestStatus> logQuests,
        IReadOnlyDictionary<string, DateTime> lastLogEvent, IReadOnlyList<DateTime> raidEnds, DateTime now)
    {
        var chapters = new Dictionary<string, StoryChapterState>(StringComparer.Ordinal);
        if (records.Count == 0)
            return new StoryView(chapters);
        // The quests that need each quest, for "a quest that needs one of them".
        var needers = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var task in data.Tasks.Values)
            foreach (var need in task.TaskRequirements ?? [])
                (needers.TryGetValue(need.Task, out var list) ? list : needers[need.Task] = []).Add(task.Id);
        foreach (var (id, steps) in QuestFacts.Of(data).Chapters)
        {
            if (!records.TryGetValue(id, out var record))
                continue;
            var related = new HashSet<string>(steps, StringComparer.Ordinal) { id };
            foreach (var step in steps)
            {
                related.UnionWith((data.Tasks[step].TaskRequirements ?? []).Select(r => r.Task));
                related.UnionWith(needers.GetValueOrDefault(step) ?? []);
            }
            var age = now - record.ShotAt;
            var raids = raidEnds.Count(e => e > record.ShotAt);
            var evented = related.Any(q => lastLogEvent.TryGetValue(q, out var at) && at > record.ShotAt);
            var drift = steps.Any(s => logQuests.GetValueOrDefault(s)?.State == QuestState.Completed
                                       && record.Parts.TryGetValue(s, out var p) && p is StoryPartState.Active or StoryPartState.ProbablyStarted or StoryPartState.NotStarted);
            var stale = raids > 0 || evented || age >= StaleAfter || drift;
            chapters[id] = new StoryChapterState(stale ? StoryFreshness.Stale : StoryFreshness.Fresh, record, age < TimeSpan.Zero ? TimeSpan.Zero : age, raids, drift);
        }
        return new StoryView(chapters);
    }

    /// <summary>Active and probably-started screenshot parts join the quest pipeline; log states and inferred completions win.
    /// A probably-started part that another active part waits for is told so (<see cref="QuestStatus.WaitsForPart"/>).</summary>
    public static Dictionary<string, QuestStatus> WithActive(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, StoryView story)
    {
        var result = quests.ToDictionary(p => p.Key, p => p.Value, StringComparer.Ordinal);
        foreach (var chapter in QuestFacts.Of(data).Chapters)
            if (story.Of(chapter.Key).Record is { } record && !Finished(data, chapter.Key, record, quests))
                foreach (var id in chapter.Value)
                    if (record.Parts.GetValueOrDefault(id) is StoryPartState.Active or StoryPartState.ProbablyStarted
                        && (result.GetValueOrDefault(id) is null or { State: QuestState.NotStarted }))
                        result[id] = new QuestStatus(id, QuestState.Active, ObservationSource.StoryScreenshot, record.ShotAt)
                        {
                            WaitsForPart = record.Parts[id] == StoryPartState.ProbablyStarted ? WaitsFor(data, result, record, chapter.Value, id) : null,
                        };
        return result;
    }

    /// <summary>Whether the start of a story part, or of a chapter any of whose parts ran, is behind the player: the logs or
    /// the chapter's screen show it active, done or failed (§10, *Where a chapter starts*).</summary>
    public static bool Begun(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, StoryView story, ApiTask task)
    {
        if (task.Story is not { } of)
            return false;
        var record = story.Of(of.Chapter ?? task.Id).Record;
        return (of.Chapter is null ? QuestFacts.Of(data).Chapters.GetValueOrDefault(task.Id) ?? [] : []).Append(task.Id)
            .Any(id => quests.GetValueOrDefault(id) is { State: not QuestState.NotStarted }
                || record?.Parts.GetValueOrDefault(id) is StoryPartState.Active or StoryPartState.ProbablyStarted or StoryPartState.Done or StoryPartState.Failed);
    }

    /// <summary>Whether one of a chapter's endings was reached: what its other ways left unfinished is over with it (§21).</summary>
    internal static bool Finished(GameData data, string chapter, StoryRecord record, IReadOnlyDictionary<string, QuestStatus> quests) =>
        data.QuestCorrections?.StoryEndings.FirstOrDefault(e => e.Chapter == chapter)?.Endings.Any(e =>
            record.Parts.GetValueOrDefault(e.Last) == StoryPartState.Done || quests.GetValueOrDefault(e.Last)?.State == QuestState.Completed) == true;

    // The number of the part that ends when this one starts, while the reading has it active and the logs don't show it over
    // (§19, *Waiting for another part*); null where none does.
    private static int? WaitsFor(GameData data, IReadOnlyDictionary<string, QuestStatus> quests, StoryRecord record, IReadOnlyList<string> parts, string id)
    {
        for (var i = 0; i < parts.Count; i++)
            if (record.Parts.GetValueOrDefault(parts[i]) == StoryPartState.Active && QuestFacts.Of(data).StoryWaits[id].Contains(parts[i])
                && quests.GetValueOrDefault(parts[i])?.State is not (QuestState.Completed or QuestState.Failed))
                return i + 1;
        return null;
    }

    /// <summary>The waiting parts among the quests, each with the number of the part it waits for: what a plan leaves out of
    /// its work (<see cref="Planning"/>).</summary>
    public static IReadOnlyDictionary<string, int> Waiting(IReadOnlyDictionary<string, QuestStatus> quests) =>
        quests.Values.Where(q => q is { State: QuestState.Active, WaitsForPart: not null })
            .ToDictionary(q => q.QuestId, q => q.WaitsForPart!.Value, StringComparer.Ordinal);

    /// <summary>The map's marks and zones without those of the waiting parts, but for the quest the player has open.</summary>
    public static MapContent? OnMap(MapContent? content, IReadOnlyDictionary<string, QuestStatus> quests, string? open)
    {
        bool Hidden(string? quest) => quest is not null && quest != open && quests.GetValueOrDefault(quest)?.WaitsForPart is not null;
        return content is null || !content.Markers.Any(m => Hidden(m.Group)) && !content.Zones.Any(z => Hidden(z.Group)) ? content
            : content with { Markers = content.Markers.Where(m => !Hidden(m.Group)).ToList(), Zones = content.Zones.Where(z => !Hidden(z.Group)).ToList() };
    }

    /// <summary>The parts read as done, as observations for the quests' states (§19, *Answers, goal rows and Plan*): a part
    /// counts as done only when done, read or implied; one active or not started as read counts as nothing.</summary>
    public static IEnumerable<QuestObservation> DoneObservations(GameMode mode, IReadOnlyDictionary<string, StoryRecord> records, TimeZoneInfo? zone) =>
        records.SelectMany(c => c.Value.Parts.Where(p => p.Value == StoryPartState.Done)
            .Select(p => new QuestObservation(mode, p.Key, QuestState.Completed, ObservationSource.StoryScreenshot,
                TimeZoneInfo.ConvertTimeFromUtc(c.Value.ShotAt, zone ?? TimeZoneInfo.Local), "story:" + c.Key)));

    /// <summary>"12 s", "4 min", "2 h", as the status bar's last fix says an age; from a day on, "3 days" (build ruling,
    /// 2026-12-19: a reading stays up to 7 days, where hours would read "150 h").</summary>
    public static string AgeText(TimeSpan age) =>
        age.TotalSeconds < 60 ? SessionTexts.StoryAgeSeconds(seconds: Math.Max(0, (int)age.TotalSeconds))
        : age.TotalMinutes < 60 ? SessionTexts.StoryAgeMinutes(minutes: (int)age.TotalMinutes)
        : age.TotalHours < 24 ? SessionTexts.StoryAgeHours(hours: (int)age.TotalHours)
        : SessionTexts.StoryAgeDays(days: (int)age.TotalDays);
}

/// <summary>
/// The story chapters' readings, one set per game mode, kept in the settings as <c>story.&lt;mode&gt;</c> (§19, *What is
/// kept*): per chapter the screenshot's time and each part's state as read, and the record before it for UNDO until the
/// next reading of that chapter.
/// </summary>
/// <param name="read">Reads a setting (null when unset).</param>
/// <param name="write">Writes a setting.</param>
public sealed class StoryBook(Func<string, string?> read, Action<string, string> write)
{
    private sealed record Kept(StoryRecord Now, StoryRecord? Before);

    private readonly Dictionary<GameMode, Dictionary<string, Kept>> _byMode = [];

    /// <summary>The setting a mode's readings are kept in.</summary>
    public static string Key(GameMode mode) => $"story.{mode}";

    /// <summary>The mode's chapters' records: a copy.</summary>
    public IReadOnlyDictionary<string, StoryRecord> Of(GameMode mode) =>
        Loaded(mode).ToDictionary(k => k.Key, k => k.Value.Now, StringComparer.Ordinal);

    /// <summary>The chapter's record, or null.</summary>
    public StoryRecord? Get(GameMode mode, string chapterId) => Loaded(mode).GetValueOrDefault(chapterId)?.Now;

    /// <summary>A reading's record kept as the chapter's, the one before it held for UNDO.</summary>
    public void Take(GameMode mode, string chapterId, StoryRecord record)
    {
        var kept = Loaded(mode);
        kept[chapterId] = new Kept(record, kept.GetValueOrDefault(chapterId)?.Now);
        Save(mode);
    }

    /// <summary>UNDO (§19): the chapter's record before the reading of <paramref name="shotAt"/> put back (none, where that
    /// reading was its first). False when that reading is no longer the chapter's.</summary>
    public bool Undo(GameMode mode, string chapterId, DateTime shotAt)
    {
        var kept = Loaded(mode);
        if (kept.GetValueOrDefault(chapterId) is not { } held || held.Now.ShotAt != shotAt)
            return false;
        if (held.Before is { } before)
            kept[chapterId] = new Kept(before, null);
        else
            kept.Remove(chapterId);
        Save(mode);
        return true;
    }

    /// <summary>Every reading of the mode made older (a developer script's "story age").</summary>
    public void Age(GameMode mode, TimeSpan by)
    {
        var kept = Loaded(mode);
        foreach (var (id, k) in kept.ToList())
            kept[id] = new Kept(k.Now with { ShotAt = k.Now.ShotAt - by }, k.Before is { } b ? b with { ShotAt = b.ShotAt - by } : null);
        Save(mode);
    }

    private Dictionary<string, Kept> Loaded(GameMode mode)
    {
        if (_byMode.TryGetValue(mode, out var kept))
            return kept;
        kept = new Dictionary<string, Kept>(StringComparer.Ordinal);
        try
        {
            if (read(Key(mode)) is { Length: > 0 } text && JsonNode.Parse(text) is JsonObject chapters)
                foreach (var (id, node) in chapters)
                    if (Record(node) is { } now)
                        kept[id] = new Kept(now, Record(node?["before"]));
        }
        catch (System.Text.Json.JsonException e)
        {
            AppLog.Warn("Story progress setting couldn't be read: starting without it", e);
        }
        return _byMode[mode] = kept;
    }

    private static StoryRecord? Record(JsonNode? node)
    {
        if (node?["at"]?.GetValue<string>() is not { } at
            || !DateTime.TryParse(at, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var shot))
            return null;
        var parts = new Dictionary<string, StoryPartState>(StringComparer.Ordinal);
        foreach (var (step, state) in node["parts"] as JsonObject ?? new JsonObject())
            if (Enum.TryParse<StoryPartState>(state?.GetValue<string>(), ignoreCase: true, out var s))
                parts[step] = s;
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (objective, value) in node["words"] as JsonObject ?? new JsonObject())
            if (value?.GetValue<string>() is { } text && !string.IsNullOrWhiteSpace(text))
                words[objective] = text;
        return new StoryRecord(DateTime.SpecifyKind(shot, DateTimeKind.Utc), parts) { ObjectiveWords = words };
    }

    private static JsonObject Node(StoryRecord record)
    {
        var parts = new JsonObject();
        foreach (var (step, state) in record.Parts)
            parts[step] = state.ToString();
        var words = new JsonObject();
        foreach (var (objective, text) in record.ObjectiveWords)
            words[objective] = text;
        return new JsonObject { ["words"] = words, ["at"] = record.ShotAt.ToString("o", CultureInfo.InvariantCulture), ["parts"] = parts };
    }

    private void Save(GameMode mode)
    {
        var chapters = new JsonObject();
        foreach (var (id, k) in Loaded(mode))
        {
            var node = Node(k.Now);
            if (k.Before is { } before)
                node["before"] = Node(before);
            chapters[id] = node;
        }
        write(Key(mode), chapters.ToJsonString());
    }
}
