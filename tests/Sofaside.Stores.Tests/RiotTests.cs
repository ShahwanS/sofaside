using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Riot;
using static Sofaside.Stores.Tests.StoreSamples;

namespace Sofaside.Stores.Tests;

public sealed class RiotTests : IDisposable
{
    private const string LogName = @"Logs\2026-12-31T14-00-00_1_Riot Client.log";
    private readonly TemporaryFolder _disk = new();
    private readonly StoppedClock _clock = new();
    private readonly PublishedVersions _versions = new();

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

    [Fact]
    public void An_update_is_followed_in_the_clients_log()
    {
        var store = League();
        Assert.Empty(store.FindInstalls());

        WriteNote(isNeeded: false);
        var log = _disk.Write(LogName, StatusLine("lion", "Updating", 50) + StatusLine("UpToDate", 0));
        Assert.Empty(store.FindInstalls());

        File.AppendAllText(log, StatusLine("OutOfDate", 0));
        Assert.Equal(InstallKind.UpdateNeeded, Assert.Single(store.FindInstalls()).Kind);

        File.AppendAllText(log, StatusLine("Updating", 0));
        Assert.Null(Assert.Single(store.FindInstalls()).Fraction);

        File.AppendAllText(log, StatusLine("Updating", 12.5) + "000002.1 half a li");
        var update = Assert.Single(store.FindInstalls());
        Assert.Equal((InstallKind.Update, 0.125), (update.Kind, update.Fraction));

        File.AppendAllText(log, "ne\n" + StatusLine("UpToDate", 0));
        Assert.Empty(store.FindInstalls());
    }

    [Fact]
    public void A_client_that_was_closed_halfway_is_not_updating()
    {
        var store = League();
        WriteNote(isNeeded: false);
        File.SetLastWriteTimeUtc(_disk.Write(LogName, StatusLine("Updating", 40)), _clock.Now.UtcDateTime);
        File.SetLastWriteTimeUtc(NotePath, _clock.Now.UtcDateTime.AddHours(-1));
        Assert.Equal(InstallKind.Update, Assert.Single(store.FindInstalls()).Kind);

        _clock.Now += TimeSpan.FromMinutes(5);

        Assert.Equal(InstallKind.UpdateNeeded, Assert.Single(store.FindInstalls()).Kind);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public void Without_a_log_the_clients_note_counts(bool isNeeded, int expected)
    {
        WriteNote(isNeeded);

        Assert.Equal(expected, League().FindInstalls().Count);
    }

    private string NotePath =>
        Path.Combine(_disk.Path, "Metadata", "league_of_legends.live", "league_of_legends.live.update-status.json");

    private void WriteNote(bool isNeeded)
    {
        _disk.Write(NotePath, $$"""
            { "productSessionId": "x", "status": { "updateAvailable": {{(isNeeded ? "true" : "false")}} } }
            """);
        File.SetLastWriteTimeUtc(NotePath, new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));
    }

    private static string StatusLine(string status, double progress) =>
        StatusLine("league_of_legends", status, progress);

    private static string StatusLine(string product, string status, double progress) =>
        FormattableString.Invariant(
            $"000001.861|   OKAY| patch-proxy: HandleProductPatchlineStatusUpdate: productId: {product}, ")
        + FormattableString.Invariant($"patchlineId: live, status: {status}, progress: {progress}\n");

    private RiotStore League() => new(() =>
    [
        Record(
            "Riot Game league_of_legends.live",
            ("DisplayName", "League of Legends"),
            ("InstallLocation", _disk.Path),
            ("UninstallString", @"""C:\r.exe"" --uninstall-product=league_of_legends --uninstall-patchline=live")),
    ],
    new RiotUpdates(Path.Combine(_disk.Path, "Metadata"), Path.Combine(_disk.Path, "Logs"), _clock),
    _versions);

    private void WriteMatch(string name, DateTime end) =>
        File.SetLastWriteTime(_disk.Write($@"Logs\GameLogs\{name}\{name}_r3dlog.txt"), end);

    private sealed class StoppedClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
