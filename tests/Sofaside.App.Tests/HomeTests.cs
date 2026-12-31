using System.IO;
using Sofaside.App.Home;
using Sofaside.App.Playing;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Tests;

public sealed class HomeTests : IDisposable
{
    private readonly TestApp _app = new();

    public HomeTests() => _app.Add(
        StoreId.Steam,
        TestApp.Found("Portal", hours: 9) with { LastPlayed = DateTimeOffset.Now },
        TestApp.Found("Hades", hours: 40) with { LastPlayed = DateTimeOffset.Now.AddDays(-1) },
        TestApp.Found("Control", isInstalled: false));

    public void Dispose() => _app.Dispose();

    [Fact]
    public void The_banner_goes_round_in_both_directions()
    {
        var home = new HomeViewModel(_app.Services, _app);
        var first = home.Current;

        home.PreviousCommand.Execute(null);
        Assert.Same(home.Spotlights[^1], home.Current);
        home.NextCommand.Execute(null);

        Assert.Same(first, home.Current);
    }

    [Fact]
    public void The_banner_does_not_mix_up_all_hours_with_the_last_time()
    {
        var home = new HomeViewModel(_app.Services, _app);

        Assert.Equal("9 hours in total. Last played today.", home.Current!.History);
    }

    [Fact]
    public void The_banner_starts_with_what_was_played_last()
    {
        _app.Add(
            StoreId.Epic,
            TestApp.Found("Untouched"),
            TestApp.Found("Gone", isInstalled: false, hours: 3) with { LastPlayed = DateTimeOffset.Now });

        var home = new HomeViewModel(_app.Services, _app);

        Assert.Equal(["Portal", "Hades", "Gone", "Untouched"], home.Spotlights.Select(spotlight => spotlight.Name));
    }

    [Fact]
    public void The_game_being_played_takes_the_banner_and_can_be_ended()
    {
        _app.Services.Library.Update(_app.Find("Hades").Id, game => game with { InstallFolder = @"C:\Hades" });
        _app.Services.Library.Update(_app.Find("Control").Id, game => game with
        {
            InstallFolder = @"C:\Control",
            IsInstalled = true,
        });
        _app.Running.Add(new RunningProgram(2, @"C:\Control\idle.exe", DateTimeOffset.Now.AddHours(-3)));
        var home = new HomeViewModel(_app.Services, _app);
        Assert.Equal("Portal", home.Current!.Name);
        Assert.Null(home.Current.Play.OtherText);

        _app.Running.Add(new RunningProgram(1, @"C:\Hades\hades.exe", DateTimeOffset.Now.AddMinutes(-65)));
        _app.Services.Launcher.Refresh();
        home.Refresh();

        Assert.Equal("Hades", home.Current.Name);
        Assert.Equal("Playing for 1 h 5 min", home.Current.History);
        Assert.Equal("End game", home.Current.Play.OtherText);
        home.Current.Play.PressOtherCommand.Execute(null);
        Assert.Equal("End Hades?", _app.Asked!.Title);

        _app.Running.Clear();
        _app.Services.Launcher.Refresh();
        home.Refresh();
        Assert.Null(home.Current.Play.OtherText);
    }

    [Fact]
    public void The_banner_stays_put_from_pressing_play_until_the_game_closes()
    {
        // A Windows program that does nothing and closes at once stands in for the game.
        var program = new LaunchTarget(Path.Combine(Environment.SystemDirectory, "rundll32.exe"));
        var id = _app.Find("Portal").Id;
        _app.Services.Library.Update(id, game => game with { Launch = program, InstallFolder = @"C:\Portal" });
        var home = new HomeViewModel(_app.Services, _app);
        Assert.True(home.MayTurnByItself);

        home.Current!.Play.PressCommand.Execute(null);
        Assert.False(home.MayTurnByItself);

        _app.Running.Add(new RunningProgram(1, @"C:\Portal\portal.exe"));
        _app.Services.Launcher.Refresh();
        Assert.False(home.MayTurnByItself);

        _app.Running.Clear();
        _app.Services.Launcher.Refresh();
        Assert.True(home.MayTurnByItself);
    }

    [Fact]
    public async Task Installs_are_followed_from_start_to_finish()
    {
        var store = new FakeStore();
        var watcher = new InstallWatcher([store]);
        Assert.Equal(InstallChange.None, await watcher.RefreshAsync());

        store.Installs = [new InstallProgress("Control", 0.42, IsPaused: false)];
        Assert.Equal(InstallChange.Games, await watcher.RefreshAsync());
        Assert.Equal(0.42, watcher.Find(_app.Find("Control"))?.Fraction);
        Assert.Null(watcher.Find(_app.Find("Portal")));

        store.Installs = [new InstallProgress("Control", 0.5, IsPaused: false)];
        Assert.Equal(InstallChange.Progress, await watcher.RefreshAsync());
        Assert.Equal(InstallChange.None, await watcher.RefreshAsync());

        store.Installs = [];
        Assert.Equal(InstallChange.Games, await watcher.RefreshAsync());

        store.Installs = [new InstallProgress("Portal", null, false, InstallKind.UpdateNeeded)];
        Assert.Equal(InstallChange.Updates, await watcher.RefreshAsync());
        store.Installs = [new InstallProgress("Portal", 0.1, false, InstallKind.Update)];
        Assert.Equal(InstallChange.Updates, await watcher.RefreshAsync());
        store.Installs = [new InstallProgress("Portal", 0.2, false, InstallKind.Update)];
        Assert.Equal(InstallChange.Progress, await watcher.RefreshAsync());
    }

    private sealed class FakeStore : IReportsInstalls
    {
        public StoreId Id => StoreId.Steam;

        public IReadOnlyList<InstallProgress> Installs { get; set; } = [];

        public IReadOnlyList<InstallProgress> FindInstalls() => Installs;
    }
}
