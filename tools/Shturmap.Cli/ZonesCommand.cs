using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Shturmap.Cli.Wiki;
using Shturmap.Cli.Zones;
using Shturmap.Game.Install;

namespace Shturmap.Cli;

/// <summary>
/// <c>shturmap-cli zones [--verify] [--install &lt;folder&gt;]</c>: a developer's reading of the quest zones in the installed
/// game's scene files (owner, 2026-12-11; docs/DESIGN.md §2), compared with tarkov.dev's from the shared cache. Only
/// while the game is closed, only globalgamemanagers, the map preset bundles, the levels they name and ConsistencyInfo
/// (the install's version), each opened read-only and shared; nothing is written under the install. Writes zones.jsonl,
/// diff.jsonl, manifest.json and summary.txt to the data folder's zones folder, the previous run's moved to
/// zones\runs\&lt;its time&gt;. A run whose files all kept their size and last write (and, with --verify, their SHA-256)
/// reuses the previous zones without opening a scene.
/// </summary>
internal static partial class ZonesCommand
{
    private const string DataFolder = "EscapeFromTarkov_Data";
    private static readonly string MapsFolder = Path.Combine(DataFolder, "StreamingAssets", "Windows", "maps");
    private static readonly string[] Outputs = ["zones.jsonl", "diff.jsonl", "manifest.json", "summary.txt"];
    private static readonly string[] Modes = ["pve", "regular"];
    private static readonly JsonSerializerOptions Json = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    [GeneratedRegex("\"Version\"\\s*:\\s*\"(?<v>[^\"]+)\"", RegexOptions.CultureInvariant)]
    private static partial Regex VersionField();

