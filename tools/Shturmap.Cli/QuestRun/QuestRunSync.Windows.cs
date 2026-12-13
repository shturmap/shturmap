using Shturmap.Core.Logs;
using Shturmap.Game.Install;
using Shturmap.Game.Logs;

namespace Shturmap.Cli.QuestRun;

internal static class QuestRunSyncWindows
{
    internal static IReadOnlyList<SyncSession> Locate(SyncStore store) =>
        new InstallLocator(new WindowsGameEnvironment()).Locate(store.InstallFolder).AllLogsFolders
            .SelectMany(folder => Directory.EnumerateDirectories(folder, "log_*")
                .OrderBy(path => InstallLocator.SessionStart(Path.GetFileName(path))))
            .Select(path => new SyncSession(path, InstallLocator.SessionStart(Path.GetFileName(path)), GameBuild.Of(Path.GetFileName(path)))).ToList();

    internal static IReadOnlyList<GameEvent> Read(string path) => LogTailer.ReadSession(path);
}
