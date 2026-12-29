using System.Globalization;

namespace Sofaside.Infrastructure.Database;

/// <summary>The database's shape, as numbered steps. Released steps are never edited: add a new one instead.</summary>
internal static class Migrations
{
    private static readonly string[] Steps =
    [
        """
        CREATE TABLE games (
            id            TEXT PRIMARY KEY,
            store         TEXT NOT NULL,
            store_game_id TEXT NOT NULL,
            content       TEXT NOT NULL,
            UNIQUE (store, store_game_id)
        ) WITHOUT ROWID;

        CREATE TABLE hours (
            game_id             TEXT PRIMARY KEY REFERENCES games (id),
            baseline_seconds    INTEGER NOT NULL,
            counted_at_baseline INTEGER NOT NULL,
            reported_by_store   INTEGER NOT NULL
        ) WITHOUT ROWID;

        CREATE TABLE store_order (
            store    TEXT PRIMARY KEY,
            position INTEGER NOT NULL
        ) WITHOUT ROWID;

        CREATE TABLE game_order (
            game_id  TEXT PRIMARY KEY,
            store    TEXT NOT NULL,
            position INTEGER NOT NULL
        ) WITHOUT ROWID;

        CREATE TABLE settings (
            id      INTEGER PRIMARY KEY CHECK (id = 1),
            content TEXT NOT NULL
        );

        -- The hours helper writes the two tables below. Everything above belongs to the app.
        CREATE TABLE sessions (
            id         TEXT PRIMARY KEY,
            game_id    TEXT NOT NULL,
            started_at INTEGER NOT NULL,
            ended_at   INTEGER NOT NULL,
            seconds    INTEGER NOT NULL
        ) WITHOUT ROWID;
        CREATE INDEX sessions_by_game ON sessions (game_id, started_at);

        CREATE TABLE playing (
            game_id TEXT PRIMARY KEY,
            seen_at INTEGER NOT NULL
        ) WITHOUT ROWID;
        """,
        """
        CREATE TABLE year_starts (
            year    INTEGER NOT NULL,
            game_id TEXT NOT NULL,
            seconds INTEGER NOT NULL,
            PRIMARY KEY (year, game_id)
        ) WITHOUT ROWID;
        """,
        "DROP TABLE year_starts;",
    ];

    public static int Latest => Steps.Length;

    public static void Apply(SofasideDatabase database)
    {
        using var connection = database.Open();
        connection.Run("PRAGMA journal_mode = WAL");

        // IMMEDIATE takes the write lock first, so the app and helper can't both upgrade a new file.
        connection.Run("BEGIN IMMEDIATE");
        var version = Convert.ToInt32(connection.Value("PRAGMA user_version"), CultureInfo.InvariantCulture);
        if (version > Steps.Length)
        {
            connection.Run("ROLLBACK");
            throw new InvalidOperationException("This library was saved by a newer version of Sofaside.");
        }

        foreach (var step in Steps.Skip(version))
        {
            connection.Run(step);
        }

        connection.Run(string.Create(CultureInfo.InvariantCulture, $"PRAGMA user_version = {Steps.Length}"));
        connection.Run("COMMIT");
    }
}
