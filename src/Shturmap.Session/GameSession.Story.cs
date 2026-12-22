using Shturmap.Core.Logs;
using Shturmap.Core.Quests;
using Shturmap.Core.Raid;
using Shturmap.Data.TarkovDev;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session;

// Story progress from screenshots (docs/QUESTVIEW.md §19): a reading of the game's story chapter screen taken into its
// chapter's record, its notice with UNDO, and what tells a reading's freshness: the raids ended and the quests' log events
// since. The story chapter screen's reader and a developer script's made-up readings use the same consumer.
public sealed partial class GameSession
{
    /// <summary>The catalogue facts available to match a story screen. Unnamed conditions supply no invented words.</summary>
    public static IReadOnlyList<StoryChapterCandidate> StoryCandidates(GameData data) => QuestFacts.Of(data).Chapters.Select(c =>
        new StoryChapterCandidate(c.Key, data.Tasks[c.Key].Name, c.Value.Select(id =>
        {
            var task = data.Tasks[id];
            var objectives = (task.Objectives ?? []).Select(o => new StoryObjectiveCandidate(o.Id, o.Type,
                string.Join(" ", new[] { o.Description ?? "", data.TraderName(task.Trader), o.Count?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "" }
                    .Concat((o.Zones ?? []).Select(z => z.Name ?? z.Id?.Replace('_', ' ') ?? ""))),
                (o.Items ?? []).Select(i => data.ItemNamesInEnglish.GetValueOrDefault(i) ?? "").ToList(),
                (o.Maps ?? []).Select(m => data.Maps.GetValueOrDefault(m)?.Name ?? "").ToList(), o.Optional) { WordHashes = o.WordHashes ?? [] }).ToList();
            var needs = (task.TaskRequirements ?? []).Where(r => r.Status is ["complete"]).Select(r => r.Task).ToList();
            return new StoryPartCandidate(id, objectives, needs)
            {
                FromWiki = task.Story?.WikiLicence is not null,
                Needs = (task.TaskRequirements ?? []).Select(r => r.Task).ToList(),
                Requirements = (task.TaskRequirements ?? []).Select(r => new QuestRequirement(r.Task, r.Status ?? [])).ToList(),
            };
        }).ToList())).ToList();

    // The story chapters' readings, per mode, in the settings (story.<mode>).
    private StoryBook? _story;

    // The quests' states from the logs alone, completions a later quest implies included: what drift is told against.
    private Dictionary<string, QuestStatus> _logQuests = new();

    // Each quest's newest log event, UTC: a story-related one after a chapter's screenshot makes it possibly out of date.
    private Dictionary<string, DateTime> _lastQuestLog = new(StringComparer.Ordinal);

    // When each mode's raids ended, UTC, as the logs have them, live or read back at start.
    private readonly Dictionary<GameMode, List<DateTime>> _raidEnds = [];

    // The reading the standing notice's UNDO takes back: its chapter and screenshot time.
    private sealed record StoryUndoHeld(int Id, GameMode Mode, string ChapterId, DateTime ShotAt);

    private StoryUndoHeld? _storyUndo;
    private int _storyUndoIds;

    /// <summary>How long a story reading's notice with UNDO stands: as the desk's (§19).</summary>
    public const double StoryUndoSeconds = DeskUndoSeconds;

    private DateTime Utc(DateTime time) => WallClock.Instants(time, Zone)[0];

    // Under the gate (RaidOver): a raid that started is over, by its mode (the session's where the log didn't say one).
    private void StoryRaidOver(RaidEnded ended)
    {
        if (ended.Previous.RaidStartedAt is null)
            return;
        var mode = ended.Previous.Mode != GameMode.Unknown ? ended.Previous.Mode : _mode;
        (_raidEnds.TryGetValue(mode, out var ends) ? ends : _raidEnds[mode] = []).Add(Utc(ended.At));
    }

