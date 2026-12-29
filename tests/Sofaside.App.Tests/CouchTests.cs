using Sofaside.App.Couch;
using Sofaside.App.Home;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.Core.Games;

namespace Sofaside.App.Tests;

public sealed class CouchTests : IDisposable
{
    private readonly TestApp _app = new();

    public CouchTests() => _app.Add(
        StoreId.Steam,
        TestApp.Found("Portal", hours: 9) with { LastPlayed = DateTimeOffset.Now.AddDays(-3) },
        TestApp.Found("Hades", hours: 40) with { LastPlayed = DateTimeOffset.Now.AddDays(-1) },
        TestApp.Found("Control", isInstalled: false));

    public void Dispose() => _app.Dispose();

    [Fact]
    public void The_row_has_installed_games_by_last_played_and_ends_with_the_library()
    {
        var home = new CouchHomeViewModel(_app.Services, _app);

        Assert.Equal(["Hades", "Portal", "Library"], home.Tiles.Select(tile => tile.Name));
        Assert.Equal("Hades", home.Current.Name);
    }

    [Fact]
    public void Moving_chooses_one_game_and_stops_at_both_ends()
    {
        var home = new CouchHomeViewModel(_app.Services, _app);

        home.Move(-1);
        Assert.Equal(0, home.CurrentIndex);
        home.Move(1);
        Assert.Equal("Portal", home.Current.Name);
        home.Move(5);

        Assert.True(home.Current.IsLibrary);
        Assert.Null(home.PlayButton);
        Assert.Single(home.Tiles, tile => tile.IsSelected);
    }

    [Fact]
    public void The_chosen_game_stays_chosen_when_the_row_changes()
    {
        var home = new CouchHomeViewModel(_app.Services, _app);
        home.Move(1);

        _app.Services.Library.Update(_app.Find("Hades").Id, game => game with { IsInstalled = false });
        home.Refresh();

        Assert.Equal(["Portal", "Library"], home.Tiles.Select(tile => tile.Name));
        Assert.Equal("Portal", home.Current.Name);
        Assert.Equal(0, home.CurrentIndex);
    }

    [Fact]
    public void Someone_who_did_not_move_yet_stays_at_the_front_when_the_row_changes()
    {
        var home = new CouchHomeViewModel(_app.Services, _app);

        _app.Services.Library.Update(_app.Find("Hades").Id, game => game with { IsInstalled = false });
        home.Refresh();

        Assert.Equal("Portal", home.Current.Name);
    }

    [Fact]
    public void Without_games_only_the_library_is_left()
    {
        using var empty = new TestApp();

        var home = new CouchHomeViewModel(empty.Services, empty);

        Assert.True(Assert.Single(home.Tiles).IsLibrary);
    }

    [Fact]
    public void Switching_modes_changes_the_first_page_also_for_going_back()
    {
        var shell = new ShellViewModel(_app.Services);
        shell.OpenGame(_app.Find("Portal").Id);

        shell.Start(new StartRequest(null, CouchMode: true));
        shell.GoBack();
        Assert.IsType<CouchHomeViewModel>(shell.Page);
        Assert.True(shell.IsHome);

        shell.ToggleCouchModeCommand.Execute(null);
        Assert.IsType<HomeViewModel>(shell.Page);
    }
}
