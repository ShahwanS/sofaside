using Sofaside.Core.Games;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Riot;
using static Sofaside.Stores.Tests.StoreSamples;

namespace Sofaside.Stores.Tests;

public sealed class RiotTests : IDisposable
{
    private readonly TemporaryFolder _disk = new();

    public void Dispose() => _disk.Dispose();

    [Fact]
    public void Leagues_hours_come_from_the_logs_of_its_matches()
    {
        WriteMatch("2026-12-25T14-00-00", new DateTime(2026, 12, 25, 14, 30, 0));
        WriteMatch("2026-12-26T15-00-00", new DateTime(2026, 12, 26, 15, 45, 0));
        WriteMatch("2026-12-26T18-00-00", new DateTime(2026, 12, 28, 9, 0, 0));
        WriteMatch("something else", new DateTime(2026, 12, 27, 9, 0, 0));

        var game = Assert.Single(Scan(League()).Games);

        Assert.Equal(TimeSpan.FromMinutes(75), game.Played);
        Assert.Equal(new DateTime(2026, 12, 26, 15, 45, 0), game.LastPlayed?.LocalDateTime);
    }

    [Fact]
    public void Without_logs_nothing_is_claimed() => Assert.Null(Assert.Single(Scan(League()).Games).Played);

    [Theory]
    [InlineData("league_of_legends.live", "league_of_legends")]
    [InlineData("teamfighttactics.live", "tft")]
    public async Task Pictures_come_from_gogs_public_list(string id, string name)
    {
        var gog = new FakeStore().On("https://gamesdb.gog.com/platforms/riot/external_releases/" + name, """
            { "game": { "summary": { "*": "Two teams." },
              "vertical_cover": { "url_format": "https://e.test/a{formatter}.{ext}" } } }
            """);
        using var http = new HttpClient(gog);
        var database = new GamesDatabase(http, _disk.Path);
        var game = InstalledIn(_disk.Path, StoreId.Riot, id);

        for (var time = 0; time < 2; time++)
        {
            var found = await database.FindAsync("riot", RiotStore.NameInDatabase(game), CancellationToken.None);
            Assert.Equal("https://e.test/a_glx_vertical_cover.jpg", found?.Artwork.Cover);
            Assert.Equal("Two teams.", found?.Details.Description);
        }

        Assert.Null(Assert.Single(gog.Asked).Token);
    }

    private RiotStore League() => new(() =>
    [
        Record(
            "Riot Game league_of_legends.live",
            ("DisplayName", "League of Legends"),
            ("InstallLocation", _disk.Path),
            ("UninstallString", @"""C:\r.exe"" --uninstall-product=league_of_legends --uninstall-patchline=live")),
    ]);

    private void WriteMatch(string name, DateTime end) =>
        File.SetLastWriteTime(_disk.Write($@"Logs\GameLogs\{name}\{name}_r3dlog.txt"), end);
}
