using Alcove.Core.Games;

namespace Alcove.Core.Discovery;

/// <summary>Works out what the user likes and which games resemble each other.</summary>
public static class Taste
{
    private const double SameSeries = 5;
    private const double SameDeveloper = 3;
    private const double SameGenre = 2.5;
    private const double SameBroadGenre = 1;
    private const double WorthShowing = 2;

    /// <summary>Genres that fit so many games they say little.</summary>
    private static readonly HashSet<string> BroadGenres = new(StringComparer.OrdinalIgnoreCase)
    {
        "Action", "Adventure", "Indie", "Casual", "Free to Play", "Early Access", "Massively Multiplayer",
    };

    /// <summary>The specific genre with the most time in it. Extra hours in one game count less and less.</summary>
    public static string? FavouriteGenre(IEnumerable<LibraryEntry> games) => games
        .Where(entry => entry.Played > TimeSpan.FromHours(1))
        .SelectMany(entry => entry.Game.Details.Genres
            .Where(genre => !BroadGenres.Contains(genre))
            .Select(genre => (Genre: genre, Weight: Math.Sqrt(entry.Played.TotalHours))))
        .GroupBy(vote => vote.Genre)
        .OrderByDescending(votes => votes.Sum(vote => vote.Weight))
        .Select(votes => votes.Key)
        .FirstOrDefault();

    public static IReadOnlyList<LibraryEntry> Similar(
        Game game,
        IEnumerable<LibraryEntry> library,
        int count) => library
        .Where(entry => entry.Game.Id != game.Id && !entry.Game.IsSoftware)
        .Select(entry => (Entry: entry, Likeness: Likeness(game.Details, entry.Game.Details)))
        .Where(candidate => candidate.Likeness >= WorthShowing)
        .OrderByDescending(candidate => candidate.Likeness)
        .ThenByDescending(candidate => candidate.Entry.Game.Details.BestScore)
        .Take(count)
        .Select(candidate => candidate.Entry)
        .ToList();

    private static double Likeness(GameDetails a, GameDetails b) =>
        (SameSeries * a.Series.Intersect(b.Series).Count())
        + (SameDeveloper * a.Developers.Intersect(b.Developers).Count())
        + a.Genres.Intersect(b.Genres).Sum(genre => BroadGenres.Contains(genre) ? SameBroadGenre : SameGenre);
}
