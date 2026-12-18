#if DEVTOOLS
using System.Globalization;

namespace Shturmap.App.Dev.Review;

/// <summary>A checked quest's one status in the list (owner, 2026-11-20, option A of the list: a table tab): facts waiting
/// (open, or a new quest's or a quest without a wiki page's), all answered, an answer given against an older source, no
/// open fact at all, or a story chapter tarkov.dev holds back (listed, never in the queue).</summary>
internal enum QuestStatus { Open, NewQuest, MissingOnWiki, Changed, Answered, AllAgree, StoryChapter }

/// <summary>The list's columns, in the order they stand.</summary>
internal enum ListColumn { Status, Trader, Quest, Level, Open, Answered, Agree, Kinds, LastAnswered, Page, Rule, Result, ChangedInRun }

internal enum ReviewOpenReason { HistoryBoth, PagesContradict, MarkOnly, Changed }

/// <summary>One row of the list: a quest of the runs with its counts. <paramref name="Open"/> counts open facts without a
/// standing decision (skipped ones too), <paramref name="Answered"/> those decided (also against an older source),
/// <paramref name="Agree"/> the facts agreed or settled by rule.</summary>
internal sealed record ReviewListRow(string QuestId, string Name, string Trader, int? Level, QuestStatus Status, int Open, int Answered, int Agree,
    IReadOnlyList<FactProblem> Kinds, DateTimeOffset? LastAnswered, DateTimeOffset? Page)
{
    public string Rule { get; init; } = "";
    public string Result { get; init; } = "";
    public int? ChangedInRun { get; init; }
    public IReadOnlyDictionary<ReviewOpenReason, int> Reasons { get; init; } = new Dictionary<ReviewOpenReason, int>();

    /// <summary>Whether Enter has a card to open: a quest with an open fact.</summary>
    public bool HasCard => Open + Answered > 0;
}

/// <summary>
/// The list of checked quests, pure: one row per quest of the runs (every quest, not only those with open facts), read
/// from the session's claims and the answers that stand; sorted by one column, filtered by status, trader and kind, and
/// searched by the quest's name. Nothing here changes what is stored.
/// </summary>
internal static class ReviewList
{
    public static IReadOnlyList<ReviewListRow> Rows(ReviewSession s, Func<string, int?>? level = null)
    {
        var rows = new List<ReviewListRow>();
        foreach (var g in s.Claims.GroupBy(c => c.QuestId))
        {
            var first = g.First();
            var open = g.Where(s.Reviewable).ToList();
            var states = open.Select(s.StateOf).ToList();
            var waiting = states.Count(x => x is FactState.Unanswered or FactState.Skipped);
            var answered = states.Count(x => x is FactState.Decided or FactState.Changed);
            var status = g.Any(ReviewFocus.IsStoryChapter) ? QuestStatus.StoryChapter
                : states.Contains(FactState.Changed) ? QuestStatus.Changed
                : waiting > 0 ? ReviewFocus.IsNewQuest(g.Key) ? QuestStatus.NewQuest : open.Any(ReviewFocus.IsWikiGap) ? QuestStatus.MissingOnWiki : QuestStatus.Open
                : answered > 0 ? QuestStatus.Answered
                : QuestStatus.AllAgree;
            var last = s.Standing.Values.Where(a => a.QuestId == g.Key && (a.Decides || a.Place is not null)).Select(a => (DateTimeOffset?)a.AnsweredAt).Max();
            rows.Add(new ReviewListRow(g.Key, first.QuestName, first.Trader, level?.Invoke(g.Key) ?? LevelOf(g), status, waiting, answered, g.Count() - open.Count,
                open.Select(ReviewFocus.KindOf).Distinct().Order().ToList(), last,
                DateTimeOffset.TryParse(first.WikiRevTimestamp, CultureInfo.InvariantCulture, DateTimeStyles.None, out var page) ? page : null)
            {
                Rule = string.Join(" · ", g.Select(c => c.Rule.Length > 0 ? c.Rule : c.SettledBy).Distinct().Order(StringComparer.Ordinal)),
                Result = string.Join(" · ", g.Where(c => c.Result.Length > 0).Select(c => $"{c.FactKind}: {c.Result}").Distinct()),
                ChangedInRun = g.Max(c => c.ChangedInRun),
                Reasons = open.SelectMany(s.ReasonsOf).GroupBy(r => r).ToDictionary(r => r.Key, r => r.Count()),
            });
        }
        return Sort(rows, ListColumn.Trader, false);
    }

