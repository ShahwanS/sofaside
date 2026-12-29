using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.Sqlite;

namespace Sofaside.Infrastructure.Database;

/// <summary>Small helpers that keep queries to one statement each. Values are always passed as parameters.</summary>
internal static class SqliteExtensions
{
    public static void Run(this SqliteConnection connection, string sql, params (string Name, object? Value)[] values)
    {
        using var command = Create(connection, sql, values);
        command.ExecuteNonQuery();
    }

    public static object? Value(
        this SqliteConnection connection,
        string sql,
        params (string Name, object? Value)[] values)
    {
        using var command = Create(connection, sql, values);
        return command.ExecuteScalar();
    }

    public static List<T> Query<T>(
        this SqliteConnection connection,
        string sql,
        Func<SqliteDataReader, T> read,
        params (string Name, object? Value)[] values)
    {
        using var command = Create(connection, sql, values);
        using var reader = command.ExecuteReader();
        var rows = new List<T>();
        while (reader.Read())
        {
            rows.Add(read(reader));
        }

        return rows;
    }

    [SuppressMessage("Security", "CA2100", Justification = "Every query is a constant in this project.")]
    private static SqliteCommand Create(SqliteConnection connection, string sql, (string Name, object? Value)[] values)
    {
        var command = connection.CreateCommand();
        command.CommandText = sql;
        foreach (var (name, value) in values)
        {
            command.Parameters.AddWithValue(name, value ?? DBNull.Value);
        }

        return command;
    }
}
