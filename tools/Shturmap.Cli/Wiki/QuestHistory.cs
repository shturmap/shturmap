using Microsoft.Data.Sqlite;

namespace Shturmap.Cli.Wiki;

/// <summary>
/// The player's quest history as the game's log gave it (shturmap.db's observations, source Log), read only, to
/// test claims of the kind "A needs B completed" against the order things happened in. It keeps the time of each
/// observation (the log line's), so it can say that A was started before B was completed; it can't say anything about
/// a quest done before the logs it read, nor about quests the player never touched. What it says never carries a time.
/// </summary>
internal sealed class QuestHistory
{
    private readonly Dictionary<string, DateTime> _started = [];
    private readonly Dictionary<string, DateTime> _completed = [];
    private readonly HashSet<string> _seen = [];

    public QuestHistory(IEnumerable<(string QuestId, string State, DateTime At)> observations)
    {
        foreach (var (quest, state, at) in observations)
        {
            _seen.Add(quest);
            var first = state switch { "Active" => _started, "Completed" => _completed, _ => null };
            if (first is not null && (!first.TryGetValue(quest, out var had) || at < had))
                first[quest] = at;
        }
    }

    /// <summary>The number of quests the history has any observation of.</summary>
    public int Quests => _seen.Count;

    public int StartedCount => _started.Count;

    public int CompletedCount => _completed.Count;

    /// <summary>Reads the observations of one mode ("Pve") from the database, opened read only: nothing is written,
    /// nothing copied. Null where the file isn't there.</summary>
    public static QuestHistory? Open(string databasePath, string mode)
    {
        if (!File.Exists(databasePath))
            return null;
        var connection = new SqliteConnectionStringBuilder { DataSource = databasePath, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString();
        using var db = new SqliteConnection(connection);
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT quest_id, state, observed_at FROM observations WHERE mode = $mode AND source = 'Log'";
        cmd.Parameters.AddWithValue("$mode", mode);
        using var reader = cmd.ExecuteReader();
        var list = new List<(string, string, DateTime)>();
        while (reader.Read())
            list.Add((reader.GetString(0), reader.GetString(1),
                DateTime.Parse(reader.GetString(2), System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.RoundtripKind).ToUniversalTime()));
        return new QuestHistory(list);
    }

    /// <summary>Whether the history can judge "<paramref name="quest"/> needs <paramref name="prerequisite"/>": the
    /// quest was seen started and the prerequisite seen at all.</summary>
    public bool CanJudge(string quest, string prerequisite) => _started.ContainsKey(quest) && _seen.Contains(prerequisite);

    /// <summary>An "or" group is ruled out only when every alternative is ruled out. Unknown alternatives may
    /// predate the history. The note names the first alternative seen completed, without giving its time.</summary>
    public string? DisprovesAlternatives(string quest, IReadOnlyList<(string QuestId, string State)> alternatives,
        Func<string, string> name, out string? firstCompleted)
    {
        firstCompleted = null;
        if (!_started.TryGetValue(quest, out var started) || alternatives.Count == 0)
            return null;
        var first = alternatives.Where(p => _completed.ContainsKey(p.QuestId)).OrderBy(p => _completed[p.QuestId])
            .Select(p => p.QuestId).FirstOrDefault();
        if (first is not null)
            firstCompleted = $"history: first alternative seen completed: {name(first)} ({(_completed[first] <= started ? "by the time" : "after")} {name(quest)} started)";
        var reasons = alternatives.Select(p => Disproves(quest, p.QuestId, p.State, name)).ToList();
        return reasons.All(r => r is not null) ? string.Join("; ", reasons) : null;
    }

    /// <summary>
    /// Why the history rules out "<paramref name="quest"/> needs <paramref name="prerequisite"/> in
    /// <paramref name="state"/>" ("completed" or "started"), or null where it doesn't. Only a quest seen started can
    /// be judged. Completed: the prerequisite was completed after the quest was started, or started after it, or was
    /// seen before it but never completed (this one trusts that the logs read are complete). Started: the prerequisite
    /// was first seen, started, after the quest was started. A prerequisite with no observation at all says nothing: it
    /// may have been done before the history begins.
    /// </summary>
    public string? Disproves(string quest, string prerequisite, string state, Func<string, string> name)
    {
        if (!_started.TryGetValue(quest, out var started) || !_seen.Contains(prerequisite))
            return null;
        var (a, b) = (name(quest), name(prerequisite));
        var bStarted = _started.TryGetValue(prerequisite, out var s) ? s : (DateTime?)null;
        var bCompleted = _completed.TryGetValue(prerequisite, out var c) ? c : (DateTime?)null;
        if (state == "completed")
        {
            if (bCompleted > started)
                return $"history: {b} completed after {a} started";
            if (bCompleted is null && bStarted > started)
                return $"history: {b} started after {a} started";
            if (bCompleted is null && bStarted < started)
                return $"history: {a} started while {b} was active, and {b} never completed";
        }
        else if (state == "started" && bStarted > started && (bCompleted is null || bCompleted > started))
            return $"history: {b} started after {a} started";
        return null;
    }
}
