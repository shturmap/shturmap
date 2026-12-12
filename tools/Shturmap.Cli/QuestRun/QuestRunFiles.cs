namespace Shturmap.Cli.QuestRun;

internal sealed record QuestRunFile(string Key, string CacheName);

internal static class QuestRunFiles
{
    // GameDataLoader.LoadAsync(mode, "en"): seven files per mode and the shared map definitions.
    public static readonly IReadOnlyList<QuestRunFile> All = [
        .. new[] { "pve", "regular" }.SelectMany(mode =>
            new[] { "tasks", "tasks_en", "maps", "maps_en", "items_en", "traders", "traders_en" }
                .Select(name => new QuestRunFile($"{mode}/{name}", $"{mode}_{name}.json"))),
        new("maps", "tarkov-dev_maps.json"),
    ];
}
