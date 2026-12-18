using Shturmap.Cli.Wiki;

namespace Shturmap.Cli.QuestRun;

internal sealed record SourceItem(string Source, string Key, string Revision, string Hash, string Path, DateTimeOffset FetchedAt, int Run)
{
    public string? Title { get; init; }
    public string? Parent { get; init; }
    public DateTimeOffset? RevisedAt { get; init; }
    public string? Previous { get; init; }
    public string? ETag { get; init; }
    public string? WikiTitle { get; init; }
    public string? DataPath { get; init; }
    public int? Count { get; init; }
}

internal sealed record WikiCategory(string Title, IReadOnlyList<WikiMember> Members);
internal sealed record WikiIndex(IReadOnlyList<WikiCategory> Categories, IReadOnlyList<WikiRevision> Revisions);
internal sealed record ZoneReading(string? ManifestPath, string Note);

internal sealed class QuestRunManifest
{
    public int Run { get; init; }
    public DateTimeOffset StartedAt { get; init; }
    public double DurationSeconds { get; set; }
    public bool Offline { get; init; }
    public int ReaderVersion { get; init; } = 1;
    public int ParserVersion { get; init; } = QuestRunFacts.ParserVersion;
    public int RulesVersion { get; init; } = QuestRunRules.RulesVersion;
    public string CliVersion { get; init; } = typeof(QuestRunManifest).Assembly.GetName().Version?.ToString() ?? "0";
    public string? GameVersion { get; set; }
    public string? UnityVersion { get; set; }
    public int Requests { get; set; }
    public int DataRequests { get; set; }
    public int WikiRequests { get; set; }
    public int WikiIndexRequests { get; set; }
    public int WikiPageRequests { get; set; }
    public int SptRequests { get; set; }
    public int WikiMapRequests { get; set; }
    public int WikiCreditRequests { get; set; }
    public List<WikiMapRow>? WikiMaps { get; set; }
    public int Changed { get; set; }
    public int JudgementsAsked { get; set; }
    public int JudgementsReplayed { get; set; }
    public List<SourceItem> Items { get; init; } = [];
    public Dictionary<string, int> Counts { get; init; } = [];
    public List<string> Notes { get; init; } = [];
    public bool Finished { get; set; }
    public CorrectionsSummary? Corrections { get; set; }
    public string? FactsPath { get; set; }
    public string? PreviousFactsPath { get; set; }
    public string? PreviousManifestPath { get; set; }
    public int FactsExtracted { get; set; }
    public int FactsCarried { get; set; }
    public int FactsChanged { get; set; }
    public Dictionary<string, Dictionary<string, int>> FactCounts { get; set; } = [];
    public Dictionary<string, FactTrack> TrackRecord { get; set; } = [];
    public Dictionary<string, FactTrack> TrackRecordTotal { get; set; } = [];
    public SyncSummary? Sync { get; set; }
    public WikiIndex? WikiIndex { get; set; }
}
