using Shturmap.Data.Http;
using Shturmap.Data.TarkovDev;
using Shturmap.Core.Logs;

namespace Shturmap.Cli;

/// <summary>
/// <c>shturmap-cli drift</c>: the developer build's check of tarkov.dev's data by hand (docs/UPDATES.md, step 1; owner,
/// 2026-11-04, D5). With a mode, the cache's data (as the audits load it, in English) against the snapshot the dev build
/// kept last in the data folder's data-drift; with two snapshot files, the one against the other. Prints the report the
/// dev build's notice writes. <c>--keep</c> makes the cache's snapshot the kept one (the dev build then has no news of
/// it); <c>--save &lt;file&gt;</c> writes it to a file, to compare with a later one.
/// </summary>
internal static class DriftCommand
{
    public static async Task RunAsync(IReadOnlyList<string> args)
    {
        var plain = args.Where((a, i) => !a.StartsWith("--", StringComparison.Ordinal) && (i == 0 || args[i - 1] != "--save")).ToList();
        if (plain is [var oldFile, var newFile] && oldFile.EndsWith(".json", StringComparison.OrdinalIgnoreCase))
        {
            if (DataDrift.Read(oldFile) is not { } a || DataDrift.Read(newFile) is not { } b)
            {
                Console.WriteLine($"Not a snapshot of shape {DriftSnapshot.Shape}: {(DataDrift.Read(oldFile) is null ? oldFile : newFile)}");
                return;
            }
            Console.Write(DataDrift.Compare(a, b).Text());
            return;
        }
        var mode = plain.FirstOrDefault() ?? "pve";
        var gameMode = GameLogParser.ModeFrom(mode == "seasonal" ? "PvpSeason" : mode);
        var loader = new GameDataLoader(new CachedHttp(CachedHttp.CreateClient(), Shturmap.Session.AppPaths.Default.DataCache));
        var data = await loader.LoadAsync(gameMode, "en");
        var sources = await loader.LoadSourcesAsync(gameMode, "en");
        var at = DateTimeOffset.Now;
        var now = DriftSnapshot.Of(gameMode, "en", sources, at).Over(DriftSnapshot.Of(data, at));
        var folder = DataDrift.FolderIn(Shturmap.Session.AppPaths.Default.Root);
        var keptPath = DataDrift.KeptPath(folder, now.Mode);
        if (args.Contains("--save") && args.SkipWhile(a => a != "--save").Skip(1).FirstOrDefault() is { } save)
        {
            DataDrift.Write(save, now);
            Console.WriteLine($"Snapshot written: {save}");
        }
        var kept = DataDrift.Read(keptPath);
        if (kept is null)
            Console.WriteLine($"No kept snapshot of {DataDrift.ModeName(now.Mode)} yet ({keptPath}).");
        else
            Console.Write(DataDrift.Compare(kept, now).Text());
        if (args.Contains("--keep"))
        {
            DataDrift.Write(keptPath, now.Over(kept));
            Console.WriteLine($"Kept: {keptPath}");
        }
    }
}