    public static void Run(IReadOnlyList<string> args)
    {
        string? Arg(string name) => args.SkipWhile(a => a != name).Skip(1).FirstOrDefault();
        var verify = args.Contains("--verify");
        if (args.Contains("--help"))
        {
            Console.WriteLine("Usage: zones [--verify] [--install <game folder>] [--data <folder>]");
            return;
        }

        // By name only: no process is opened or asked anything.
        if (GameRunning())
        {
            Console.WriteLine("Escape from Tarkov is running. Close it first: the zones command reads the game's files only while it is closed.");
            Environment.ExitCode = 1;
            return;
        }

        var install = new InstallLocator(new WindowsGameEnvironment()).Locate(Arg("--install")).Install;
        if (install is null || !Directory.Exists(Path.Combine(install.Root, MapsFolder)))
        {
            Console.WriteLine("No game install with map preset bundles found (give one with --install <folder>).");
            Environment.ExitCode = 1;
            return;
        }
        var root = install.Root;
        var paths = Shturmap.Session.AppPaths.Default;
        var outFolder = Path.Combine(paths.Root, "zones");
        if (Inside(outFolder, root) || WikiCheckPlan.InsideRepository(outFolder))
        {
            Console.WriteLine("The data folder lies inside the game's install or the repository; give another with --data.");
            Environment.ExitCode = 1;
            return;
        }
        Directory.CreateDirectory(outFolder);

        var total = Stopwatch.StartNew();
        var manifestFile = Path.Combine(outFolder, "manifest.json");
        var previous = File.Exists(manifestFile) ? JsonNode.Parse(File.ReadAllText(manifestFile)) : null;
        var previousZones = File.Exists(Path.Combine(outFolder, "zones.jsonl"))
            ? File.ReadLines(Path.Combine(outFolder, "zones.jsonl")).Where(l => l.Length > 0).Select(l => ZoneJson.Read(JsonNode.Parse(l)!)).ToList()
            : null;
        var bundles = Directory.EnumerateFiles(Path.Combine(root, MapsFolder), "*.bundle").Select(f => Path.GetRelativePath(root, f)).Order(StringComparer.Ordinal).ToList();
        var (reuse, why) = previousZones is null
            ? (false, "no previous zones.jsonl")
            : ZoneCache.GameFiles(previous, bundles, rel => Stat(root, rel), verify ? rel => Hash(root, rel) : null);
        Console.WriteLine(reuse ? $"Game files: reused the previous run's zones ({why})." : $"Game files: reading ({why}).");

        IReadOnlyList<ZoneVolume> zones;
        List<FileStamp> files;
        string gameVersion, unityVersion;
        var counts = new LevelCounts(0, 0, 0, 0);
        var levelCount = 0;
        if (reuse)
        {
            zones = previousZones!;
            files = previous!["files"]!.AsArray().Select(f => FileStamp.FromJson(f!)).ToList();
            gameVersion = previous["gameVersion"]?.GetValue<string>() ?? "";
            unityVersion = previous["unityVersion"]?.GetValue<string>() ?? "";
        }
        else
        {
            var read = Stopwatch.StartNew();
            (zones, files, gameVersion, unityVersion, counts, levelCount) = ReadInstall(root, bundles);
            Console.WriteLine($"Read {files.Count} files ({files.Sum(f => f.Size) / 1e9:0.00} GB, each hashed) in {read.Elapsed.TotalSeconds:0.0} s: "
                              + $"{levelCount} levels of {bundles.Count} map bundles, {zones.Count} zone volumes.");
        }

        // tarkov.dev's data as the app last downloaded it, from the shared cache; nothing is downloaded here.
        var tarkovDev = new List<(string Mode, FileStamp File, JsonNode Meta)>();
        var modes = new List<(string Mode, IReadOnlyList<TdMap> Maps, IReadOnlyList<TdZone> Zones)>();
        foreach (var mode in Modes)
        {
            var tasksFile = Path.Combine(paths.DataCache, $"{mode}_tasks.json");
            var mapsFile = Path.Combine(paths.DataCache, $"{mode}_maps.json");
            if (!File.Exists(tasksFile) || !File.Exists(mapsFile))
            {
                Console.WriteLine($"tarkov.dev {mode}: not in the cache ({paths.DataCache}); run `shturmap-cli data {mode}` for it.");
                continue;
            }
            var maps = ZoneCompare.Maps(JsonNode.Parse(File.ReadAllBytes(mapsFile))!);
            var tdZones = ZoneCompare.Zones(JsonNode.Parse(File.ReadAllBytes(tasksFile))!);
            modes.Add((mode, maps, tdZones));
            foreach (var f in new[] { mapsFile, tasksFile })
                tarkovDev.Add((mode, CacheStamp(f), CacheMeta(f)));
        }

        if (reuse && ZoneCache.SameTarkovDev(previous, [.. tarkovDev.Select(t => (t.Mode, t.File))]))
        {
            Console.WriteLine($"tarkov.dev's cache files are the ones compared last time: nothing to do, nothing written ({total.Elapsed.TotalSeconds:0.0} s).");
            return;
        }

        var byBundle = modes.SelectMany(m => m.Maps).Where(m => m.Bundle is not null).GroupBy(m => m.Bundle!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        string MapOf(string bundle) => byBundle.TryGetValue(bundle, out var m) ? m.Name : bundle;

        var diff = new List<ZoneDiff>();
        var comparisons = new List<(string Mode, IReadOnlyList<MapComparison> Maps)>();
        foreach (var (mode, maps, tdZones) in modes)
        {
            var (lines, stats) = ZoneCompare.AgainstTarkovDev(mode, zones, maps, tdZones);
            diff.AddRange(lines);
            comparisons.Add((mode, stats));
        }
        IReadOnlyList<ZoneDiff>? sincePrevious = null;
        if (!reuse && previousZones is not null)
            sincePrevious = ZoneCompare.AgainstPrevious(previousZones, zones, MapOf);
        var keptLines = reuse && File.Exists(Path.Combine(outFolder, "diff.jsonl"))
            ? File.ReadLines(Path.Combine(outFolder, "diff.jsonl")).Where(l => l.Contains("\"against\":\"previous run\"", StringComparison.Ordinal)).ToList()
            : [];

        // The previous run's outputs stay, under its own time.
        if (previous is not null)
        {
            var stamp = previous["comparedAt"]?.GetValue<string>() is { } at
                ? DateTimeOffset.Parse(at, CultureInfo.InvariantCulture).ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture)
                : "earlier";
            var archive = Path.Combine(outFolder, "runs", stamp);
            Directory.CreateDirectory(archive);
            foreach (var name in Outputs.Where(n => File.Exists(Path.Combine(outFolder, n))))
                File.Move(Path.Combine(outFolder, name), Path.Combine(archive, name), true);
            Console.WriteLine($"The previous run's outputs: {Path.Combine("zones", "runs", stamp)}");
        }

        var now = DateTimeOffset.Now;
        var extractedAt = reuse ? previous!["extractedAt"]?.GetValue<string>() : now.ToString("O");
        WriteLines(Path.Combine(outFolder, "zones.jsonl"), zones.Select(z => ZoneJson.Line(z, byBundle.GetValueOrDefault(z.Bundle)).ToJsonString(Json)));
        WriteLines(Path.Combine(outFolder, "diff.jsonl"),
            diff.Concat(sincePrevious ?? []).Select(d => ZoneJson.Line(d).ToJsonString(Json)).Concat(keptLines));

        var manifest = new JsonObject
        {
            ["reader"] = ZoneCache.ReaderVersion,
            ["extractedAt"] = extractedAt,
            ["comparedAt"] = now.ToString("O"),
            ["reused"] = reuse,
            ["install"] = install.Kind.ToString(),
            ["gameVersion"] = gameVersion,
            ["gameVersionFrom"] = "ConsistencyInfo",
            ["unityVersion"] = unityVersion,
            ["families"] = new JsonArray([.. SceneZones.Families.Select(f => (JsonNode)f)]),
            ["bundles"] = new JsonArray([.. bundles.Select(b => (JsonNode)b)]),
            ["files"] = new JsonArray([.. files.Select(f => (JsonNode)f.ToJson())]),
            ["tarkovDev"] = new JsonArray([.. tarkovDev.Select(t =>
            {
                var o = t.File.ToJson();
                o["mode"] = t.Mode;
                o["fetchedAt"] = t.Meta["FetchedAt"]?.DeepClone();
                o["lastModified"] = t.Meta["LastModified"]?.DeepClone();
                o["etag"] = t.Meta["ETag"]?.DeepClone();
                return (JsonNode)o;
            })]),
        };
        File.WriteAllText(manifestFile, manifest.ToJsonString(new JsonSerializerOptions(Json) { WriteIndented = true }), new UTF8Encoding(false));

        var summary = Summary(zones, comparisons, sincePrevious, reuse, why, gameVersion, unityVersion, files, tarkovDev.Select(t => (t.Mode, t.File, t.Meta)).ToList(),
            counts, MapOf);
        File.WriteAllText(Path.Combine(outFolder, "summary.txt"), summary, new UTF8Encoding(false));
        Console.Write(summary);
        Console.WriteLine($"Written to {outFolder} in {total.Elapsed.TotalSeconds:0.0} s.");
    }

