using System.Text.Json;
using Microsoft.Data.Sqlite;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;

namespace Sofaside.Infrastructure.Database;

public sealed class LibraryStorage(SofasideDatabase database) : ILibraryStorage
{
    public IReadOnlyList<Game> LoadGames()
    {
        using var connection = database.Open();
        return connection.Query("SELECT content FROM games", row => Json.Read<Game>(row.GetString(0)));
    }

    public IReadOnlyDictionary<Guid, HoursLedger> LoadLedgers()
    {
        using var connection = database.Open();
        return connection.Query(
            "SELECT game_id, baseline_seconds, counted_at_baseline, reported_by_store FROM hours",
            row => (Id: row.GetGuid(0), Ledger: new HoursLedger(Seconds(row, 1), Seconds(row, 2), Seconds(row, 3))))
            .ToDictionary(row => row.Id, row => row.Ledger);
    }

    public IReadOnlyList<StoreId> LoadStoreOrder()
    {
        using var connection = database.Open();
        return connection.Query(
            "SELECT store FROM store_order ORDER BY position",
            row => new StoreId(row.GetString(0)));
    }

    public IReadOnlyDictionary<StoreId, IReadOnlyList<Guid>> LoadGameOrder()
    {
        using var connection = database.Open();
        return connection.Query(
            "SELECT store, game_id FROM game_order ORDER BY store, position",
            row => (Store: new StoreId(row.GetString(0)), Id: row.GetGuid(1)))
            .GroupBy(row => row.Store, row => row.Id)
            .ToDictionary(group => group.Key, group => (IReadOnlyList<Guid>)group.ToList());
    }

    public void Save(IReadOnlyCollection<Game> games, IReadOnlyDictionary<Guid, HoursLedger> ledgers) =>
        database.InTransaction(connection =>
        {
            foreach (var game in games)
            {
                SaveGame(connection, game);
            }

            foreach (var (id, ledger) in ledgers)
            {
                SaveLedger(connection, id, ledger);
            }
        });

    public void SaveStoreOrder(IReadOnlyList<StoreId> order) =>
        database.InTransaction(connection =>
        {
            connection.Run("DELETE FROM store_order");
            foreach (var (position, store) in order.Index())
            {
                connection.Run(
                    "INSERT INTO store_order (store, position) VALUES ($store, $position)",
                    ("$store", store.Value),
                    ("$position", position));
            }
        });

    public void SaveGameOrder(StoreId store, IReadOnlyList<Guid> order) =>
        database.InTransaction(connection =>
        {
            connection.Run("DELETE FROM game_order WHERE store = $store", ("$store", store.Value));
            foreach (var (position, id) in order.Index())
            {
                connection.Run(
                    "INSERT INTO game_order (game_id, store, position) VALUES ($id, $store, $position)",
                    ("$id", id),
                    ("$store", store.Value),
                    ("$position", position));
            }
        });

    private static void SaveGame(SqliteConnection connection, Game game) => connection.Run(
        """
        INSERT INTO games (id, store, store_game_id, content) VALUES ($id, $store, $storeGameId, $content)
        ON CONFLICT (id) DO UPDATE SET content = excluded.content WHERE content <> excluded.content
        """,
        ("$id", game.Id),
        ("$store", game.Store.Value),
        ("$storeGameId", game.StoreGameId),
        ("$content", JsonSerializer.Serialize(game, Json.Options)));

    private static void SaveLedger(SqliteConnection connection, Guid id, HoursLedger ledger) => connection.Run(
        """
        INSERT INTO hours (game_id, baseline_seconds, counted_at_baseline, reported_by_store)
        VALUES ($id, $baseline, $counted, $reported)
        ON CONFLICT (game_id) DO UPDATE SET
            baseline_seconds = excluded.baseline_seconds,
            counted_at_baseline = excluded.counted_at_baseline,
            reported_by_store = excluded.reported_by_store
        """,
        ("$id", id),
        ("$baseline", (long)ledger.Baseline.TotalSeconds),
        ("$counted", (long)ledger.CountedAtBaseline.TotalSeconds),
        ("$reported", (long)ledger.ReportedByStore.TotalSeconds));

    private static TimeSpan Seconds(SqliteDataReader row, int column) => TimeSpan.FromSeconds(row.GetInt64(column));
}
