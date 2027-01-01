using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Ea;
using Sofaside.Stores.Itch;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Riot;
using Sofaside.Stores.Rockstar;
using Sofaside.Stores.Xbox;
using static Sofaside.Stores.Tests.StoreSamples;

namespace Sofaside.Stores.Tests;

/// <summary>Stores whose launchers don't say on this PC that a game needs an update.</summary>
public sealed class NewerVersionTests : IDisposable
{
    private const string RiotList = "https://clientconfig.rpg.riotgames.com/api/v1/config/public?namespace=";
    private static readonly DateTime Update = new(2026, 10, 15, 0, 0, 0, DateTimeKind.Utc);
    private readonly TemporaryFolder _disk = new();
    private readonly PublishedVersions _versions = new();

    public void Dispose() => _disk.Dispose();

    [Theory]
    [InlineData("https://riot.test/old.manifest", true)]
    [InlineData("https://riot.test/eu.manifest", false)]
    [InlineData("https://riot.test/na.manifest", false)]
    public async Task Riot_knows_newer_versions_than_its_client_noted(string installed, bool isOld)
    {
        _disk.Write("Metadata/valorant.live/valorant.live.ok", installed + "\nen_US\neu\n");
        using var riot = new FakeStore().On(
            RiotList + "keystone.products.valorant.patchlines",
            """
            { "keystone.products.valorant.patchlines.live": { "platforms": { "win": { "configurations": [
              { "id": "na", "patch_url": "https://riot.test/na.manifest", "patch_artifacts": [] },
              { "id": "eu", "patch_url": "", "patch_artifacts": [
                { "patch_url": "https://riot.test/eu.manifest" }] }] } } } }
            """);
        using var http = new HttpClient(riot);
        var store = new RiotStore(
            () => [Uninstalls(@"""r.exe"" --uninstall-product=valorant --uninstall-patchline=live")],
            new RiotUpdates(Path.Combine(_disk.Path, "Metadata"), _disk.Path, TimeProvider.System),
            _versions);

        await new RiotBuilds(http).FindVersionsAsync("valorant.live", _versions, CancellationToken.None);

        AssertOld(isOld ? "valorant.live" : null, store);
    }

    [Fact]
    public async Task Riot_says_nothing_about_a_game_without_published_files()
    {
        using var riot = new FakeStore().On(
            RiotList + "keystone.products.lion.patchlines",
            """
            { "keystone.products.lion.patchlines.live": { "platforms": { "win": { "configurations": [
              { "patch_url": "", "patch_artifacts": [{ "type": "patchsieve", "patch_url": "" }] }] } } } }
            """);
        using var http = new HttpClient(riot);

        await new RiotBuilds(http).FindVersionsAsync("lion.live", _versions, CancellationToken.None);

        Assert.True(_versions.IsEmpty);
    }

    [Theory]
    [InlineData("1.4", true)]
    [InlineData("1.5", false)]
    public async Task Itch_compares_the_version_the_maker_gave_with_the_newest(string installed, bool isOld)
    {
        using var itch = new FakeStore().On(
            "https://itch.io/api/1/x/wharf/latest?game_id=7&channel_name=windows-64", """{ "latest": "1.5" }""");
        using var http = new HttpClient(itch);
        var store = new ItchStore(
            _disk.Write("butler.db"),
            (_, _) => [new Dictionary<string, string>
            {
                ["game"] = "7", ["channel"] = "windows-64", ["version"] = installed,
            }],
            _versions);

        await new ItchBuilds(http).FindVersionAsync(
            Assert.Single(store.FindBuilds()), _versions, CancellationToken.None);

        AssertOld(isOld ? "7" : null, store);
    }

    [Fact]
    public void Xbox_games_are_known_to_windows_by_their_number_in_the_store()
    {
        _disk.Write("MicrosoftGame.config", "<Game><StoreId>9NKX70BBCDRN</StoreId></Game>");
        var version = "Forza_1.0.0.0_x64__abc";
        var store = new XboxStore(() => [new WindowsPackage(version, "Forza", _disk.Path)], _versions);

        Assert.Equal(
            ("9NKX70BBCDRN", version),
            store.FindProduct(InstalledIn(_disk.Path, StoreId.Xbox, "Forza_abc")));

        _versions.Set("Forza_abc", installed => installed == "Forza_1.0.0.0_x64__abc");
        AssertOld("Forza_abc", store);
        version = "Forza_1.1.0.0_x64__abc";
        AssertOld(null, store);
    }

    [Fact]
    public void Ea_and_rockstar_games_need_an_update_that_came_after_their_last_change()
    {
        _disk.Write("ea/__Installer/installerdata.xml", """
            <DiPManifest><contentIDs><contentID>196485</contentID></contentIDs></DiPManifest>
            """);
        _disk.Write("rdr2/RDR2.exe");
        string ea = Path.Combine(_disk.Path, "ea"), rockstar = Path.Combine(_disk.Path, "rdr2");
        Assert.True(LastChange.Parse(LastChange.OfFolder(ea)!) > DateTimeOffset.Now.AddMinutes(-5));
        Assert.Null(LastChange.OfFolder(Path.Combine(_disk.Path, "gone")));

        IReportsInstalls[] stores =
        [
            new EaStore(() => [Record("{1}", ("InstallLocation", ea))], _versions),
            new RockstarStore(
                () => [Uninstalls(@"""Launcher.exe"" -enableFullMode -uninstall=rdr2", rockstar)],
                _versions),
        ];
        Assert.All(stores, store => AssertOld(null, store));
        foreach (var (folder, game) in new[] { (ea, "196485"), (rockstar, "rdr2") })
        {
            foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos().Append(new DirectoryInfo(folder)))
            {
                item.CreationTimeUtc = item.LastWriteTimeUtc = Update.AddDays(-1);
            }

            _versions.Set(game, changed => LastChange.Parse(changed) < Update);
        }

        AssertOld("196485", stores[0]);
        AssertOld("rdr2", stores[1]);

        // A replaced file can keep an old day, but not without leaving the new one on its folder.
        Directory.SetLastWriteTimeUtc(ea, Update.AddDays(1));
        AssertOld(null, stores[0]);
    }

    private static RegistryRecord Uninstalls(string command, string folder = "") =>
        Record("x", ("InstallLocation", folder), ("UninstallString", command));

    private static void AssertOld(string? game, IReportsInstalls store)
    {
        var found = store.FindInstalls();
        Assert.Equal(game is null ? [] : [game], found.Select(install => install.StoreGameId));
        Assert.All(found, install => Assert.Equal(InstallKind.UpdateNeeded, install.Kind));
    }
}