    private static bool GameRunning()
    {
        foreach (var name in new[] { "EscapeFromTarkov", "EscapeFromTarkov_BE" })
        {
            var found = Process.GetProcessesByName(name);
            foreach (var p in found)
                p.Dispose();
            if (found.Length > 0)
                return true;
        }
        return false;
    }

    private static (IReadOnlyList<ZoneVolume>, List<FileStamp>, string, string, LevelCounts, int) ReadInstall(string root, IReadOnlyList<string> bundles)
    {
        var files = new List<FileStamp>();

        // The install's version, from the launcher's consistency list (its first field).
        var versionFile = Path.Combine(root, "ConsistencyInfo");
        var gameVersion = "";
        if (File.Exists(versionFile))
        {
            using var f = new FileBytes(versionFile);
            var head = new byte[(int)Math.Min(4096, f.Length)];
            f.Read(0, head);
            gameVersion = VersionField().Match(Encoding.UTF8.GetString(head)) is { Success: true } m ? m.Groups["v"].Value : "";
            files.Add(Stamped(root, "ConsistencyInfo", f));
        }

        var ggmPath = Path.Combine(DataFolder, "globalgamemanagers");
        IReadOnlyList<string> scenes;
        string unityVersion;
        using (var ggm = new FileBytes(Path.Combine(root, ggmPath)))
        {
            var file = SerializedFile.Read(ggm);
            scenes = SceneZones.SceneList(file);
            unityVersion = file.UnityVersion;
            files.Add(Stamped(root, ggmPath, ggm));
        }
        var sceneIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var i = 0; i < scenes.Count; i++)
            sceneIndex.TryAdd(scenes[i], i);

