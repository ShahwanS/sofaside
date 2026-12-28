using Alcove.Core.Games;
using Alcove.Core.Hours;

namespace Alcove.Core.Recaps;

/// <summary>A game and how long it was played in the year.</summary>
public sealed record RecapGame(Game Game, TimeSpan Played);

/// <summary>When someone plays. Only known for hours that Alcove counted itself.</summary>
/// <param name="Weekdays">Hours for each day of the week, from Monday.</param>
/// <param name="Longest">The longest sitting.</param>
/// <param name="LongestGame">What was played then.</param>
public sealed record RecapRhythm(IReadOnlyList<TimeSpan> Weekdays, PlaySession Longest, Game LongestGame);

/// <summary>What someone played in one year, or ever, the most played game first.</summary>
public sealed record YearRecap
{
    /// <summary>With fewer there is nothing to look back at.</summary>
    public const int FewestGames = 3;

    /// <summary>With fewer, a favourite weekday is only chance.</summary>
    private const int FewestSessions = 10;

    public required int Year { get; init; }

    /// <summary>
    /// False when Alcove wasn't there in January. Stores only tell the hours since someone bought a game, so then
    /// this looks back at everything that was ever played instead.
    /// </summary>
    public required bool HasYearsHours { get; init; }

    public required IReadOnlyList<RecapGame> Games { get; init; }

    /// <summary>How many games were never started.</summary>
    public required int Waiting { get; init; }

    /// <summary>The most played first.</summary>
    public required IReadOnlyList<(string Name, TimeSpan Played)> Genres { get; init; }

    public RecapRhythm? Rhythm { get; init; }

    public TimeSpan Total => Sum(Games.Select(game => game.Played));

    public bool IsWorthShowing => Games.Count >= FewestGames;

    /// <summary>December looks back at its own year, and January at the one that just ended.</summary>
    public static int YearFor(DateTimeOffset now) => now.Month == 1 ? now.Year - 1 : now.Year;

    public static bool IsSeason(DateTimeOffset now) => now.Month is 12 or 1;

    /// <param name="year">The year to look back at.</param>
    /// <param name="library">Every game.</param>
    /// <param name="atStart">Each game's hours when the year began, or null when nobody wrote them down.</param>
    /// <param name="atEnd">The same for the next year, or null when it hasn't begun.</param>
    /// <param name="sessions">What Alcove counted in the year.</param>
    public static YearRecap Build(
        int year,
        IReadOnlyList<LibraryEntry> library,
        IReadOnlyDictionary<Guid, TimeSpan>? atStart,
        IReadOnlyDictionary<Guid, TimeSpan>? atEnd,
        IReadOnlyList<PlaySession> sessions)
    {
        var counted = sessions.ToLookup(session => session.GameId, session => session.Played);
        var known = library
            .Where(entry => atStart?.ContainsKey(entry.Game.Id) == true)
            .Select(entry => entry.Game.Store)
            .ToHashSet();
        var games = library
            .Where(entry => !entry.Game.IsSoftware)
            .Select(entry => new RecapGame(entry.Game, PlayedInYear(entry)))
            .Where(game => game.Played >= LibraryEntry.StartedThreshold)
            .OrderByDescending(game => game.Played)
            .ToList();
        return new YearRecap
        {
            Year = year,
            HasYearsHours = atStart is not null,
            Games = games,
            Waiting = library.Count(entry =>
                !entry.Game.IsSoftware && entry.Played < LibraryEntry.StartedThreshold),
            Genres = games
                .SelectMany(game => game.Game.Facts.Genres.Select(genre => (Genre: genre, game.Played)))
                .GroupBy(pair => pair.Genre, StringComparer.OrdinalIgnoreCase)
                .Select(genre => (genre.Key, Sum(genre.Select(pair => pair.Played))))
                .OrderByDescending(genre => genre.Item2)
                .ToList(),
            Rhythm = FindRhythm(games, sessions),
        };

        TimeSpan PlayedInYear(LibraryEntry entry)
        {
            if (atStart is null)
            {
                return entry.Played;
            }

            var id = entry.Game.Id;
            var until = atEnd is null ? entry.Played : atEnd.GetValueOrDefault(id);
            if (atStart.TryGetValue(id, out var before))
            {
                return until - before;
            }

            if (entry.LastPlayed is not { } last || last.LocalDateTime.Year < year)
            {
                return TimeSpan.Zero;
            }

            // New since January. From a store that was already there it is a new game, and all its hours are this
            // year's. A store that was added later may bring hours from long ago.
            return known.Contains(entry.Game.Store) ? until : Sum(counted[id]);
        }
    }

    private static RecapRhythm? FindRhythm(List<RecapGame> games, IReadOnlyList<PlaySession> sessions)
    {
        var byId = games.ToDictionary(game => game.Game.Id, game => game.Game);
        var known = sessions.Where(session => byId.ContainsKey(session.GameId)).ToList();
        if (known.Count < FewestSessions)
        {
            return null;
        }

        var weekdays = new TimeSpan[7];
        foreach (var session in known)
        {
            weekdays[((int)session.StartedAt.LocalDateTime.DayOfWeek + 6) % 7] += session.Played;
        }

        var longest = known.MaxBy(session => session.Played)!;
        return new RecapRhythm(weekdays, longest, byId[longest.GameId]);
    }

    private static TimeSpan Sum(IEnumerable<TimeSpan> times) =>
        times.Aggregate(TimeSpan.Zero, (total, time) => total + time);
}
