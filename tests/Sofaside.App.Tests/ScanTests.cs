using System.IO;
using Sofaside.Core.Games;
using Sofaside.Core.Ordering;
using Sofaside.Core.Stores;

namespace Sofaside.App.Tests;

public sealed class ScanTests : IDisposable
{
    private readonly TestApp _app = new();

    public void Dispose() => _app.Dispose();

    [Fact]
    public async Task A_scan_finds_new_games_and_keeps_what_is_the_users_own()
    {
        _app.Stores.Add(new FakeStore(StoreId.BattleNet, "Diablo IV", "Overwatch"));
        await _app.Services.Scan.ScanAsync();
        Assert.Contains("Found 2 new games.", _app.Services.Scan.Status, StringComparison.Ordinal);

        var (first, second) = (_app.Find("Diablo IV").Id, _app.Find("Overwatch").Id);
        var library = _app.Services.Library;
        library.SetGameOrder(StoreId.BattleNet, [second, first]);
        library.SetPlayed(first, TimeSpan.FromHours(12));
        library.Update(first, game => game with { Collections = ["Friends"] });
        library.Update(second, game => game with { IsHidden = true });

        await _app.Services.Scan.ScanAsync();

        Assert.Contains("Nothing new. You have 1 game.", _app.Services.Scan.Status, StringComparison.Ordinal);
        Assert.Equal(["Friends"], _app.Find("Diablo IV").Collections);
        Assert.Equal(TimeSpan.FromHours(12), library.Find(first)!.Played);
        Assert.Equal(second, Assert.Single(library.HiddenGames).Id);
        library.Update(second, game => game with { IsHidden = false });
        Assert.Equal(
            [second, first],
            library.InOrder(StoreId.BattleNet, LibrarySort.MyOrder).Select(entry => entry.Game.Id));
    }

    [Fact]
    public async Task A_scan_names_the_store_it_could_not_read()
    {
        _app.Stores.Add(new FakeStore(StoreId.BattleNet, "Diablo IV"));
        _app.Stores.Add(new FakeStore(StoreId.Ea));

        await _app.Services.Scan.ScanAsync();

        Assert.Equal("Found 1 new game. You have 1 game. Couldn't read ea.", _app.Services.Scan.Status);
    }

    /// <summary>Without games it acts like one that is broken.</summary>
    private sealed class FakeStore(StoreId id, params string[] games) : IGameStore
    {
        public StoreId Id => id;

        public string DisplayName => id.ToString();

        public StoreScan? Scan(CancellationToken cancellation) => games.Length > 0
            ? new StoreScan(id, games.Select(name => TestApp.Found(name)).ToList())
            : throw new IOException("Broken");

        public LaunchTarget? GetLaunchTarget(Game game) => null;

        public LaunchTarget? GetInstallTarget(Game game) => null;
    }
}
