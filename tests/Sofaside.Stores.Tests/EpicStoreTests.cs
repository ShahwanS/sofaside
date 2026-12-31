using System.Text;
using Sofaside.Core.Stores;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Tests;

public sealed class EpicStoreTests : IDisposable
{
    private readonly TemporaryFolder _data = new();
    private readonly PublishedVersions _versions = new();

    public void Dispose() => _data.Dispose();

    [Fact]
    public void Joins_installed_games_with_their_catalogue_artwork()
    {
        WriteManifest("Calluna", "Calluna", "Control");
        WriteCatalogue("""
            [{ "title": "Control", "categories": [{ "path": "games" }, { "path": "applications" }],
               "releaseInfo": [{ "appId": "Calluna" }], "mainGameItem": { "id": "", "namespace": "" },
               "keyImages": [{ "type": "DieselGameBoxTall", "url": "https://example.test/tall.jpg" }] }]
            """);

        var game = Assert.Single(Scan().Games);

        Assert.True(game.IsInstalled);
        Assert.Equal("https://example.test/tall.jpg", game.Artwork.Cover);
    }

    [Fact]
    public void Lists_catalogue_games_as_not_installed_and_leaves_out_add_ons_and_engines()
    {
        Directory.CreateDirectory(Path.Combine(_data.Path, "Manifests"));
        WriteCatalogue("""
            [{ "title": "Control", "categories": [{ "path": "games" }, { "path": "applications" }],
               "releaseInfo": [{ "appId": "Calluna" }] },
             { "title": "Extra", "categories": [{ "path": "games" }, { "path": "applications" }],
               "releaseInfo": [{ "appId": "Extra" }], "mainGameItem": { "id": "abc" } },
             { "title": "Unreal Engine", "categories": [{ "path": "engines" }],
               "releaseInfo": [{ "appId": "UE" }] }]
            """);

        var game = Assert.Single(Scan().Games);

        Assert.Equal("Control", game.Name);
        Assert.False(game.IsInstalled);
    }

    [Fact]
    public void Leaves_out_installed_add_ons()
    {
        WriteManifest("Extra", "Calluna", "Control: The Extra");

        Assert.Empty(Scan().Games);
    }

    [Fact]
    public void A_damaged_catalogue_does_not_hide_installed_games()
    {
        WriteManifest("Calluna", "Calluna", "Control");
        _data.Write("Catalog/catcache.bin", "not base64 at all!");

        Assert.Single(Scan().Games);
    }

    [Fact]
    public void Reports_nothing_when_the_launcher_is_missing() =>
        Assert.Null(new EpicStore(Path.Combine(_data.Path, "nowhere"), _versions).Scan(CancellationToken.None));

    [Fact]
    public void An_update_is_needed_only_when_epic_has_another_version()
    {
        WriteManifest("Calluna", "Calluna", "Control");
        WriteManifest("Fortnite", "Fortnite", "Fortnite");
        var store = new EpicStore(_data.Path, _versions);
        Assert.Empty(store.FindInstalls());

        _versions.Set("Fortnite", installed => installed != "1.0");
        Assert.Empty(store.FindInstalls());

        _versions.Set("Calluna", installed => installed != "1.1");
        Assert.Equal(
            new InstallProgress("Calluna", null, IsPaused: false, InstallKind.UpdateNeeded),
            Assert.Single(store.FindInstalls()));
    }

    private void WriteManifest(string id, string mainGame, string name) => _data.Write($"Manifests/{id}.item", $$"""
        { "AppName": "{{id}}", "MainGameAppName": "{{mainGame}}", "DisplayName": "{{name}}",
          "InstallLocation": "E:\\Games\\{{id}}", "bIsIncompleteInstall": false,
          "AppVersionString": "1.0" }
        """);

    private void WriteCatalogue(string json) =>
        _data.Write("Catalog/catcache.bin", Convert.ToBase64String(Encoding.UTF8.GetBytes(json)));

    private StoreScan Scan() => new EpicStore(_data.Path, _versions).Scan(CancellationToken.None)!;
}
