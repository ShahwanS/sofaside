using System.Windows;
using Alcove.App.Controls;
using Alcove.App.Recaps;
using Alcove.App.Shell;
using Alcove.Core.Games;
using Alcove.Core.Recaps;
using Alcove.Core.Stores;

namespace Alcove.App.Tests;

public sealed class RecapTests : IDisposable
{
    private static readonly Rect Area = new(100, 50, 1000, 400);
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Theory]
    [InlineData(2026)]
    [InlineData(1789)]
    [InlineData(2034)]
    public void Covers_write_a_year_inside_the_area_without_touching(int year)
    {
        var places = CoverArrangements.Write(year, Area);

        Assert.Equal(CoverArrangements.CountFor(year), places.Count);
        Assert.All(places, place => Assert.True(Area.Contains(Grown(place, -0.01))));
        Assert.All(places, a => Assert.All(places, b => Assert.True(a == b || !Box(a).IntersectsWith(Box(b)))));
    }

    [Theory]
    [InlineData(0, 12)]
    [InlineData(1, 5)]
    [InlineData(8, 13)]
    public void A_round_digit_looks_the_same_upside_down(int digit, int covers)
    {
        var places = CoverArrangements.Write(digit, Area);

        Assert.Equal(covers, places.Count);
        var middle = Area.Y + (Area.Height / 2);
        Assert.All(places, place => Assert.Contains(places, other =>
            Math.Abs(other.X - place.X) < 0.01
            && Math.Abs(Box(other).Top + Box(place).Bottom - (2 * middle)) < 0.01));
    }

    [Fact]
    public void On_the_shelf_more_hours_make_a_larger_cover_and_what_does_not_fit_stays_away()
    {
        var places = CoverArrangements.Shelve([.. Enumerable.Range(0, 60).Select(index => 500d / (index + 1))], Area);

        var there = places.Where(place => place.Opacity > 0).ToList();
        Assert.InRange(there.Count, 5, 59);
        Assert.Equal(there.OrderByDescending(place => place.Width), there);
        Assert.All(there, place => Assert.Equal(Area.Bottom, Box(place).Bottom, 3));
        Assert.All(there, place => Assert.True(Area.Contains(Grown(place, -0.01))));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(5)]
    public void The_best_game_stands_first_and_arrives_last(int count)
    {
        var places = CoverArrangements.Rank(count, Area);

        Assert.Equal(places.Max(place => place.Delay), places[0].Delay);
        Assert.All(places.Skip(1), place => Assert.True(place.Width < places[0].Width));
        Assert.All(places, place => Assert.True(Area.Contains(Grown(place, -0.01))));
    }

    [Fact]
    public void Every_scene_has_a_place_for_every_cover()
    {
        var recap = Open(games: 4);

        Assert.Equal(
            [RecapScene.Opening, RecapScene.Total, RecapScene.TopGames, RecapScene.Favourite, RecapScene.Genres,
                RecapScene.Poster],
            recap.Scenes);
        while (true)
        {
            Assert.Equal(recap.Tiles.Count, recap.Arrangement.Count);
            if (recap.IsLast)
            {
                break;
            }

            recap.NextCommand.Execute(null);
        }

        Assert.False(recap.NextCommand.CanExecute(null));
        recap.WatchAgainCommand.Execute(null);
        Assert.Equal(RecapScene.Opening, recap.Scene);
        Assert.False(recap.PreviousCommand.CanExecute(null));
    }

    [Fact]
    public void Without_a_january_it_names_no_year_and_tells_the_days()
    {
        var recap = Open(games: 4);

        Assert.Equal("hours you've spent in games", recap.OpeningText);
        Assert.Equal(CoverArrangements.CountFor(100), recap.Tiles.Count);
        Assert.Equal((4d, "full days and nights in 4 games."), (recap.Total, recap.TotalText));
        Assert.Equal("Alcove.png", recap.PictureName);
        Assert.Equal("Your hours", new RecapOffer(_app.Services).Title);
        Assert.Contains("Epic Games, GOG and Steam", recap.SignInHint, StringComparison.Ordinal);
        Assert.Equal(("Game 4", "40% of your time."), (recap.Favourite, recap.FavouriteShare));
    }

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, true)]
    public void Opens_once_there_is_something_to_look_back_at(int games, bool opens)
    {
        AddPlayed(games);
        var shell = new ShellViewModel(_app.Services);

        shell.ShowRecapCommand.Execute(null);
        shell.ShowRecapCommand.Execute(null);

        Assert.Equal(opens, shell.IsRecap);
        shell.GoBackCommand.Execute(null);
        Assert.True(shell.IsHome);
    }

    [Fact]
    public void The_shoulder_buttons_pass_it_around_new_year()
    {
        AddPlayed(3);
        var shell = new ShellViewModel(_app.Services);
        shell.ShowFreeGamesCommand.Execute(null);

        shell.ShowNeighbouringPage(1);

        Assert.Equal(YearRecap.IsSeason(DateTimeOffset.Now), shell.IsRecap);
        shell.ShowNeighbouringPage(1);
        Assert.True(shell.IsSettings);
    }

    private RecapViewModel Open(int games)
    {
        AddPlayed(games);
        var year = YearRecap.YearFor(DateTimeOffset.Now);
        return new RecapViewModel(
            _app.Services.YearBook.LookBack(year, _app.Services.Library.Entries), _app.Services, _app);
    }

    private void AddPlayed(int games) => _app.Add(StoreId.Steam, [.. Enumerable.Range(1, games).Select(Played)]);

    private static FoundGame Played(int number) =>
        TestApp.Found($"Game {number}", hours: number * 10, genres: ["Action", $"Genre {number}"]) with
        {
            LastPlayed = DateTimeOffset.Now,
        };

    private static Rect Box(CoverPlacement place) => new(place.X, place.Y, place.Width, place.Width * 1.5);

    private static Rect Grown(CoverPlacement place, double by) => Rect.Inflate(Box(place), by, by);
}