        var levelsOf = new Dictionary<string, IReadOnlyList<int>>(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in bundles)
        {
            using var f = new FileBytes(Path.Combine(root, rel));
            var bytes = new byte[f.Length];
            f.Read(0, bytes);
            var named = SceneZones.PresetScenes(bytes);
            levelsOf[Path.GetFileName(rel)] = named.Where(sceneIndex.ContainsKey).Select(s => sceneIndex[s]).Distinct().Order().ToList();
            files.Add(Stamped(root, rel, f));
        }

        var levels = levelsOf.Values.SelectMany(l => l).Distinct().Order().ToList();
        var found = new Dictionary<int, (IReadOnlyList<ZoneVolume> Zones, LevelCounts Counts, FileStamp Stamp)>();
        Parallel.ForEach(levels, new ParallelOptions { MaxDegreeOfParallelism = 4 }, level =>
        {
            var rel = Path.Combine(DataFolder, $"level{level}");
            using var f = new FileBytes(Path.Combine(root, rel));
            var before = Stat(root, rel)!;
            var (zones, counts) = SceneZones.ReadLevel(SerializedFile.Read(f), level, scenes[level]);
            var stamp = Stamped(root, rel, f);
            if (!stamp.SameSizeAndTime(before))
                throw new IOException($"{rel} changed while it was read; run again with the game and its launcher closed");
            lock (found)
                found[level] = (zones, counts, stamp);
        });
        files.AddRange(levels.Select(l => found[l].Stamp));

