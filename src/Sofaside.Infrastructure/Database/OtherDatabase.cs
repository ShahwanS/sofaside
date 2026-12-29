using System.Globalization;
using Microsoft.Data.Sqlite;

namespace Sofaside.Infrastructure.Database;

/// <summary>Reads the database of another program. Opened for reading only: nothing in it can change.</summary>
public static class OtherDatabase
{
    public static IReadOnlyList<IReadOnlyDictionary<string, string>> Read(string path, string query)
    {
        using var connection = new SqliteConnection(new SqliteConnectionStringBuilder
        {
            DataSource = path,
            Mode = SqliteOpenMode.ReadOnly,
            Pooling = false,
        }.ToString());
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = query;
        using var reader = command.ExecuteReader();

        var rows = new List<IReadOnlyDictionary<string, string>>();
        while (reader.Read())
        {
            rows.Add(Enumerable.Range(0, reader.FieldCount).ToDictionary(
                reader.GetName,
                column => Convert.ToString(reader.GetValue(column), CultureInfo.InvariantCulture) ?? ""));
        }

        return rows;
    }
}