    // Under the gate (RecomputeQuests): the quests' states from the log's observations, and with the parts read as done
    // (§19: a part counts as done only when done, read or implied).
    private Dictionary<string, QuestStatus> ResolveQuests(IReadOnlyList<QuestObservation> log,
        Func<string, IEnumerable<QuestRequirement>> requirements, Func<string, string> name)
    {
        _logQuests = QuestProgress.Resolve(log, requirements, name);
        _lastQuestLog = log.GroupBy(o => o.QuestId, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Max(o => Utc(o.At)), StringComparer.Ordinal);
        var records = _story?.Of(_mode) ?? new Dictionary<string, StoryRecord>();
        var readDone = StoryProgress.DoneObservations(_mode, records, Zone)
            .Where(o => _logQuests.GetValueOrDefault(o.QuestId) is null or { State: QuestState.NotStarted });
        var resolved = records.Count == 0 ? _logQuests : QuestProgress.Resolve(log.Concat(readDone), requirements, name);
        return _data is null ? resolved : StoryProgress.WithActive(_data, resolved, StoryNow());
    }

    // Under the gate (Publish): the chapters' states for the view.
    private StoryView StoryNow() =>
        _data is null || _story is null || !QuestList.HasStory(_data) ? StoryView.None
            : StoryProgress.View(_data, _story.Of(_mode), _logQuests, _lastQuestLog, _raidEnds.GetValueOrDefault(_mode) ?? [], Utc(Clock()));

    /// <summary>
    /// A reading of the game's story chapter screen, the story reader's or a developer script's (§19): taken into its
    /// chapter's record, a part read as done staying done and an unread one keeping its last state, and said in a notice
    /// with UNDO for 8 s ("{chapter}: parts 3–5 done", or "{chapter}: on part 6" when unchanged). A screen that couldn't
    /// be read (no chapter), or one of a chapter the data doesn't have, changes nothing and says so.
    /// </summary>
    /// <param name="shotAt">The screenshot file's time, as the PC's clock gives it.</param>
    public async Task TakeStoryAsync(StoryChapterReading reading, DateTime shotAt)
    {
        await _gate.WaitAsync();
        try
        {
            TakeStory(reading, shotAt);
            Publish();
        }
        finally
        {
            _gate.Release();
        }
    }

    // Under the gate.
    private void TakeStory(StoryChapterReading reading, DateTime shotAt)
    {
        if (_data is null || _story is null)
            return;
        var at = Utc(shotAt);
        var before = reading.ChapterId is { } chapter ? _story.Get(_mode, chapter) : null;
        if (StoryProgress.Take(_data, reading, before, at) is not { } taken)
        {
            AppLog.Info(reading.Failure is not null ? "Story chapter screenshot could not identify progress" : reading.ChapterId is null ? "Story chapter screenshot couldn't be read" : "Story chapter screenshot of a chapter the data doesn't have: nothing changed");
            Study.Game("story.unread", ("known", reading.ChapterId is not null));
            Say(reading.Failure == StoryChapterReader.CurrentPartNotIdentified && reading.ChapterId is { } known && _data.Tasks.ContainsKey(known)
                ? SessionTexts.StoryCurrentPartNotIdentified(chapter: QuestList.NameOf(_data, known))
                : SessionTexts.StoryReadFailed);
            return;
        }
        _story.Take(_mode, taken.ChapterId, taken.Record);
        _storyUndo = new StoryUndoHeld(++_storyUndoIds, _mode, taken.ChapterId, at);
        var parts = taken.Record.Parts.Values;
        AppLog.Info($"Story chapter read from a screenshot ({_mode}): {reading.Parts.Count} parts, " +
                    $"{parts.Count(p => p == StoryPartState.Done)} done, {parts.Count(p => p == StoryPartState.Active)} active, " +
                    $"{reading.Parts.Count(p => p == StoryPartState.Unread)} unread");
        Study.Game("story.read", ("parts", reading.Parts.Count), ("words", taken.Record.ObjectiveWords.Count), ("unread", reading.Parts.Count(p => p == StoryPartState.Unread)));
        RecomputeQuests();
        Say(taken.Notice, StoryUndoSeconds, storyUndo: new StoryUndoOffer(_storyUndo.Id));
    }