        var zonesOut = new List<ZoneVolume>();
        foreach (var (bundle, bundleLevels) in levelsOf.OrderBy(kv => kv.Key, StringComparer.Ordinal))
            foreach (var level in bundleLevels)
                zonesOut.AddRange(found[level].Zones.Select(z => z with { Bundle = bundle }));
        var counts = found.Values.Select(v => v.Counts).Aggregate(new LevelCounts(0, 0, 0, 0), (a, b) =>
            new LevelCounts(a.ZoneComponents + b.ZoneComponents, a.BlankIds + b.BlankIds, a.Unreadable + b.Unreadable, a.WithoutCollider + b.WithoutCollider));
        return (zonesOut, files, gameVersion, unityVersion, counts, levels.Count);
    }

    private static FileStamp? Stat(string root, string rel)
    {
        var info = new FileInfo(Path.Combine(root, rel));
        return info.Exists ? new FileStamp(rel, info.Length, info.LastWriteTimeUtc, null) : null;
    }

    private static FileStamp Stamped(string root, string rel, FileBytes f) => Stat(root, rel)! with { Sha256 = f.Sha256() };

    private static string Hash(string root, string rel)
    {
        using var f = new FileBytes(Path.Combine(root, rel));
        return f.Sha256();
    }

    private static FileStamp CacheStamp(string path)
    {
        var info = new FileInfo(path);
        return new FileStamp(info.Name, info.Length, info.LastWriteTimeUtc, Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))));
    }

    private static JsonNode CacheMeta(string path) =>
        File.Exists(path + ".meta.json") ? JsonNode.Parse(File.ReadAllText(path + ".meta.json")) ?? new JsonObject() : new JsonObject();

    private static bool Inside(string folder, string root)
    {
        var f = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
        var r = Path.GetFullPath(root).TrimEnd('\\') + "\\";
        return f.StartsWith(r, StringComparison.OrdinalIgnoreCase);
    }

    private static void WriteLines(string path, IEnumerable<string> lines)
    {
        using var w = new StreamWriter(path, false, new UTF8Encoding(false)) { NewLine = "\n" };
        foreach (var l in lines)
            w.WriteLine(l);
    }

    private static string Summary(IReadOnlyList<ZoneVolume> zones, List<(string Mode, IReadOnlyList<MapComparison> Maps)> comparisons, IReadOnlyList<ZoneDiff>? sincePrevious,
        bool reused, string why, string gameVersion, string unityVersion, List<FileStamp> files, List<(string Mode, FileStamp File, JsonNode Meta)> tarkovDev,
        LevelCounts counts, Func<string, string> mapOf)
    {
        var s = new StringBuilder();
        var inv = CultureInfo.InvariantCulture;
        s.AppendLine(inv, $"Quest zones in the game's scene files, game {gameVersion} (Unity {unityVersion})");
        s.AppendLine(inv, $"game files: {(reused ? "reused" : "read")}, {why}; {files.Count} files, {files.Sum(f => f.Size) / 1e9:0.00} GB");
        if (!reused)
            s.AppendLine(inv, $"zone components: {counts.ZoneComponents} with an id, {counts.BlankIds} blank (left out), {counts.Unreadable} unreadable, "
                              + $"{counts.WithoutCollider} GameObjects without Transform or BoxCollider (left out)");
        foreach (var (mode, file, meta) in tarkovDev)
            s.AppendLine(inv, $"tarkov.dev {mode}: {file.Path}, fetched {meta["FetchedAt"]?.GetValue<string>() ?? "?"}, sha256 {file.Sha256}");
        s.AppendLine();

        s.AppendLine("map (bundle)                                         objects  volumes  ids  families 530/4563/7856/8161");
        foreach (var g in zones.GroupBy(z => z.Bundle).OrderBy(g => mapOf(g.Key), StringComparer.Ordinal))
        {
            var volumes = g.DistinctBy(z => (z.Level, z.GameObjectPathId, z.Id)).ToList();
            var fam = SceneZones.Families.Select(f => volumes.Count(v => v.Families.Contains(f)));
            s.AppendLine(inv, $"{(mapOf(g.Key) == g.Key ? g.Key : $"{mapOf(g.Key)} ({g.Key})"),-53}{g.Select(z => (z.Level, z.GameObjectPathId)).Distinct().Count(),7}{volumes.Count,9}"
                              + $"{volumes.Select(v => v.Id).Distinct().Count(),5}  {string.Join('/', fam)}");
        }

        foreach (var (mode, maps) in comparisons)
        {
            s.AppendLine();
            s.AppendLine(inv, $"against tarkov.dev {mode} (same place: center, footprint and top/bottom within {ZoneCompare.Tolerance} m)");
            s.AppendLine("map                    pairs found  compared  same  centers<=1cm  max center m  footprints differ (max m)  top/bottom differ  game-only ids");
            foreach (var m in maps.Where(m => m.Pairs > 0 || m.Compared > 0 || m.GameOnlyIds > 0))
            {
                s.AppendLine(inv, $"{m.Map,-22}{m.Pairs,6}{m.PairsFound,6}{m.Compared,10}{m.Same,6}{m.CentersWithin,14}{m.MaxCenter,14:0.0000}"
                                  + $"{m.FootprintsDiffer,10} ({m.MaxFootprint:0.0000}){"",8}{m.HeightsDiffer,10}{m.GameOnlyIds,16}");
                if (m.TarkovDevOnlyIds.Count > 0)
                    s.AppendLine(inv, $"    only in tarkov.dev: {string.Join(", ", m.TarkovDevOnlyIds.Select(id => $"\"{id}\""))}");
            }
            s.AppendLine(inv, $"{"all",-22}{maps.Sum(m => m.Pairs),6}{maps.Sum(m => m.PairsFound),6}{maps.Sum(m => m.Compared),10}{maps.Sum(m => m.Same),6}"
                              + $"{maps.Sum(m => m.CentersWithin),14}{maps.Select(m => m.MaxCenter).DefaultIfEmpty().Max(),14:0.0000}"
                              + $"{maps.Sum(m => m.FootprintsDiffer),10} ({maps.Select(m => m.MaxFootprint).DefaultIfEmpty().Max():0.0000}){"",8}"
                              + $"{maps.Sum(m => m.HeightsDiffer),10}{maps.Sum(m => m.GameOnlyIds),16}");
        }

        s.AppendLine();
        if (sincePrevious is null)
            s.AppendLine(reused ? "against the previous run: the game files are unchanged (the lines in diff.jsonl are the last reading's)" : "against the previous run: none");
        else
            s.AppendLine(inv, $"against the previous run: {sincePrevious.Count(d => d.Kind == "new")} new, {sincePrevious.Count(d => d.Kind == "moved")} moved, "
                              + $"{sincePrevious.Count(d => d.Kind == "gone")} gone");
        return s.ToString();
    }
}
