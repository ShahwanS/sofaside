using System.IO;
using Sofaside.App.Playing;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Tests;

/// <summary>From the press of Play until the game runs, with an update in between.</summary>
public sealed class LaunchTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly StoppedClock _clock = new();
    private readonly FakeStore _store = new();
    private readonly InstallWatcher _installs;
    private readonly GameLauncher _launcher;
    private int _opened;
    private int _finished;

    public LaunchTests()
    {
        _app.Add(StoreId.Riot, TestApp.Found("League") with { InstallFolder = @"C:\League" });
        _installs = new InstallWatcher([_store]);
        var playing = new PlayingGames(_app.Services.Library, () => _app.Running);
        _launcher = new GameLauncher(
            [_store],
            _app.Services.Library,
            playing,
            new StartingGames(_clock),
            new GameEnder(playing, _app.Services.Log),
            _installs,
            _app.Services.OwnInstalls,
            _app.Services.Log)
        {
            OpensWith = _ => ++_opened > 0,
        };
        _launcher.NothingStarting += (_, _) => _finished++;
    }

    private Game Game => _app.Find("League");

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_game_is_started_again_once_its_update_is_done()
    {
        await Press();
        Assert.Equal(PlayState.Starting, await After(3, InstallKind.UpdateNeeded, isBefore: true));
        Assert.Equal(PlayState.Updating, await After(3, InstallKind.UpdateNeeded));
        Assert.Equal(PlayState.Updating, await After(3, InstallKind.Update));
        Assert.Equal(PlayState.Updating, await After(3600, InstallKind.Update));
        Assert.True(_launcher.CanCancel(Game));

        Assert.Equal(PlayState.Updating, await After(3));
        Assert.Equal(1, _opened);
        Assert.Equal(PlayState.Starting, await After(12));
        Assert.Equal(2, _opened);
        Assert.False(_launcher.CanCancel(Game));

        _app.Running.Add(new RunningProgram(1, @"C:\League\LeagueClient.exe"));
        Assert.Equal(PlayState.Playing, await After(3));
        Assert.Equal((2, 1), (_opened, _finished));
    }

    [Fact]
    public async Task A_game_that_opens_by_itself_after_the_update_is_not_started_twice()
    {
        await Press();
        await After(3, InstallKind.Update);
        await After(3);
        _app.Running.Add(new RunningProgram(1, @"C:\League\LeagueClient.exe"));

        Assert.Equal(PlayState.Playing, await After(30));
        Assert.Equal(1, _opened);
    }

    [Fact]
    public async Task A_store_that_remembers_is_not_asked_again()
    {
        _store.OpensGameAfterUpdate = true;
        await Press();
        await After(3, InstallKind.Update);
        Assert.False(_launcher.CanCancel(Game));

        Assert.Equal(PlayState.Starting, await After(3));
        Assert.Equal(PlayState.Ready, await After(100));
        Assert.Equal(1, _opened);
    }

    [Fact]
    public async Task A_store_that_opens_the_game_itself_shows_no_update_that_is_not_happening()
    {
        _store.OpensGameAfterUpdate = true;
        await Press();

        Assert.Equal(PlayState.Starting, await After(3, InstallKind.UpdateNeeded));
        Assert.True(_launcher.NeedsUpdate(Game));
        Assert.Equal(PlayState.Ready, await After(100, InstallKind.UpdateNeeded));
    }

    [Fact]
    public async Task A_cancelled_start_leaves_the_update_alone()
    {
        await Press();
        await After(3, InstallKind.Update);

        _launcher.Cancel(Game);
        Assert.Equal(PlayState.Updating, _launcher.StateOf(Game));
        Assert.False(_launcher.CanCancel(Game));
        Assert.Equal(PlayState.Ready, await After(30));
        await After(30);

        Assert.Equal((1, 0), (_opened, _finished));
    }

    [Fact]
    public async Task Waiting_ends_when_nothing_happens()
    {
        await Press();
        Assert.Equal(PlayState.Starting, await After(80));
        Assert.Equal(PlayState.Ready, await After(20));

        await Press();
        Assert.Equal(PlayState.Updating, await After(3, InstallKind.UpdateNeeded));
        Assert.Equal(PlayState.Updating, await After(500, InstallKind.UpdateNeeded));
        Assert.Equal(PlayState.Ready, await After(500, InstallKind.UpdateNeeded));
        Assert.Equal((2, 2), (_opened, _finished));
    }

    private async Task Press()
    {
        await _installs.RefreshAsync();
        Assert.Null(_launcher.PlayOrInstall(Game));
    }

    /// <param name="seconds">How long after the last look.</param>
    /// <param name="kind">What the store is doing by then.</param>
    /// <param name="isBefore">Asks before the launcher has looked.</param>
    private async Task<PlayState> After(int seconds, InstallKind? kind = null, bool isBefore = false)
    {
        _clock.Now += TimeSpan.FromSeconds(seconds);
        _store.Installs = kind is { } now ? [new InstallProgress("League", null, false, now)] : [];
        await _installs.RefreshAsync();
        if (!isBefore)
        {
            _launcher.Refresh();
        }

        return _launcher.StateOf(Game);
    }

    private sealed class StoppedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FakeStore : IGameStore, IReportsInstalls
    {
        public StoreId Id => StoreId.Riot;

        public string DisplayName => "Riot Games";

        public bool OpensGameAfterUpdate { get; set; }

        public IReadOnlyList<InstallProgress> Installs { get; set; } = [];

        public StoreScan? Scan(CancellationToken cancellation) => null;

        public LaunchTarget? GetLaunchTarget(Game game) => new(@"C:\Riot\client.exe");

        public LaunchTarget? GetInstallTarget(Game game) => null;

        public IReadOnlyList<InstallProgress> FindInstalls() => Installs;
    }
}
