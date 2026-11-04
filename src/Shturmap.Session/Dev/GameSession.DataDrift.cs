#if DEVTOOLS
using System.Text.Json;
using Shturmap.Core.Logs;
using Shturmap.Data.TarkovDev;

namespace Shturmap.Session;

// tarkov.dev's data changed substantially (owner, 2026-11-04, decision page: D5; docs/DESIGN.md §8, "Developer aids",
// tarkov.dev's data changed): a developer build compares each load with the snapshot it kept last, beside the game build's
// notice, and says what changed in a line, with the whole list in a report in the data folder's data-drift.
public sealed partial class GameSession
{
    /// <summary>
    /// Whether to compare each load of tarkov.dev's data with the snapshot kept last and say when it changed past the
    /// thresholds (<see cref="DataDrift"/>), for the checks of docs/UPDATES.md. Developer builds only; off in snapshot,
    /// fake-game and demo runs, which would take the news before the developer's own session sees it.
    /// </summary>
    public bool NoticeDataDrift { get; set; }

    // One comparison at a time: the data and the item sources load close together and share the kept file.
    private readonly SemaphoreSlim _driftGate = new(1, 1);

    private void SeeDataDrift(Func<DriftSnapshot> snapshot)
    {
        if (NoticeDataDrift)
            _ = Task.Run(() => DataDriftAsync(snapshot));
    }

    private async Task DataDriftAsync(Func<DriftSnapshot> snapshot)
    {
        try
        {
            await _driftGate.WaitAsync(_stop.Token);
            DataDrift.Seen seen;
            DriftSnapshot now;
            try
            {
                now = snapshot();
                seen = DataDrift.See(DataDrift.FolderIn(paths.Root), now);
            }
            finally
            {
                _driftGate.Release();
            }
            if (seen.First)
                AppLog.Info($"Data drift: the first snapshot of {DataDrift.ModeName(now.Mode)} kept");
            if (seen is not { Report: { Changes.Count: > 0 } report, ReportPath: { } file })
                return;
            var line = report.Line();
            AppLog.Info($"{line}; report {Path.GetFileName(file)}");
            Study.Game("data.drift", ("mode", now.Mode), ("changes", report.Changes.Count), ("report", Path.GetFileName(file)));
            await SayAsync(line, 20);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
        {
            AppLog.Warn($"Data drift not checked: {e.GetType().Name}: {e.Message}");
        }
        catch (Exception e) when (e is OperationCanceledException or ObjectDisposedException)
        {
        }
    }
}
#endif
