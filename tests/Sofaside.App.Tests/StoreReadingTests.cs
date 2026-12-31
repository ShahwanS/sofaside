using System.IO;
using System.Net.Http;
using Microsoft.Data.Sqlite;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Database;
using Sofaside.Stores.Amazon;
using Sofaside.Stores.Itch;
using Sofaside.Stores.Manual;
using Sofaside.Stores.Steam;

namespace Sofaside.App.Tests;

public sealed class StoreReadingTests : IDisposable
{
    private readonly string _folder = Directory.CreateTempSubdirectory("sofaside-stores-").FullName;

    private string Database => Path.Combine(_folder, "store.db");

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    [Fact]
    public void Amazon_lists_installed_games()
    {
        Fill($"""
            create table DbSet (Id text, ProductTitle text, InstallDirectory text, Installed integer);
            insert into DbSet values ('a', 'Here', '{_folder}', 1), ('b', 'Removed', '{_folder}', 0),
                                     ('c', 'Folder gone', '{_folder}\gone', 1);
            """);

        var store = new AmazonStore(Database, OtherDatabase.Read);

        Assert.Equal(["Here"], store.Scan(CancellationToken.None)!.Games.Select(game => game.Name));
    }

    [Fact]
    public void Itch_lists_games_with_their_hours_and_covers()
    {
        Directory.CreateDirectory(Path.Combine(_folder, "celeste"));
        Fill($"""
            create table games (id integer, title text, classification text, cover_url text, still_cover_url text);
            create table caves (id text, game_id integer, install_location_id text, install_folder_name text,
                                custom_install_folder text, seconds_run integer, last_touched_at text);
            create table install_locations (id text, path text);
            insert into install_locations values ('main', '{_folder}');
            insert into games values (7, 'Celeste', 'game', 'https://img.itch.zone/c.png', ''),
                                     (8, 'Brushes', 'assets', '', '');
            insert into caves values ('x', 7, 'main', 'celeste', '', 3600, '2026-12-01T10:00:00Z'),
                                     ('y', 8, 'main', 'celeste', '', 0, null);
            """);

        var game = Assert.Single(new ItchStore(Database, OtherDatabase.Read).Scan(CancellationToken.None)!.Games);

        Assert.Equal(("7", "Celeste", TimeSpan.FromHours(1)), (game.StoreGameId, game.Name, game.Played));
        Assert.Equal("https://img.itch.zone/c.png", game.Artwork.Cover);
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 10, 0, 0, TimeSpan.Zero), game.LastPlayed);
    }

    [Fact]
    public async Task One_unreadable_database_does_not_stop_the_other_stores()
    {
        await File.WriteAllTextAsync(Database, "This is not a database, but long enough to look like a file.");
        var refresher = new LibraryRefresher(
            [new AmazonStore(Database, OtherDatabase.Read), new ManualStore()],
            new LogFile(Path.Combine(_folder, "test.log")));

        var results = await refresher.ReadAllAsync(CancellationToken.None);

        Assert.Equal([true, false], results.Select(result => result.Failed));
    }

    [Fact]
    public void A_game_that_two_stores_report_stays_with_the_first()
    {
        using var http = new HttpClient();
        var stores = KnownStores.Create(new SteamStore(null), new NewerVersions(http));
        var steam = Result(StoreId.Steam, Installed("Jedi", @"E:\Steam\Jedi"));
        var ea = Result(StoreId.Ea, Installed("Jedi", @"e:\steam\jedi\"), Installed("Dead Space", @"E:\EA\Dead Space"));

        var games = LibraryRefresher.WithoutRepeats([steam, ea]).Select(result => result.Scan!.Games.Count);

        Assert.Equal([1, 1], games);

        StoreResult Result(StoreId id, params FoundGame[] games) =>
            new(stores.Single(store => store.Id == id), new StoreScan(id, games), Failed: false);
    }

    private static FoundGame Installed(string name, string folder) =>
        TestApp.Found(name) with { InstallFolder = folder };

    private void Fill(string commands)
    {
        using var connection = new SqliteConnection($"Data Source={Database};Pooling=False");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = commands;
        command.ExecuteNonQuery();
    }
}
