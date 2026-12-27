using Alcove.Core.Games;

namespace Alcove.Core.Discovery;

/// <summary>Chooses what Home shows. The most played games always come first.</summary>
public static class HomeRows
{
    private const int LongestRow = 20;
    private const int HighScore = 80;
    private static readonly TimeSpan BarelyPlayed = TimeSpan.FromHours(1);
    private static readonly TimeSpan WellPlayed = TimeSpan.FromHours(5);
    private static readonly TimeSpan LongAgo = TimeSpan.FromDays(180);

    public static IReadOnlyList<HomeRow> Build(IReadOnlyList<LibraryEntry> library, DateTimeOffset now)
    {
        var games = library.Where(entry => !entry.Game.IsSoftware).ToList();
        var rows = new List<HomeRow>();
        var suggested = new HashSet<Guid>();

        Add(HomeRowKind.MostPlayed, games.Where(e => e.IsStarted).OrderByDescending(e => e.Played));
        Add(HomeRowKind.JumpBackIn, games.Where(e => e.LastPlayed is not null).OrderByDescending(e => e.LastPlayed));
        Add(HomeRowKind.Favourites, games.Where(e => e.Game.IsFavourite).OrderByDescending(e => e.LastPlayed));
        Suggest(
            HomeRowKind.NeverStarted,
            games.Where(e => e.Game.IsInstalled && e.IsUntouched).OrderByDescending(Score));

        if (Taste.FavouriteGenre(games) is { } genre)
        {
            var barelyPlayed = games.Where(e => e.Game.Details.Genres.Contains(genre) && e.Played < BarelyPlayed);
            Suggest(HomeRowKind.BecauseYouLike, barelyPlayed.OrderByDescending(Score), genre);
        }

        Suggest(
            HomeRowKind.HighlyRated,
            games.Where(e => Score(e) >= HighScore && e.Played < BarelyPlayed).OrderByDescending(Score));
        Suggest(
            HomeRowKind.BeenAWhile,
            games.Where(e => e.Played > WellPlayed && e.LastPlayed < now - LongAgo).OrderByDescending(e => e.Played));
        return rows;

        void Add(HomeRowKind kind, IEnumerable<LibraryEntry> entries, string? subject = null)
        {
            var row = entries.Take(LongestRow).ToList();
            if (row.Count > 0)
            {
                rows.Add(new HomeRow(kind, subject, row));
            }
        }

        // Suggestions never repeat a game another suggestion already made.
        void Suggest(HomeRowKind kind, IEnumerable<LibraryEntry> entries, string? subject = null) =>
            Add(kind, entries.Where(entry => suggested.Add(entry.Game.Id)), subject);
    }

    private static int Score(LibraryEntry entry) => entry.Game.Details.BestScore ?? 0;
}
