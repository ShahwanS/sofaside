using System.Text;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.BattleNet;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Ubisoft;
using static Sofaside.Stores.Tests.StoreSamples;

namespace Sofaside.Stores.Tests;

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
        ], new PublishedVersions());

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

        var target = new GogStore(() => [], new PublishedVersions()).GetLaunchTarget(InstalledGame(StoreId.Gog, "1"));

        Assert.Equal(new LaunchTarget(program.Replace('/', '\\'), "-x", Path.Combine(_disk.Path, "bin")), target);
    }

    [Fact]
    public void Gog_falls_back_to_galaxy()
    {
        var target = new GogStore(() => [], new PublishedVersions()).GetLaunchTarget(InstalledGame(StoreId.Gog, "1"));

        Assert.Equal("goggalaxy://openGameView/1", target!.Path);
    }

    [Theory]
    [InlineData("50", true)]
    [InlineData("40", false)]
    [InlineData("100", true)]
    [InlineData("130", false)]
    [InlineData("200", false)]
    [InlineData("150", false)]
    [InlineData("999", false)]
    public async Task Gog_calls_a_version_old_only_when_it_is_sure(string installed, bool isOld)
    {
        _disk.Write("goggame-1.info", $$"""{ "gameId": "1", "buildId": "{{installed}}" }""");
        using var gog = new FakeStore().On("https://content-system.gog.com/products/1/os/windows/builds", """
            { "items": [
              { "build_id": "100", "branch": null, "public": true, "date_published": "2025-01-01T00:00:00+0000" },
              { "build_id": "40", "branch": "legacy", "public": true, "date_published": "2023-01-01T00:00:00+0000" },
              { "build_id": "200", "branch": null, "public": true, "date_published": "2026-01-01T00:00:00+0000" },
              { "build_id": "150", "branch": "beta", "public": true, "date_published": "2026-02-01T00:00:00+0000" }] }
            """);
        using var http = new HttpClient(gog);
        var versions = new PublishedVersions();
        var store = new GogStore(() => [Record("1", ("path", _disk.Path), ("gameID", "1"))], versions);
        Assert.Empty(store.FindInstalls());

        await new GogBuilds(http).FindVersionsAsync("1", versions, CancellationToken.None);

        Assert.Equal(isOld ? ["1"] : [], store.FindInstalls().Select(install => install.StoreGameId));
    }

    /// <summary>Two games the way Battle.net writes them down: one is up to date and the other isn't.</summary>
    [Fact]
    public void Battle_net_tells_which_games_are_out_of_date()
    {
        var file = Path.Combine(_disk.Path, "product.db");
        File.WriteAllBytes(file, [.. Product("prometheus", isUpToDate: true), .. Product("fen", isUpToDate: false)]);
        var store = new BattleNetStore(() => [], file);

        var needed = Assert.Single(store.FindInstalls());
        Assert.Equal(("Fen", InstallKind.UpdateNeeded), (needed.StoreGameId, needed.Kind));

        File.WriteAllText(file, "something else entirely");
        Assert.Empty(store.FindInstalls());

        static byte[] Product(string code, bool isUpToDate)
        {
            byte[] state = [0x08, 1, 0x10, 1, 0x18, isUpToDate ? (byte)1 : (byte)0];
            byte[] name = Encoding.UTF8.GetBytes(code);
            return Part(1, [.. Part(1, name), .. Part(4, Part(1, state))]);
        }

        static byte[] Part(int number, byte[] content) => [(byte)((number << 3) | 2), (byte)content.Length, .. content];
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

    private RegistryRecord Blizzard(string name, string code) => Record(
        name,
        ("DisplayName", name),
        ("InstallLocation", _disk.Path),
        ("UninstallString", $@"""C:\Battle.net\Agent\Blizzard Uninstaller.exe"" --lang=enUS --uid={code} --x"));

    private Game InstalledGame(StoreId store, string id) => InstalledIn(_disk.Path, store, id);
}