    // The quest's level from its "min level" claim: tarkov.dev's, else the wiki's.
    private static int? LevelOf(IEnumerable<ReviewClaim> claims) =>
        claims.Where(c => c.FactKind == "min level").Select(c => int.TryParse(c.TarkovDevValue, out var td) ? td : int.TryParse(c.WikiValue, out var w) ? w : (int?)null)
            .FirstOrDefault(l => l is not null);

    public static string Words(QuestStatus s) => s switch
    {
        QuestStatus.Open => "Open",
        QuestStatus.NewQuest => "New quest",
        QuestStatus.MissingOnWiki => "Missing on the wiki",
        QuestStatus.Changed => "Changed since your answer",
        QuestStatus.Answered => "Answered",
        QuestStatus.AllAgree => "All agree",
        _ => "Story chapter",
    };

    public static string Words(ReviewOpenReason reason) => reason switch
    {
        ReviewOpenReason.HistoryBoth => "History rules out both",
        ReviewOpenReason.PagesContradict => "Pages contradict each other",
        ReviewOpenReason.MarkOnly => "Sources differ and marked only",
        _ => "Changed since your answer",
    };

    /// <summary>The rows by one column, the quest's name breaking ties (the trader column: the wiki-check's order of traders).</summary>
    public static IReadOnlyList<ReviewListRow> Sort(IEnumerable<ReviewListRow> rows, ListColumn column, bool descending)
    {
        var name = StringComparer.OrdinalIgnoreCase;
        IOrderedEnumerable<ReviewListRow> By<T>(Func<ReviewListRow, T> key, IComparer<T>? comparer = null) =>
            descending ? rows.OrderByDescending(key, comparer) : rows.OrderBy(key, comparer);
        var sorted = column switch
        {
            ListColumn.Status => By(r => r.Status),
            // A row without a trader (a story chapter) after every trader.
            ListColumn.Trader => By(r => (r.Trader.Length == 0 ? int.MaxValue : ReviewSession.TraderOrder(r.Trader), r.Trader)),
            ListColumn.Level => By(r => r.Level ?? -1),
            ListColumn.Open => By(r => r.Open),
            ListColumn.Answered => By(r => r.Answered),
            ListColumn.Agree => By(r => r.Agree),
            ListColumn.Kinds => By(r => r.Kinds.Count == 0 ? 99 : (int)r.Kinds[0]),
            ListColumn.LastAnswered => By(r => r.LastAnswered ?? DateTimeOffset.MinValue),
            ListColumn.Page => By(r => r.Page ?? DateTimeOffset.MinValue),
            ListColumn.Rule => By(r => r.Rule, name),
            ListColumn.Result => By(r => r.Result, name),
            ListColumn.ChangedInRun => By(r => r.ChangedInRun ?? -1),
            _ => By(r => r.Name, name),
        };
        return sorted.ThenBy(r => r.Name, name).ToList();
    }

    /// <summary>The rows the filters keep (null: any) whose quest's name holds the search, case ignored.</summary>
    public static IReadOnlyList<ReviewListRow> Filter(IEnumerable<ReviewListRow> rows, QuestStatus? status, string? trader, FactProblem? kind, string search,
        ReviewOpenReason? reason = null) =>
        rows.Where(r => (status is null || r.Status == status) && (trader is null || r.Trader == trader) && (kind is null || r.Kinds.Contains(kind.Value))
                        && (reason is null || r.Reasons.ContainsKey(reason.Value))
                        && (search.Length == 0 || r.Name.Contains(search, StringComparison.OrdinalIgnoreCase))).ToList();

    /// <summary>The line above the list: the rows, then each status with its count, in the statuses' order.</summary>
    public static string Summary(IReadOnlyList<ReviewListRow> rows) =>
        string.Join(" · ", new[] { rows.Count == 1 ? "1 quest" : $"{rows.Count} quests" }.Concat(rows.GroupBy(r => r.Status).OrderBy(g => g.Key)
            .Select(g => $"{g.Count()} {Words(g.Key).ToLowerInvariant()}")));
}
#endif
