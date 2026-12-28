using Alcove.Core.Games;
using Alcove.Core.Hours;
using Alcove.Core.Recaps;

namespace Alcove.Core.Tests;

public class YearRecapTests
{
    private readonly InMemoryStorage _storage = new();
    private readonly YearBook _book;

    public YearRecapTests() => _book = new YearBook(_storage, _storage);

    [Fact]
    public void A_year_is_what_was_added_between_two_januaries()
    {
        var limbo = Entry("Limbo", hours: 100, lastPlayed: At(2026, 12, 30));
        var fez = Entry("Fez", hours: 5, lastPlayed: At(2025, 6, 1));
        _book.WriteDown([limbo, fez], At(2027, 1, 2));
        var later = limbo with { Played = Hours(130), LastPlayed = At(2028, 1, 3) };
        _book.WriteDown([later, fez], At(2028, 1, 5));
        var muchLater = later with { Played = Hours(150) };

        var recap = _book.LookBack(2027, [muchLater, fez]);

        Assert.True(recap.HasYearsHours);
        Assert.Equal(new RecapGame(limbo.Game, Hours(30)), Assert.Single(recap.Games));
        Assert.Equal(Hours(20), _book.LookBack(2028, [muchLater, fez]).Total);
    }

    [Fact]
    public void Without_a_january_it_looks_back_at_everything_ever_played()
    {
        var recap = _book.LookBack(2026,
        [
            Entry("Limbo", hours: 100, lastPlayed: At(2026, 3, 1)),
            Entry("Fez", hours: 200, lastPlayed: At(2025, 3, 1)),
            Entry("Inside", hours: 7),
            Entry("Braid", hours: 0),
        ]);

        Assert.False(recap.HasYearsHours);
        Assert.Equal(1, recap.Waiting);
        Assert.Equal(["Fez", "Limbo", "Inside"], recap.Games.Select(game => game.Game.Name));
    }

    [Fact]
    public void A_new_game_counts_in_full_but_a_new_store_may_bring_old_hours()
    {
        var known = Entry("Limbo", hours: 10, lastPlayed: At(2027, 1, 1));
        _book.WriteDown([known], At(2027, 1, 2));
        var bought = Entry("Inside", hours: 8, lastPlayed: At(2027, 5, 1));
        var fromEpic = Entry("Alan Wake", hours: 90, lastPlayed: At(2027, 5, 1), store: StoreId.Epic);
        _storage.Save([Session(fromEpic, At(2027, 5, 1), 2)]);

        var recap = _book.LookBack(2027, [known, bought, fromEpic]);

        Assert.Equal([Hours(8), Hours(2)], recap.Games.Select(game => game.Played));
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Hours_are_written_down_once_and_only_in_january(int month, bool isWritten)
    {
        var limbo = Entry("Limbo", hours: 10);
        _storage.Save([Session(limbo, At(2027, 1, 1), 3)]);

        _book.WriteDown([limbo], At(2027, month, 3));
        _book.WriteDown([limbo with { Played = Hours(20) }], At(2027, month, 9));

        Assert.Equal(isWritten ? Hours(7) : null, _storage.Load(2027)?[limbo.Game.Id]);
    }

    [Fact]
    public void Genres_add_up_and_software_stays_out()
    {
        var recap = _book.LookBack(2026,
        [
            Entry("Limbo", 5, At(2026, 3, 1), genres: ["Puzzle"]),
            Entry("Fez", 4, At(2026, 3, 1), genres: ["Puzzle", "Platformer"]),
            Entry("Doom", 8, At(2026, 3, 1), genres: ["Shooter"]),
            Entry("Blender", 99, At(2026, 3, 1), genres: ["Utilities"]),
        ]);

        Assert.Equal(["Puzzle", "Shooter", "Platformer"], recap.Genres.Select(genre => genre.Name));
        Assert.Equal(Hours(17), recap.Total);
        Assert.True(recap.IsWorthShowing);
    }

    [Fact]
    public void Finds_the_favourite_weekday_and_the_longest_sitting_once_there_is_enough_to_go_by()
    {
        var limbo = Entry("Limbo", hours: 100, lastPlayed: At(2026, 12, 1));
        var sunday = At(2026, 3, 1);
        _storage.Save([.. Enumerable.Range(0, 9).Select(week => Session(limbo, sunday.AddDays(7 * week), 1))]);
        Assert.Null(_book.LookBack(2026, [limbo]).Rhythm);

        _storage.Save([Session(limbo, At(2026, 3, 4), 6)]);
        var rhythm = _book.LookBack(2026, [limbo]).Rhythm!;

        Assert.Equal(Hours(9), rhythm.Weekdays[6]);
        Assert.Equal(Hours(6), rhythm.Weekdays[2]);
        Assert.Equal((Hours(6), "Limbo"), (rhythm.Longest.Played, rhythm.LongestGame.Name));
    }

    [Theory]
    [InlineData(12, 2026, true)]
    [InlineData(1, 2025, true)]
    [InlineData(7, 2026, false)]
    public void January_still_looks_back(int month, int year, bool isSeason)
    {
        Assert.Equal(year, YearRecap.YearFor(At(2026, month, 5)));
        Assert.Equal(isSeason, YearRecap.IsSeason(At(2026, month, 5)));
    }

    private static TimeSpan Hours(double hours) => TimeSpan.FromHours(hours);

    private static DateTimeOffset At(int year, int month, int day) =>
        new(new DateTime(year, month, day, 12, 0, 0, DateTimeKind.Local));

    private static PlaySession Session(LibraryEntry entry, DateTimeOffset start, double hours) =>
        new(Guid.NewGuid(), entry.Game.Id, start, start.AddHours(hours), Hours(hours));

    private static LibraryEntry Entry(
        string name, double hours, DateTimeOffset? lastPlayed = null, StoreId? store = null, params string[] genres) =>
        new(
            new Game
            {
                Id = Guid.NewGuid(),
                Store = store ?? StoreId.Steam,
                StoreGameId = name,
                Name = name,
                Details = GameDetails.Empty with { Genres = genres },
            },
            Hours(hours),
            lastPlayed);
}
