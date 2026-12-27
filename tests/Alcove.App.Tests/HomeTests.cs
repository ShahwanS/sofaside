using Alcove.App.Home;
using Alcove.App.Playing;
using Alcove.Core.Games;
using Alcove.Core.Stores;

namespace Alcove.App.Tests;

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
        Assert.Single(home.Spotlights, spotlight => spotlight.IsSelected);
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
    }

    private sealed class FakeStore : IReportsInstalls
    {
        public StoreId Id => StoreId.Steam;

        public IReadOnlyList<InstallProgress> Installs { get; set; } = [];

        public IReadOnlyList<InstallProgress> FindInstalls() => Installs;
    }
}
