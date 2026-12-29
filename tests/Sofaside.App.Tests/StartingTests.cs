using Sofaside.App.GamePages;
using Sofaside.App.Home;
using Sofaside.App.Input;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;
using Sofaside.App.Startup;
using Sofaside.Core.Games;

namespace Sofaside.App.Tests;

/// <summary>Starting from the taskbar, and what the controller's buttons do.</summary>
public sealed class StartingTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public void The_taskbar_menu_and_sofaside_understand_each_other()
    {
        var game = Guid.NewGuid();

        Assert.Equal(new StartRequest(game, false), StartRequest.From(StartRequest.OptionToPlay(game).Split(' ')));
        Assert.Equal(new StartRequest(null, true), StartRequest.From([StartRequest.CouchOption]));
        Assert.Equal(new StartRequest(null, false), StartRequest.From(["--play", "nonsense"]));
    }

    [Fact]
    public async Task A_second_sofaside_hands_its_options_to_the_first()
    {
        var name = "sofaside-test-" + Guid.NewGuid().ToString("N");
        using var first = new SingleInstance(name);
        using var second = new SingleInstance(name);
        var received = new TaskCompletionSource<string[]>();
        _ = first.ListenAsync(received.SetResult);

        Assert.True(first.IsFirst);
        Assert.False(second.IsFirst);
        Assert.True(await Task.Run(() => second.TryHandOver(["--couch"])));
        Assert.Equal(["--couch"], await received.Task.WaitAsync(TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void The_taskbar_menu_offers_installed_games_played_last()
    {
        var now = DateTimeOffset.Now;
        _app.Add(
            StoreId.Steam,
            TestApp.Found("Old") with { LastPlayed = now.AddDays(-9) },
            TestApp.Found("New") with { LastPlayed = now },
            TestApp.Found("Gone", isInstalled: false) with { LastPlayed = now },
            TestApp.Found("Never"));

        Assert.Equal(["New", "Old"], TaskbarShortcuts.Choose(_app.Services.Library.Entries).Select(game => game.Name));
    }

    [Fact]
    public void Starting_with_a_game_opens_its_page_and_a_missing_one_is_explained()
    {
        // An uninstalled game added by hand has nothing to start, so the test starts nothing either.
        _app.Add(StoreId.Manual, TestApp.Found("Portal", isInstalled: false));
        var shell = new ShellViewModel(_app.Services);
        var messages = new List<string>();
        shell.MessageShown += (_, message) => messages.Add(message);

        shell.Start(new StartRequest(Guid.NewGuid(), false));
        Assert.IsType<HomeViewModel>(shell.Page);
        shell.Start(new StartRequest(_app.Find("Portal").Id, false));

        Assert.IsType<GameViewModel>(shell.Page);
        Assert.Equal(
            ["That game isn't in your library any more.", "Portal has to be installed by hand."], messages);
    }

    [Fact]
    public void Couch_mode_starts_from_the_taskbar_and_ends_with_the_menu_button()
    {
        var shell = new ShellViewModel(_app.Services);

        shell.Start(new StartRequest(null, true));
        Assert.True(shell.IsCouchMode);
        shell.Start(new StartRequest(null, false));
        Assert.True(shell.IsCouchMode);
        Assert.True(ControllerCommands.Run(shell, GamepadButtons.Menu));
        Assert.False(shell.IsCouchMode);
    }

    [Fact]
    public void With_a_picture_open_the_controller_turns_pictures_instead_of_pages()
    {
        var shell = new ShellViewModel(_app.Services);
        Assert.False(ControllerCommands.Run(shell, GamepadButtons.Right));
        shell.ShowScreenshots(["a", "b"], 0);

        Assert.True(ControllerCommands.Run(shell, GamepadButtons.Right));
        Assert.Equal("b", shell.Viewer!.Address);
        Assert.True(ControllerCommands.Run(shell, GamepadButtons.A));
        ControllerCommands.Run(shell, GamepadButtons.B);
        Assert.Null(shell.Viewer);

        ControllerCommands.Run(shell, GamepadButtons.RightShoulder);
        Assert.IsType<LibraryViewModel>(shell.Page);
    }
}