    /// <summary>The story reading's notice's UNDO (§19): the chapter's record before that reading put back. False when it
    /// is no longer the chapter's (another reading came) or was put back already.</summary>
    public async Task<bool> UndoStoryAsync(int id)
    {
        await _gate.WaitAsync();
        try
        {
            if (_storyUndo is not { } held || held.Id != id || _story is null)
                return false;
            _storyUndo = null;
            if (!_story.Undo(held.Mode, held.ChapterId, held.ShotAt))
                return false;
            AppLog.Info($"Story chapter's reading undone ({held.Mode})");
            Study.Ui("story.undo");
            RecomputeQuests();
            Publish();
            return true;
        }
        finally
        {
            _gate.Release();
        }
    }

#if DEVTOOLS
    /// <summary>
    /// Developer view: a made-up reading of the story chapter <paramref name="chapterId"/> as a screenshot taken now would
    /// give it (a script's "story read"; §19's seam): the parts named done, active or unread, the others
    /// probably started where their needs are met, else not started, as the reader infers them.
    /// </summary>
    public Task DevReadStoryAsync(string chapterId, IReadOnlyCollection<int> done, IReadOnlyCollection<int> active, IReadOnlyCollection<int> unread,
        IReadOnlyCollection<int> failed, bool withWords = false)
    {
        var steps = _data is null ? 0 : QuestFacts.Of(_data).Chapters.GetValueOrDefault(chapterId)?.Count ?? 0;
        var parts = Enumerable.Range(1, Math.Max(steps, done.Concat(active).Concat(unread).Concat(failed).DefaultIfEmpty(0).Max()))
            .Select(n => done.Contains(n) ? StoryPartState.Done : active.Contains(n) ? StoryPartState.Active
                : unread.Contains(n) ? StoryPartState.Unread : failed.Contains(n) ? StoryPartState.Failed : StoryPartState.NotStarted)
            .ToArray();
        if (_data is not null && StoryCandidates(_data).FirstOrDefault(c => c.Id == chapterId) is { } chapter && chapter.Parts.Count == parts.Length)
            StoryChapterReader.MarkProbablyStarted(chapter, parts);
        AppLog.Info($"Developer view: a story chapter's reading of {parts.Length} parts, as a screenshot taken now would give it");
        var words = new Dictionary<string, string>(StringComparer.Ordinal);
        // The lines of the parts read are read too, as the endings count them (§21); a bare mark leaves the parts their names.
        if (_data is not null && QuestFacts.Of(_data).Chapters.GetValueOrDefault(chapterId) is { } ids)
            foreach (var number in done.Concat(active).Concat(failed).Where(n => n >= 1 && n <= ids.Count))
                foreach (var objective in _data.Tasks[ids[number - 1]].Objectives ?? [])
                    words[objective.Id] = withWords && active.Contains(number) ? "Locate the copper test beacon" : "·";
        return TakeStoryAsync(new StoryChapterReading(chapterId, parts) { ObjectiveWords = words }, Clock());
    }

    /// <summary>Developer view: a story chapter screen that couldn't be read (a script's "story fail").</summary>
    public Task DevFailStoryAsync() => TakeStoryAsync(new StoryChapterReading(null, []), Clock());

    /// <summary>Developer view: every story reading of the mode made older (a script's "story age").</summary>
    public async Task DevAgeStoryAsync(TimeSpan by)
    {
        await _gate.WaitAsync();
        try
        {
            _story?.Age(_mode, by);
            AppLog.Info($"Developer view: story readings aged by {by.TotalDays:0.#} days");
            Publish();
        }
        finally
        {
            _gate.Release();
        }
    }
#endif
}
