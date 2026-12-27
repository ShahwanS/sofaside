using Microsoft.Data.Sqlite;

namespace Shelf.Infrastructure.Database;

/// <summary>
/// Opens the database file and brings it up to date. The app and the hours helper use the same file at once,
/// so it runs in WAL mode: readers never wait for a writer.
/// </summary>
public sealed class ShelfDatabase
{
    private const int BusyTimeoutSeconds = 5;
    private readonly string _connectionString;

    public ShelfDatabase(string path)
    {
        FilePath = Path.GetFullPath(path);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        _connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = FilePath,
            DefaultTimeout = BusyTimeoutSeconds,
            ForeignKeys = true,
        }.ToString();
        Migrations.Apply(this);
    }

    public string FilePath { get; }

    public SqliteConnection Open()
    {
        var connection = new SqliteConnection(_connectionString);
        connection.Open();
        return connection;
    }

    /// <summary>Runs the work in one transaction: all of it is saved, or none of it.</summary>
    public void InTransaction(Action<SqliteConnection> work)
    {
        using var connection = Open();
        using var transaction = connection.BeginTransaction();
        work(connection);
        transaction.Commit();
    }

    /// <summary>Copies the live database to another file, safely even while it is being written.</summary>
    public void CopyTo(string path)
    {
        using var source = Open();
        using var target = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        target.Open();
        source.BackupDatabase(target);
    }
}
