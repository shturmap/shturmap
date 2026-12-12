using Shturmap.Cli.QuestRun;
using Shturmap.Session;

namespace Shturmap.Cli;

// The Windows adapter is excluded from the platform-independent data tests. This partial calls the existing
// private GameRunning check and zones runner without changing either command's implementation.
internal static partial class ZonesCommand
{
    internal static ZoneReading ReadForQuestRun()
    {
        var path = Path.Combine(AppPaths.Default.Root, "zones", "manifest.json");
        if (GameRunning())
            return new ZoneReading(path, "zones not re-read: game running; last reading reused");
        var previousExit = Environment.ExitCode;
        Run([]);
        var failed = Environment.ExitCode != previousExit;
        Environment.ExitCode = previousExit;
        return new ZoneReading(path, failed ? "zones not re-read: could not refresh; last reading reused"
            : "zones: existing reader and file-stamp cache used");
    }
}
