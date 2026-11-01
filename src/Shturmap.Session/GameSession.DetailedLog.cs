namespace Shturmap.Session;

// The Detailed log setting (owner, 2026-11-01, after a player's report that the stash desk no longer updated: "add an
// option to include the extensive logging even in the release version"; docs/DESIGN.md §4, "Settings", §8, "App log"):
// the app log writes its DEBUG lines in any build while it is ticked, as --verbose does for developers. Off unless
// ticked; saved with the app's settings; --verbose and --demo force the lines whatever it says (AppLog.VerboseForced).
// The log keeps its rules (no positions, no ids, the user folder masked) and its daily cap.
public sealed partial class GameSession
{
    /// <summary>The key of "Detailed log" in the app's settings ("on" or "off"; absent is off).</summary>
    public const string DetailedLogSetting = "log.detailed";

    private volatile bool _detailedLog;

    /// <summary>Whether the saved setting says on. Only "on" does: a longer log is never a default.</summary>
    public static bool DetailedLogOn(string? setting) => setting == "on";

    // Under the gate, as the settings file opens: the saved tick, and the app log's DEBUG lines with it.
    private void OpenDetailedLog()
    {
        _detailedLog = DetailedLogOn(_store?.GetSetting(DetailedLogSetting));
        AppLog.Detailed = _detailedLog;
        if (_detailedLog)
            AppLog.Info("Detailed log: on");
    }

    /// <summary>
    /// The "Detailed log" tick, saved with the app's settings: the app log's DEBUG lines start or stop at once
    /// (<see cref="AppLog.Detailed"/>; <c>--verbose</c> and <c>--demo</c> keep them on whatever it says), and one INFO line
    /// says so.
    /// </summary>
    public async Task SetDetailedLogAsync(bool on)
    {
        await _gate.WaitAsync();
        try
        {
            _store?.SetSetting(DetailedLogSetting, on ? "on" : "off");
            _detailedLog = on;
            AppLog.Detailed = on;
            AppLog.Info("Detailed log: " + (on ? "on" : "off"));
            Publish();
        }
        finally
        {
            _gate.Release();
        }
    }
}
