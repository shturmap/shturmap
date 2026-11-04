using System.Diagnostics;
using Shturmap.Core.Desk;
using Shturmap.Core.Logs;
using Shturmap.Core.Raid;
using Shturmap.Game.Screenshots;

namespace Shturmap.Session;

// Feedback while a menu screenshot is read (owner, 2026-11-04, decision page: D1 C + D, "Also maybe the sweep animation in
// the outlines?"; docs/DESIGN.md §4, *The stash desk*, *While a screenshot is read*): a GEAR or stash screenshot took 2.25 to
// 3.71 s to read on the owner's PC with nothing on screen changing until all of it was done (measured 2026-11-03). Now the
// status bar says READING from the moment the file is seen; the desk's reading hands over its outline once the layout pass
// knows every item's frame (about 0.3 s in), then each region as it is read, and its whole reading before the stash marks
// and the Tasks check run, so the desk is up 0.6 to 0.9 s sooner. Each hand-over publishes the page as far as the reading
// has come (DeskUnderway.Compose; SessionSnapshot.Desk with its Underway).
public sealed partial class GameSession
{
    /// <summary>
    /// Reads a menu screenshot for the stash desk handing over what it reads as it goes (<see cref="DeskStep"/>), in place of
    /// <see cref="DeskReader"/> (tests); the step is the session's own. Null: the app's reader, or <see cref="DeskReader"/>.
    /// </summary>
    public Func<string, DeskCatalogue, DateTimeOffset, Func<DeskStep, Task>, CancellationToken, Task<DeskReading?>>? DeskStepReader { get; init; }

    /// <summary>A pause after each region the desk's reading hands over (developer runs: "--dev-read-slow &lt;ms&gt;", so the
    /// states of a reading can be pictured headless; zero otherwise).</summary>
    public TimeSpan DeskStepDelay { get; init; }

    // One menu screenshot's readings: its number, when it started, and the desk's reading as it was taken, once it was.
    private sealed class MenuRun(int id)
    {
        public int Id { get; } = id;

        public long Started { get; } = Stopwatch.GetTimestamp();

        public DeskReading? Desk { get; set; }

        public DeskChange? Change { get; set; }
    }

    private int _menuRuns;

    // How many menu screenshots are being read now (screenshots come in a row: the owner took five in 30 s).
    private int _screenshotsReading;

    private bool _screenshotReading => _screenshotsReading > 0;

    // The desk reading under way: the run, the mode it was taken in, the screenshot's outline and the regions read so far.
    // The newest run's outline stands; an older run's steps after it are its own, and its whole reading is taken as ever.
    private sealed record DeskUnderwayRun(int Run, GameMode Mode, DeskPage Outline, List<DeskRegion> Read);

    private DeskUnderwayRun? _deskUnderway;

    // What the desk's reading of a menu screenshot hands over (outside the gate; the reading waits for it): the outline, a
    // region, the whole reading, each published as it comes. The whole reading is taken into the page at once, before the
    // stash marks and the Tasks check run (TakeMenu doesn't take it again).
    private async Task DeskStepAsync(MenuRun run, DeskStep step)
    {
        await _gate.WaitAsync();
        try
        {
            if (!_readStash || _data is null || _tracker.State.Phase != RaidPhase.Menu)
                return;
            var ms = Stopwatch.GetElapsedTime(run.Started).TotalMilliseconds;
            switch (step)
            {
                case DeskOutlined outlined:
                    _deskUnderway = new DeskUnderwayRun(run.Id, _mode, outlined.Outline, []);
                    AppLog.Info($"Desk outline from a menu screenshot ({outlined.Screen}): {outlined.Outline.Regions.Count} regions, " +
                                $"{outlined.Outline.Regions.Sum(r => r.Cells.Count)} frames, {ms:0} ms into the reading");
                    Study.Game("desk.outline", ("screen", outlined.Screen), ("ms", ms));
                    break;
                case DeskRegionRead read when _deskUnderway is { } underway && underway.Run == run.Id:
                    underway.Read.Add(read.Region);
                    AppLog.Debug($"Desk region read: {read.Region.Key}, {read.Region.Cells.Count} cells, {ms:0} ms into the reading");
                    break;
                case DeskRead whole:
                    run.Desk = whole.Reading;
                    run.Change = TakeDesk(whole.Reading, whole.Reading.Ms);
                    if (_deskUnderway?.Run == run.Id)
                        _deskUnderway = null;
                    AppLog.Info($"Desk up from a menu screenshot {ms:0} ms into the reading; the stash marks and the Tasks check after it");
                    break;
                default:
                    return;
            }
            Publish();
        }
        finally
        {
            _gate.Release();
        }
        if (DeskStepDelay > TimeSpan.Zero && step is DeskRegionRead or DeskOutlined)
            await Task.Delay(DeskStepDelay, _stop.Token);
    }

    // Under the gate, for the snapshot: the page as far as the reading under way has come, with its values; null while none
    // is under way in this mode.
    private DeskView? DeskUnderwayView()
    {
        if (_deskUnderway is not { } underway || underway.Mode != _mode)
            return null;
        var before = _desk.Page(_mode);
        var (page, reading, changed) = DeskUnderway.Compose(before, underway.Outline, underway.Read);
        var sources = _sources;
        var data = _data;
        var flea = DeskData.Flea(sources);
        Func<string, DeskItemFacts?> facts = id => DeskData.Facts(sources, id);
        var sheet = DeskSheet.Of(page, facts, flea, DeskKeepNow(), traderName: id => data?.TraderName(id) ?? "");
        return new DeskView(_mode, sheet, changed, false, _deskReadings + 1, sources?.PricesAt)
        {
            FactsOf = facts,
            Flea = flea,
            PricesScannedAt = sources?.ScannedAt,
            PricesReached = DeskPricesReached(),
            Underway = new DeskUnderway(reading, before is { Regions.Count: > 0 }),
        };
    }
}
