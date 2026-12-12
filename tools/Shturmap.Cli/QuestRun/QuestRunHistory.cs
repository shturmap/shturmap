using System.Globalization;
using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Shturmap.Cli.QuestRun;

internal sealed record HistoryRow(string Database, long Id, string Mode, string Quest, string State, string At);
internal sealed record HistoryReading(IReadOnlyList<HistoryRow> Rows, string Hash, long HighestId);

internal static class QuestRunHistory
{
    // Like QuestHistory.Open: source Log only, opened read-only, with no migrations, copying or writes to the database.
    public static HistoryReading? Read(string name, string path)
    {
        if (!File.Exists(path))
            return null;
        using var db = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false,
        }.ToString());
        db.Open();
        using var cmd = db.CreateCommand();
        cmd.CommandText = "SELECT id, mode, quest_id, state, observed_at FROM observations WHERE source = 'Log' ORDER BY mode, quest_id, state, observed_at, id";
        using var reader = cmd.ExecuteReader();
        var rows = new List<HistoryRow>();
        while (reader.Read())
            rows.Add(new HistoryRow(name, reader.GetInt64(0), reader.GetString(1), reader.GetString(2), reader.GetString(3),
                DateTime.Parse(reader.GetString(4), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind).ToUniversalTime().ToString("O", CultureInfo.InvariantCulture)));
        // Ids are provenance, not values: replacement ids and observations from other sources cannot change this hash.
        var values = rows.Select(r => new { r.Mode, r.Quest, r.State, r.At });
        return new HistoryReading(rows, QuestRunReader.Hash(JsonSerializer.Serialize(values, QuestRunReader.Json)), rows.Select(r => r.Id).DefaultIfEmpty().Max());
    }
}
