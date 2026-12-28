using Alcove.Core.Recaps;

namespace Alcove.Infrastructure.Database;

public sealed class YearMarks(AlcoveDatabase database) : IYearMarks
{
    public IReadOnlyDictionary<Guid, TimeSpan>? Load(int year)
    {
        using var connection = database.Open();
        var rows = connection.Query(
            "SELECT game_id, seconds FROM year_starts WHERE year = $year",
            row => (Id: row.GetGuid(0), Played: TimeSpan.FromSeconds(row.GetInt64(1))),
            ("$year", year));
        return rows.Count > 0 ? rows.ToDictionary(row => row.Id, row => row.Played) : null;
    }

    public void Save(int year, IReadOnlyDictionary<Guid, TimeSpan> hours) =>
        database.InTransaction(connection =>
        {
            foreach (var (id, played) in hours)
            {
                connection.Run(
                    "INSERT INTO year_starts (year, game_id, seconds) VALUES ($year, $game, $seconds)",
                    ("$year", year),
                    ("$game", id),
                    ("$seconds", (long)played.TotalSeconds));
            }
        });
}
