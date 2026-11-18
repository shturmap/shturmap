namespace Shturmap.Cli.Wiki;

/// <summary>Where a wiki-check writes and which traders it runs: the arguments' rules, apart from the run itself.</summary>
internal static class WikiCheckPlan
{
    /// <summary>The folder under the data folder that holds every trader's run (and the review window's answers.jsonl).</summary>
    public const string RunsFolder = "wiki-check";

    /// <summary>The traders with quests, in the order the review window shows them.</summary>
    public static readonly IReadOnlyList<string> AllTraders =
        ["Prapor", "Therapist", "Skier", "Peacekeeper", "Mechanic", "Ragman", "Jaeger", "Fence", "Lightkeeper", "Ref", "BTR Driver"];

    /// <summary>A trader's folder name: lower case, spaces as dashes ("BTR Driver" → "btr-driver").</summary>
    public static string FolderOf(string trader) => string.Join('-', trader.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The out folder: the one given (variables expanded), else &lt;data folder&gt;\wiki-check\&lt;trader&gt;;
    /// with several traders, the given one holds a folder per trader too.</summary>
    public static string OutFolder(string? given, string dataRoot, string trader, bool several) =>
        given is null ? Path.Combine(dataRoot, RunsFolder, FolderOf(trader))
        : several ? Path.Combine(Path.GetFullPath(Environment.ExpandEnvironmentVariables(given)), FolderOf(trader))
        : Path.GetFullPath(Environment.ExpandEnvironmentVariables(given));

    /// <summary>The traders "--trader" names: every one for "all", else the one named.</summary>
    public static IReadOnlyList<string> Traders(string arg) =>
        arg.Equals("all", StringComparison.OrdinalIgnoreCase) ? AllTraders : [arg];

    /// <summary>Whether a folder lies inside a checkout of the repository (a folder above it holds Shturmap.slnx).</summary>
    public static bool InsideRepository(string folder)
    {
        for (var dir = new DirectoryInfo(folder); dir is not null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Shturmap.slnx")))
                return true;
        return false;
    }
}
