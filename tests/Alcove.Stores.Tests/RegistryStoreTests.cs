using Alcove.Core.Games;
using Alcove.Core.Stores;
using Alcove.Stores.BattleNet;
using Alcove.Stores.Gog;
using Alcove.Stores.Reading;
using Alcove.Stores.Ubisoft;

namespace Alcove.Stores.Tests;

public sealed class RegistryStoreTests : IDisposable
{
    private readonly TemporaryFolder _disk = new();

    public void Dispose() => _disk.Dispose();

    [Fact]
    public void Gog_lists_games_without_their_add_ons_or_deleted_folders()
    {
        var store = new GogStore(() =>
        [
            Record("1", ("gameName", "Cyberpunk 2077"), ("path", _disk.Path), ("gameID", "1")),
            Record("2", ("gameName", "Phantom Liberty"), ("path", _disk.Path), ("dependsOn", "1")),
            Record("3", ("gameName", "Deleted"), ("path", Path.Combine(_disk.Path, "gone"))),
        ]);

        Assert.Equal("Cyberpunk 2077", Assert.Single(Scan(store).Games).Name);
    }

    [Fact]
    public void Gog_starts_the_game_itself_when_it_says_how()
    {
        var program = _disk.Write("bin/game.exe");
        _disk.Write("goggame-1.info", """
            { "playTasks": [{ "path": "settings.exe" },
                            { "isPrimary": true, "path": "bin\\game.exe", "arguments": "-x" }] }
            """);

        var target = new GogStore(() => []).GetLaunchTarget(InstalledGame(StoreId.Gog, "1"));

        Assert.Equal(new LaunchTarget(program.Replace('/', '\\'), "-x", Path.Combine(_disk.Path, "bin")), target);
    }

    [Fact]
    public void Gog_falls_back_to_galaxy()
    {
        var target = new GogStore(() => []).GetLaunchTarget(InstalledGame(StoreId.Gog, "1"));

        Assert.Equal("goggalaxy://openGameView/1", target!.Path);
    }

    [Fact]
    public void Ubisoft_takes_names_from_the_uninstall_list()
    {
        var store = new UbisoftStore(
            () => [Record("635", ("InstallDir", _disk.Path + "/"))],
            () => [Record("Uplay Install 635", ("DisplayName", "Rainbow Six Siege"))]);

        var game = Assert.Single(Scan(store).Games);

        Assert.Equal("Rainbow Six Siege", game.Name);
        Assert.Equal("uplay://launch/635/0", store.GetLaunchTarget(InstalledGame(StoreId.Ubisoft, "635"))!.Path);
    }

    [Fact]
    public void Battle_net_finds_games_and_starts_them_through_its_launcher()
    {
        var launcher = _disk.Write("Battle.net.exe");
        var store = new BattleNetStore(() =>
        [
            Blizzard("Battle.net", "battle.net"),
            Blizzard("Overwatch", "prometheus"),
            Record("Other", ("DisplayName", "Notepad"), ("UninstallString", "uninstall.exe")),
        ]);

        var game = Assert.Single(Scan(store).Games);

        Assert.Equal(("Overwatch", "Pro"), (game.Name, game.StoreGameId));
        Assert.Equal(
            new LaunchTarget(launcher, "--exec=\"launch Pro\""),
            store.GetLaunchTarget(InstalledGame(StoreId.BattleNet, "Pro")));
    }

    private static RegistryRecord Record(string name, params (string Key, string Value)[] values) =>
        new(name, values.ToDictionary(value => value.Key, value => value.Value, StringComparer.OrdinalIgnoreCase));

    private static StoreScan Scan(IGameStore store) => store.Scan(CancellationToken.None)!;

    private RegistryRecord Blizzard(string name, string code) => Record(
        name,
        ("DisplayName", name),
        ("InstallLocation", _disk.Path),
        ("UninstallString", $@"""C:\Battle.net\Agent\Blizzard Uninstaller.exe"" --lang=enUS --uid={code} --x"));

    private Game InstalledGame(StoreId store, string id) => new()
    {
        Id = Guid.NewGuid(),
        Store = store,
        StoreGameId = id,
        Name = "Game",
        IsInstalled = true,
        InstallFolder = _disk.Path,
    };
}
