using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Steam;

namespace Sofaside.Stores.Tests;

public sealed class SteamStoreTests : IDisposable
{
    private readonly TemporaryFolder _steam = new();
    private readonly TemporaryFolder _otherDrive = new();

    public SteamStoreTests()
    {
        _steam.Write("steamapps/libraryfolders.vdf", $$"""
            "libraryfolders"
            {
                "0" { "path" "{{Escape(_steam.Path)}}" }
                "1" { "path" "{{Escape(_otherDrive.Path)}}" }
            }
            """);
    }

    public void Dispose()
    {
        _steam.Dispose();
        _otherDrive.Dispose();
    }

    [Fact]
    public void Finds_games_in_every_library_folder()
    {
        WriteManifest(_steam, "1145360", "Hades", 4);
        WriteManifest(_otherDrive, "620", "Portal 2", 4);

        Assert.Equal(["Hades", "Portal 2"], Scan().Games.Select(game => game.Name).Order());
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(518, true)] // Installed, with an update waiting.
    [InlineData(1026, false)] // Still downloading.
    public void Knows_whether_a_game_is_really_installed(int stateFlags, bool expected)
    {
        WriteManifest(_steam, "1", "Game", stateFlags);

        Assert.Equal(expected, Assert.Single(Scan().Games).IsInstalled);
    }

    [Theory]
    [InlineData(1026, 0.5, false, InstallKind.Install)]
    [InlineData(1538, 0.5, true, InstallKind.Install)] // Paused.
    [InlineData(2, null, false, null)] // Not started yet.
    [InlineData(4, null, false, null)]
    [InlineData(6, null, false, InstallKind.UpdateNeeded)]
    [InlineData(1030, 0.5, false, InstallKind.Update)]
    [InlineData(1542, null, false, InstallKind.UpdateNeeded)] // An update that was paused.
    public void Reports_how_far_an_install_or_update_is(
        int stateFlags, double? expected, bool isPaused, InstallKind? kind)
    {
        _steam.Write("steamapps/appmanifest_1.acf", $$"""
            "AppState" { "appid" "1" "name" "Game" "StateFlags" "{{stateFlags}}"
                "BytesToDownload" "100" "BytesDownloaded" "100" "BytesToStage" "300" "BytesStaged" "100" }
            """);

        var install = new SteamStore(_steam.Path).FindInstalls().SingleOrDefault();

        Assert.Equal(expected, install?.Fraction);
        Assert.Equal(isPaused, install?.IsPaused ?? false);
        Assert.Equal(kind, install?.Kind);
    }

    [Fact]
    public void Starts_a_game_without_opening_the_steam_window()
    {
        WriteManifest(_steam, "620", "Portal 2", 4);
        var game = new Game { Id = Guid.NewGuid(), Store = StoreId.Steam, StoreGameId = "620", Name = "Portal 2" };
        Assert.True(new SteamStore(_steam.Path).GetLaunchTarget(game)!.IsLink);

        var program = _steam.Write("steam.exe");
        var target = new SteamStore(_steam.Path).GetLaunchTarget(game)!;

        Assert.Equal(Path.GetFullPath(program), Path.GetFullPath(target.Path));
        Assert.Equal("-silent steam://rungameid/620", target.Arguments);
    }

    [Fact]
    public void Skips_shared_components_and_damaged_manifests()
    {
        WriteManifest(_steam, "228980", "Steamworks Common Redistributables", 4);
        _steam.Write("steamapps/appmanifest_5.acf", "\"AppState\" { \"appid\" \"5\"");

        Assert.Empty(Scan().Games);
    }

    [Fact]
    public void Reads_play_time_of_the_account_that_signed_in_last()
    {
        WriteManifest(_steam, "1145360", "Hades", 4);
        _steam.Write("config/loginusers.vdf", """
            "users"
            {
                "76561197960265729" { "MostRecent" "0" "Timestamp" "99" }
                "76561197960265730" { "MostRecent" "1" "Timestamp" "50" }
            }
            """);
        WritePlayTime(account: 1, minutes: 5);
        WritePlayTime(account: 2, minutes: 600);

        var scan = Scan();

        Assert.Equal(TimeSpan.FromHours(10), scan.Games[0].Played);
        Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1766851200), scan.Games[0].LastPlayed);
        Assert.True(scan.PlayRecords.ContainsKey("1145360"));
    }

    [Fact]
    public void Uses_artwork_steam_already_downloaded_wherever_it_put_it()
    {
        WriteManifest(_steam, "1", "Old layout", 4);
        WriteManifest(_steam, "2", "New layout", 4);
        var flat = _steam.Write("appcache/librarycache/1/library_600x900.jpg");
        var nested = _steam.Write("appcache/librarycache/2/abc123/library_capsule.jpg");

        var covers = Scan().Games
            .OrderBy(game => game.StoreGameId)
            .Select(game => Path.GetFullPath(game.Artwork.Cover!));

        Assert.Equal([Path.GetFullPath(flat), Path.GetFullPath(nested)], covers);
    }

    [Fact]
    public void Reports_nothing_when_steam_is_not_installed() =>
        Assert.Null(new SteamStore(null).Scan(CancellationToken.None));

    private static string Escape(string path) => path.Replace(@"\", @"\\", StringComparison.Ordinal);

    private static void WriteManifest(TemporaryFolder library, string id, string name, int stateFlags) =>
        library.Write($"steamapps/appmanifest_{id}.acf", $$"""
            "AppState"
            {
                "appid" "{{id}}"
                "name" "{{name}}"
                "StateFlags" "{{stateFlags}}"
                "installdir" "{{name}}"
            }
            """);

    private void WritePlayTime(int account, int minutes) =>
        _steam.Write($"userdata/{account}/config/localconfig.vdf", $$"""
            "UserLocalConfigStore" { "Software" { "Valve" { "Steam" { "apps" {
                "1145360" { "LastPlayed" "1766851200" "Playtime" "{{minutes}}" }
            } } } } }
            """);

    private StoreScan Scan() => new SteamStore(_steam.Path).Scan(CancellationToken.None)!;
}
