using System.Text.Json.Nodes;

namespace Shturmap.Cli.Zones;

/// <summary>A file the zones command read: its path relative to the install (or the cache), size, last write and SHA-256.</summary>
internal sealed record FileStamp(string Path, long Size, DateTime LastWriteUtc, string? Sha256)
{
    public JsonObject ToJson() => new()
    {
        ["path"] = Path, ["size"] = Size, ["lastWrite"] = LastWriteUtc.ToString("O"), ["sha256"] = Sha256,
    };

    public static FileStamp FromJson(JsonNode n) => new(
        n["path"]!.GetValue<string>(), n["size"]!.GetValue<long>(),
        DateTime.Parse(n["lastWrite"]!.GetValue<string>(), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind),
        n["sha256"]?.GetValue<string>());

    public bool SameSizeAndTime(FileStamp other) => Size == other.Size && LastWriteUtc == other.LastWriteUtc;
}

/// <summary>
/// Whether a run can reuse the previous one (manifest.json): the game's files by size and last write (and, with --verify,
/// their SHA-256), tarkov.dev's cache files by their SHA-256.
/// </summary>
internal static class ZoneCache
{
    /// <summary>Raised when the reader's output changes, so older runs' zones are read again.</summary>
    public const int ReaderVersion = 1;

    /// <summary>
    /// Reuse the previous run's zones when it was made by this reader, the install has the same map bundles, and every
    /// file it read has the same size and last write (and the same hash when <paramref name="hashOf"/> is given).
    /// </summary>
    /// <param name="bundlesNow">The map bundles in the install now, as paths relative to it.</param>
    /// <param name="statOf">A file's size and last write now (no hash), or null if it is gone.</param>
    /// <param name="hashOf">For --verify: a file's SHA-256 now.</param>
    public static (bool Reuse, string Why) GameFiles(JsonNode? manifest, IReadOnlyCollection<string> bundlesNow, Func<string, FileStamp?> statOf,
        Func<string, string>? hashOf = null)
    {
        if (manifest is null)
            return (false, "no previous run");
        if (manifest["reader"]?.GetValue<int>() != ReaderVersion)
            return (false, "the previous run was made by another version of the reader");
        var files = manifest["files"]?.AsArray().Select(f => FileStamp.FromJson(f!)).ToList() ?? [];
        var bundlesBefore = (manifest["bundles"]?.AsArray().Select(b => b!.GetValue<string>()) ?? []).ToHashSet(StringComparer.OrdinalIgnoreCase);
        if (!bundlesBefore.SetEquals(bundlesNow))
            return (false, $"the map bundles changed ({bundlesNow.Count} now, {bundlesBefore.Count} before)");
        foreach (var before in files)
        {
            if (statOf(before.Path) is not { } now)
                return (false, $"{before.Path} is gone");
            if (!now.SameSizeAndTime(before))
                return (false, $"{before.Path} changed (size or last write)");
        }
        if (hashOf is not null)
        {
            foreach (var before in files)
            {
                if (!string.Equals(hashOf(before.Path), before.Sha256, StringComparison.OrdinalIgnoreCase))
                    return (false, $"{before.Path}'s content changed (SHA-256) though its size and last write did not");
            }
        }
        return (true, hashOf is null ? $"{files.Count} files unchanged by size and last write" : $"{files.Count} files unchanged by size, last write and SHA-256");
    }

    /// <summary>Whether tarkov.dev's cache files compared against are the ones the previous run compared against.</summary>
    public static bool SameTarkovDev(JsonNode? manifest, IReadOnlyList<(string Mode, FileStamp File)> now)
    {
        var before = manifest?["tarkovDev"]?.AsArray().Select(t => (t!["mode"]!.GetValue<string>(), t["path"]!.GetValue<string>(), t["sha256"]?.GetValue<string>()))
            .OrderBy(t => t.Item1).ThenBy(t => t.Item2).ToList() ?? [];
        var current = now.Select(t => (t.Mode, t.File.Path, t.File.Sha256)).OrderBy(t => t.Mode).ThenBy(t => t.Path).ToList();
        return before.SequenceEqual(current);
    }
}
