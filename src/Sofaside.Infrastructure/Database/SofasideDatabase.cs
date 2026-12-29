using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Sofaside.Infrastructure.Database;

/// <summary>
/// Opens the database file and brings it up to date. The app and the hours helper use the same file at once,
/// so it runs in WAL mode: readers never wait for a writer.
/// </summary>
public sealed class SofasideDatabase
{
    private const int BusyTimeoutSeconds = 5;
    private readonly string _connectionString;

    public SofasideDatabase(string path)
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
        using var source = OpenPatiently();
        using var target = new SqliteConnection(
            new SqliteConnectionStringBuilder { DataSource = path, Pooling = false }.ToString());
        target.Open();
        source.BackupDatabase(target);
    }

    /// <summary>Replaces everything with what is in another database file, and brings that up to date.</summary>
    public void ReplaceWith(string path)
    {
        using (var source = OpenOther(path))
        using (var target = OpenPatiently())
        {
            source.BackupDatabase(target);
        }

        Migrations.Apply(this);
    }

    /// <summary>Whether a file is a library that this version can read.</summary>
    public static bool IsLibrary(string path)
    {
        try
        {
            using var connection = OpenOther(path);
            var version = Convert.ToInt32(connection.Value("PRAGMA user_version"), CultureInfo.InvariantCulture);
            return version > 0 && version <= Migrations.Latest
                && connection.Value("SELECT 1 FROM sqlite_master WHERE name = 'games'") is not null;
        }
        catch (SqliteException)
        {
            return false;
        }
    }

    /// <summary>
    /// Ordinary commands wait for the other program by themselves. Copying a whole database only does when SQLite
    /// itself is told to.
    /// </summary>
    private SqliteConnection OpenPatiently()
    {
        var connection = Open();
        connection.Run(string.Create(
            CultureInfo.InvariantCulture, $"PRAGMA busy_timeout = {BusyTimeoutSeconds * 1000}"));
        return connection;
    }

    private static SqliteConnection OpenOther(string path)
    {
        var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        connection.Open();
        return connection;
    }
}
