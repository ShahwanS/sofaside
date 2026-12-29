using Sofaside.Core.Discovery;
using Sofaside.Core.Games;

namespace Sofaside.Core.Tests;

public class HomeRowsTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Most_played_comes_first_with_the_most_hours_leading()
    {
        var rows = HomeRows.Build([Entry("Some", 5), Entry("Most", 73), Entry("None", 0)], Now);

        Assert.Equal(HomeRowKind.MostPlayed, rows[0].Kind);
        Assert.Equal(["Most", "Some"], rows[0].Entries.Select(e => e.Game.Name));
    }

    [Fact]
    public void Suggestions_never_repeat_a_game()
    {
        var library = new[] { Entry("Played", 20, "RPG", 95), Entry("Waiting", 0, "RPG", 90) };

        var suggestions = HomeRows.Build(library, Now)
            .Where(row => row.Kind is HomeRowKind.ReadyToPlay or HomeRowKind.BecauseYouLike or HomeRowKind.HighlyRated)
            .SelectMany(row => row.Entries)
            .Select(entry => entry.Game.Name);

        Assert.Equal(["Waiting"], suggestions);
    }

    [Fact]
    public void A_game_opened_in_its_store_without_counted_hours_is_not_called_ready_to_play()
    {
        var opened = Entry("Opened", 0) with { LastPlayed = Now.AddDays(-3) };

        Assert.DoesNotContain(HomeRows.Build([opened], Now), row => row.Kind == HomeRowKind.ReadyToPlay);
    }

    [Fact]
    public void Software_never_shows_up()
    {
        Assert.Empty(HomeRows.Build([Entry("Wallpaper Engine", 500)], Now));
    }

    [Fact]
    public void An_empty_library_has_no_rows() => Assert.Empty(HomeRows.Build([], Now));

    [Fact]
    public void Broad_genres_do_not_count_as_a_favourite()
    {
        Assert.Null(Taste.FavouriteGenre([Entry("Shooter", 100, "Action")]));
        Assert.Equal("RPG", Taste.FavouriteGenre([Entry("Shooter", 100, "Action"), Entry("Quest", 9, "RPG")]));
    }

    [Fact]
    public void Games_by_the_same_developer_are_similar()
    {
        var game = Entry("Hades", 1).Game;
        var sibling = Entry("Bastion", 0);
        var library = new[] { sibling with { Game = sibling.Game with { Details = Supergiant } }, Entry("Other", 0) };

        var similar = Taste.Similar(game with { Details = Supergiant }, library, 5);

        Assert.Equal("Bastion", Assert.Single(similar).Game.Name);
    }

    private static GameDetails Supergiant => new() { Developers = ["Supergiant Games"] };

    private static LibraryEntry Entry(string name, double hours, string? genre = null, int? score = null) => new(
        new Game
        {
            Id = Guid.NewGuid(),
            Store = StoreId.Steam,
            StoreGameId = name,
            Name = name,
            IsInstalled = true,
            Details = new GameDetails { Genres = genre is null ? [] : [genre], CriticScore = score },
        },
        TimeSpan.FromHours(hours),
        hours > 0 ? Now.AddDays(-1) : null);
}
