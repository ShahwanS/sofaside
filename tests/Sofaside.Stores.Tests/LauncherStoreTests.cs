using Sofaside.Core.Games;
using Sofaside.Stores.Ea;
using Sofaside.Stores.Humble;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Riot;
using Sofaside.Stores.Rockstar;
using Sofaside.Stores.Xbox;
using static Sofaside.Stores.Tests.StoreSamples;

namespace Sofaside.Stores.Tests;

public sealed class LauncherStoreTests : IDisposable
{
    private readonly TemporaryFolder _disk = new();

    public void Dispose() => _disk.Dispose();

    [Fact]
    public void Ea_reads_the_description_in_the_games_folder()
    {
        var program = _disk.Write(@"Bin\game.exe");
        _disk.Write("__Installer/installerdata.xml", """
            <DiPManifest>
              <contentIDs><contentID>196485</contentID></contentIDs>
              <runtime>
                <launcher><filePath>[HKEY_LOCAL_MACHINE\EA\Dir]Bin\trial.exe</filePath><trial>1</trial></launcher>
                <launcher><filePath>[HKEY_LOCAL_MACHINE\EA\Dir]Bin\game.exe</filePath><trial>0</trial></launcher>
              </runtime>
            </DiPManifest>
            """);
        var store = new EaStore(() =>
        [
            Record("{1}", ("DisplayName", "Dead Space"), ("InstallLocation", _disk.Path)),
            Record("{2}", ("DisplayName", "EA app"), ("InstallLocation", _disk.Path + "-gone")),
        ],
        new PublishedVersions());

        var game = Assert.Single(Scan(store).Games);

        Assert.Equal(("196485", "Dead Space"), (game.StoreGameId, game.Name));
        Assert.Equal(program, store.GetLaunchTarget(InstalledIn(_disk.Path, StoreId.Ea, "196485"))!.Path);
    }

    [Fact]
    public void Riot_lists_its_games_but_not_its_client()
    {
        const string client = @"C:\Riot Client\RiotClientServices.exe";
        var store = new RiotStore(() =>
        [
            Record(
                "Riot Game valorant.live",
                ("DisplayName", "VALORANT"),
                ("InstallLocation", _disk.Path.Replace('\\', '/')),
                ("UninstallString", $"\"{client}\" --uninstall-product=valorant --uninstall-patchline=live")),
            Record(
                "Riot Game Riot_Client.",
                ("DisplayName", "Riot Client"),
                ("InstallLocation", _disk.Path),
                ("UninstallString", $"\"{client}\" --uninstall-product=Riot_Client --uninstall-patchline=")),
        ],
        new RiotUpdates(_disk.Path, _disk.Path, TimeProvider.System),
        new PublishedVersions());

        var game = Assert.Single(Scan(store).Games);

        Assert.Equal(("VALORANT", _disk.Path), (game.Name, game.InstallFolder));
        Assert.Equal(
            new LaunchTarget(client, "--launch-product=valorant --launch-patchline=live"),
            store.GetLaunchTarget(InstalledIn(_disk.Path, StoreId.Riot, game.StoreGameId)));
    }

    [Fact]
    public void Rockstar_starts_games_through_its_launcher()
    {
        var launcher = _disk.Write(@"Launcher.exe");
        var store = new RockstarStore(() =>
        [
            Rockstar("Rockstar Games Launcher", "uninstall.exe", "launcher"),
            Rockstar("Red Dead Redemption 2", "Launcher.exe", "rdr2"),
            Record("GTA VI_is1", ("DisplayName", "GTA VI"), ("UninstallString", @"""F:\GTA VI\unins000.exe""")),
        ],
        new PublishedVersions());

        var game = Assert.Single(Scan(store).Games);

        Assert.Equal(("rdr2", "Red Dead Redemption 2"), (game.StoreGameId, game.Name));
        Assert.Equal(
            new LaunchTarget(launcher, $"-launchTitleInFolder \"{_disk.Path}\""),
            store.GetLaunchTarget(InstalledIn(_disk.Path, StoreId.Rockstar, "rdr2")));

        Reading.RegistryRecord Rockstar(string name, string program, string title) => Record(
            name,
            ("DisplayName", name),
            ("InstallLocation", _disk.Path),
            ("UninstallString", $@"""C:\Launcher\{program}"" -enableFullMode -uninstall={title}"));
    }

    [Theory]
    [InlineData("Minecraft Launcher", "Minecraft Launcher")]
    [InlineData("ms-resource:Title", "Forza")]
    public void Xbox_lists_only_games_and_never_shows_a_reference_as_a_name(string title, string expected)
    {
        _disk.Write("Forza/Content/MicrosoftGame.config", $"""
            <Game><ShellVisuals DefaultDisplayName="{title}" /></Game>
            """);
        _disk.Write("Forza/Content/AppxManifest.xml", """
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10">
              <Applications><Application Id="Game" Executable="GameLaunchHelper.exe" /></Applications>
            </Package>
            """);
        var folder = Path.Combine(_disk.Path, "Forza", "Content");
        var store = new XboxStore(() =>
        [
            new WindowsPackage("Forza_1.0.0.0_x64__abc", "@{Forza?ms-resource://Title}", folder),
            new WindowsPackage("Calculator_1.0.0.0_x64__abc", "Calculator", _disk.Path),
        ],
        new PublishedVersions());

        var game = Assert.Single(Scan(store).Games);

        Assert.Equal(("Forza_abc", expected, folder), (game.StoreGameId, game.Name, game.InstallFolder));
        Assert.Equal(
            new LaunchTarget("explorer.exe", @"shell:AppsFolder\Forza_abc!Game"),
            store.GetLaunchTarget(InstalledIn(folder, StoreId.Xbox, "Forza_abc")));
    }

    [Fact]
    public void Xbox_follows_the_link_windows_keeps_to_the_games_real_folder()
    {
        _disk.Write("XboxGames/Forza/Content/MicrosoftGame.config", "<Game />");
        var real = Path.Combine(_disk.Path, "XboxGames", "Forza", "Content");
        var link = Path.Combine(_disk.Path, "WindowsApps");
        using (var command = System.Diagnostics.Process.Start("cmd", ["/c", "mklink", "/J", link, real]))
        {
            command.WaitForExit();
        }

        var game = Assert.Single(Scan(new XboxStore(() => [new("Forza_1_x64__abc", null, link)], new())).Games);
        Directory.Delete(link);

        Assert.Equal((real, "Forza"), (game.InstallFolder, game.Name));
    }

    [Fact]
    public void Humble_lists_what_its_app_installed()
    {
        var folder = _disk.Path.Replace(@"\", @"\\");
        var config = _disk.Write("config.json", $$"""
            { "game-collection-4": [
              { "machineName": "a", "gameName": "A", "status": "installed", "filePath": "{{folder}}" },
              { "machineName": "b", "gameName": "B", "status": "available" },
              { "machineName": "c", "gameName": "C", "status": "installed", "filePath": "{{folder}}\\gone" }] }
            """);
        var store = new HumbleStore(config);

        Assert.Equal(["A"], Scan(store).Games.Select(game => game.Name));
        Assert.Equal("humble://launch/a", store.GetLaunchTarget(InstalledIn(folder, StoreId.Humble, "a"))!.Path);
        Assert.Null(new HumbleStore(config + ".missing").Scan(CancellationToken.None));
    }
}
