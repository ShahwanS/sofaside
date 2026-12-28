using Alcove.Core.Hours;
using Microsoft.Data.Sqlite;

namespace Alcove.Infrastructure.Database;

public sealed class SessionLog(AlcoveDatabase database) : ISessionLog
{
    /// <summary>The helper reports at least every 30 seconds; after this long it must have stopped.</summary>
    private static readonly TimeSpan PlayingGoesStale = TimeSpan.FromSeconds(75);

    public void Save(IReadOnlyCollection<PlaySession> sessions) =>
        database.InTransaction(connection =>
        {
            foreach (var session in sessions)
            {
                connection.Run(
                    """
                    INSERT INTO sessions (id, game_id, started_at, ended_at, seconds)
                    VALUES ($id, $game, $started, $ended, $seconds)
                    ON CONFLICT (id) DO UPDATE SET ended_at = excluded.ended_at, seconds = excluded.seconds
                    """,
                    ("$id", session.Id),
                    ("$game", session.GameId),
                    ("$started", session.StartedAt.ToUnixTimeSeconds()),
                    ("$ended", session.EndedAt.ToUnixTimeSeconds()),
                    ("$seconds", (long)session.Played.TotalSeconds));
            }
        });

    public void ReportPlaying(IReadOnlyCollection<Guid> gameIds, DateTimeOffset now) =>
        database.InTransaction(connection =>
        {
            connection.Run("DELETE FROM playing");
            foreach (var id in gameIds)
            {
                connection.Run(
                    "INSERT INTO playing (game_id, seen_at) VALUES ($id, $now)",
                    ("$id", id),
                    ("$now", now.ToUnixTimeSeconds()));
            }
        });

    public IReadOnlySet<Guid> LoadPlaying(DateTimeOffset now)
    {
        using var connection = database.Open();
        return connection.Query(
            "SELECT game_id FROM playing WHERE seen_at >= $oldest",
            row => row.GetGuid(0),
            ("$oldest", (now - PlayingGoesStale).ToUnixTimeSeconds())).ToHashSet();
    }

    public IReadOnlyDictionary<Guid, CountedTime> LoadCountedTime()
    {
        using var connection = database.Open();
        return connection.Query(
            "SELECT game_id, SUM(seconds), MAX(ended_at) FROM sessions GROUP BY game_id",
            row => (
                Id: row.GetGuid(0),
                Time: new CountedTime(TimeSpan.FromSeconds(row.GetInt64(1)), Moment(row.GetInt64(2)))))
            .ToDictionary(row => row.Id, row => row.Time);
    }

    public IReadOnlyList<PlaySession> LoadSessions(Guid gameId, DateTimeOffset since)
    {
        using var connection = database.Open();
        return connection.Query(
            """
            SELECT id, game_id, started_at, ended_at, seconds FROM sessions
            WHERE game_id = $game AND started_at >= $since ORDER BY started_at
            """,
            Read,
            ("$game", gameId),
            ("$since", since.ToUnixTimeSeconds()));
    }

    public IReadOnlyList<PlaySession> LoadSessions(DateTimeOffset from, DateTimeOffset until)
    {
        using var connection = database.Open();
        return connection.Query(
            """
            SELECT id, game_id, started_at, ended_at, seconds FROM sessions
            WHERE started_at >= $from AND started_at < $until ORDER BY started_at
            """,
            Read,
            ("$from", from.ToUnixTimeSeconds()),
            ("$until", until.ToUnixTimeSeconds()));
    }

    private static PlaySession Read(SqliteDataReader row) => new(
        row.GetGuid(0),
        row.GetGuid(1),
        Moment(row.GetInt64(2)),
        Moment(row.GetInt64(3)),
        TimeSpan.FromSeconds(row.GetInt64(4)));

    private static DateTimeOffset Moment(long unixSeconds) => DateTimeOffset.FromUnixTimeSeconds(unixSeconds);
}
