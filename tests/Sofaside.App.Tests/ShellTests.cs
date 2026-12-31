using Sofaside.App.GamePages;
using Sofaside.App.Home;
using Sofaside.App.Playing;
using Sofaside.App.Preferences;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;

using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Tests;

public sealed class ShellTests : IDisposable
{
    private readonly TestApp _app = new();

    public ShellTests() => _app.Add(
        StoreId.Steam,
        TestApp.Found("Portal", hours: 9),
        TestApp.Found("Hades", hours: 40),
        TestApp.Found("Control", isInstalled: false));

    public void Dispose() => _app.Dispose();

    [Fact]
    public void Going_back_returns_to_the_same_page_at_the_same_place()
    {
        var shell = new ShellViewModel(_app.Services);
        shell.ShowLibraryCommand.Execute(null);
        var library = shell.Page;
        library.ScrollPosition = 640;

        shell.OpenGame(_app.Find("Portal").Id);
        Assert.IsType<GameViewModel>(shell.Page);
        shell.GoBackCommand.Execute(null);

        Assert.Same(library, shell.Page);
        Assert.Equal(640, shell.Page.ScrollPosition);
    }

    [Fact]
    public void Typing_a_search_opens_the_library_and_back_returns()
    {
        var shell = new ShellViewModel(_app.Services) { Search = "h" };
        shell.Search = "ha";

        var library = Assert.IsType<LibraryViewModel>(shell.Page);
        Assert.Equal("Hades", library.Shelves.Single().Games.Single().Name);
        shell.GoBackCommand.Execute(null);
        Assert.IsType<HomeViewModel>(shell.Page);
        Assert.Equal("", shell.Search);
    }

    [Fact]
    public void Opening_a_genre_empties_the_search_box_and_back_brings_the_search_back()
    {
        var shell = new ShellViewModel(_app.Services) { Search = "ha" };
        var search = shell.Page;
        search.ScrollPosition = 300;
        shell.OpenGame(_app.Find("Hades").Id);

        shell.ShowGenre("Action");
        Assert.Equal("", shell.Search);
        shell.GoBackCommand.Execute(null);
        shell.GoBackCommand.Execute(null);

        Assert.Same(search, shell.Page);
        Assert.Equal("ha", shell.Search);
        Assert.Equal(300, shell.Page.ScrollPosition);
    }

    [Fact]
    public void Hours_played_while_the_window_was_away_show_up_on_return()
    {
        var shell = new ShellViewModel(_app.Services);
        var portal = _app.Find("Portal").Id;
        var end = DateTimeOffset.Now;
        _app.Services.Sessions.Save(
            [new PlaySession(Guid.NewGuid(), portal, end.AddHours(-1), end, TimeSpan.FromHours(1))]);

        using var heartbeat = new Heartbeat(shell, _app.Services);
        heartbeat.Rest(isResting: true);
        heartbeat.Rest(isResting: false);

        Assert.Equal(TimeSpan.FromHours(10), _app.Services.Library.Find(portal)!.Played);
    }

    [Fact]
    public void Back_closes_a_screenshot_before_it_leaves_the_page()
    {
        var shell = new ShellViewModel(_app.Services);
        shell.OpenGame(_app.Find("Portal").Id);
        shell.ShowScreenshots(["a", "b"], 1);
        shell.Viewer!.NextCommand.Execute(null);
        Assert.Equal("a", shell.Viewer.Address);

        shell.GoBackCommand.Execute(null);

        Assert.Null(shell.Viewer);
        Assert.IsType<GameViewModel>(shell.Page);
    }

    [Fact]
    public void Most_played_is_the_first_row_and_starts_with_the_most_hours()
    {
        var home = new HomeViewModel(_app.Services, _app);
        Assert.Equal("Most played", home.Rows[0].Title);
        Assert.Equal(["Hades", "Portal"], home.Rows[0].Games.Select(card => card.Name));
    }

    [Fact]
    public void Reading_the_stores_again_leaves_an_unchanged_home_page_alone()
    {
        var home = new HomeViewModel(_app.Services, _app);
        var (rows, spotlight) = (home.Rows, home.Current);

        home.Refresh();

        Assert.Same(rows, home.Rows);
        Assert.Same(spotlight, home.Current);
    }

    [Fact]
    public void A_removed_game_leaves_every_page_and_can_be_put_back()
    {
        var shell = new ShellViewModel(_app.Services);
        shell.ShowLibrary();
        var id = _app.Find("Portal").Id;
        shell.OpenGame(id);
        ((GameViewModel)shell.Page).RemoveCommand.Execute(null);

        var library = Assert.IsType<LibraryViewModel>(shell.Page);
        Assert.DoesNotContain(library.Shelves.SelectMany(shelf => shelf.Games), card => card.Name == "Portal");
        _app.Add(StoreId.Steam, TestApp.Found("Portal"));
        Assert.DoesNotContain(_app.Services.Library.Entries, entry => entry.Game.Name == "Portal");

        var settings = new SettingsViewModel(_app.Services, _app);
        settings.RemovedGames.Single().PutBackCommand.Execute(null);

        Assert.False(settings.HasRemovedGames);
        Assert.Equal(id, _app.Find("Portal").Id);
    }

    [Theory]
    [InlineData("<p>Only this.</p>", false)]
    [InlineData("<p>Only this.</p><p>And then a second paragraph that is long enough to be worth opening.</p>", true)]
    public async Task A_game_offers_to_read_more_only_when_there_is_more(string description, bool hasMore)
    {
        var id = _app.Find("Portal").Id;
        _app.Services.Library.Update(id, game => game with
        {
            OwnDetails = game.OwnDetails with { Description = description },
        });
        var page = new GameViewModel(_app.Services, _app, _app.Services.Library.Find(id)!);
        for (var i = 0; i < 100 && page.Summary is null; i++)
        {
            await Task.Delay(20);
        }

        Assert.Equal("Only this.", page.Summary);
        Assert.Equal(hasMore, page.HasMoreToTell);
    }

    [Fact]
    public void A_right_click_removes_a_game_without_leaving_the_page()
    {
        var shell = new ShellViewModel(_app.Services);
        shell.ShowLibrary();
        var library = (LibraryViewModel)shell.Page;
        library.Shelves.SelectMany(shelf => shelf.Games)
            .Single(card => card.Name == "Portal").RemoveCommand.Execute(null);

        Assert.Same(library, shell.Page);
        Assert.DoesNotContain(library.Shelves.SelectMany(shelf => shelf.Games), card => card.Name == "Portal");
    }

    [Fact]
    public void A_game_whose_own_program_runs_shows_as_playing()
    {
        _app.Services.Library.Update(
            _app.Find("Portal").Id, game => game with { InstallFolder = @"C:\Portal" });
        var portal = _app.Find("Portal");
        Assert.Equal(PlayState.Ready, _app.Services.Launcher.StateOf(portal));
        Assert.Equal(PlayState.NotInstalled, _app.Services.Launcher.StateOf(_app.Find("Control")));

        _app.Running.Add(new RunningProgram(1, @"C:\Steam\steam.exe"));
        Assert.False(_app.Services.Launcher.Refresh());
        _app.Running.Add(new RunningProgram(2, @"C:\Portal\bin\portal.exe"));

        Assert.True(_app.Services.Launcher.Refresh());
        Assert.Equal(PlayState.Playing, _app.Services.Launcher.StateOf(portal));
        Assert.False(_app.Services.Launcher.Refresh());
    }
}
