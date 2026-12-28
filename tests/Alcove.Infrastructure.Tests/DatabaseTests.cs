using Alcove.Core;
using Alcove.Core.Games;
using Alcove.Core.Hours;
using Alcove.Core.Ordering;
using Alcove.Core.Stores;
using Alcove.Infrastructure.Database;

namespace Alcove.Infrastructure.Tests;

public sealed class DatabaseTests : IDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);
    private readonly TemporaryFolder _folder = new();
    private readonly AlcoveDatabase _database;

    public DatabaseTests() => _database = new AlcoveDatabase(_folder.File("alcove.db"));

    public void Dispose() => _folder.Dispose();

    [Fact]
    public void A_library_reads_back_exactly_as_it_was_saved()
    {
        var details = new GameDetails { Genres = ["RPG"], Released = new DateOnly(2015, 5, 19), CriticScore = 92 };
        var found = new FoundGame
        {
            StoreGameId = "1207664663",
            Name = "The Witcher 3",
            IsInstalled = true,
            InstallFolder = @"E:\GOG\Witcher 3",
            Launch = new LaunchTarget(@"E:\GOG\Witcher 3\w3.exe", "-skip"),
            Played = TimeSpan.FromHours(73),
            LastPlayed = Now,
            Details = details,
            Artwork = new Artwork("cover.jpg"),
        };
        var library = OpenLibrary();
        library.Apply(new StoreScan(StoreId.Gog, [found]));

        var before = library.Entries[0];
        var after = OpenLibrary().Entries[0];

        Assert.Equal(before.Played, after.Played);
        Assert.Equal(before.LastPlayed, after.LastPlayed);
        Assert.Equal(before.Game.Id, after.Game.Id);
        Assert.Equal(before.Game.Launch, after.Game.Launch);
        Assert.Equal(before.Game.Artwork, after.Game.Artwork);
        Assert.Equal(details.Genres, after.Game.Details.Genres);
        Assert.Equal(details.Released, after.Game.Details.Released);
    }

    [Fact]
    public void Both_orders_are_kept()
    {
        var library = OpenLibrary();
        library.Apply(new StoreScan(StoreId.Steam, [Found("A"), Found("B")]));
        library.Apply(new StoreScan(StoreId.Gog, [Found("C")]));
        var steam = library.InOrder(StoreId.Steam, LibrarySort.MyOrder).Select(e => e.Game.Id).Reverse().ToList();
        library.SetGameOrder(StoreId.Steam, steam);
        library.SetStoreOrder([StoreId.Gog, StoreId.Steam]);

        var reopened = OpenLibrary();

        Assert.Equal([StoreId.Gog, StoreId.Steam], reopened.Stores());
        Assert.Equal(steam, reopened.InOrder(StoreId.Steam, LibrarySort.MyOrder).Select(e => e.Game.Id));
    }

    [Fact]
    public void A_session_that_grows_is_stored_once()
    {
        var log = new SessionLog(_database);
        var session = new PlaySession(Guid.NewGuid(), Guid.NewGuid(), Now, Now.AddMinutes(5), TimeSpan.FromMinutes(5));
        log.Save([session]);
        log.Save([session with { EndedAt = Now.AddMinutes(9), Played = TimeSpan.FromMinutes(9) }]);

        Assert.Equal(TimeSpan.FromMinutes(9), log.LoadCountedTime()[session.GameId].Played);
        Assert.Single(log.LoadSessions(session.GameId, Now.AddDays(-1)));
    }

    [Fact]
    public void Playing_goes_stale_when_the_helper_stops_reporting()
    {
        var log = new SessionLog(_database);
        var game = Guid.NewGuid();
        log.ReportPlaying([game], Now);

        Assert.Contains(game, log.LoadPlaying(Now.AddSeconds(30)));
        Assert.Empty(log.LoadPlaying(Now.AddMinutes(5)));
    }

    [Fact]
    public async Task The_app_and_the_helper_can_write_at_the_same_time()
    {
        var helper = new SessionLog(new AlcoveDatabase(_database.FilePath));
        var app = new SettingsStorage(_database);
        var game = Guid.NewGuid();

        await Task.WhenAll(
            Task.Run(() => Repeat(i => helper.Save([NewSession(game, i)]))),
            Task.Run(() => Repeat(i => app.Save(new Settings { CoverWidth = i }))));

        Assert.Equal(100, helper.LoadSessions(game, DateTimeOffset.UnixEpoch).Count);
        Assert.Equal(99, app.Load().CoverWidth);
    }

    [Fact]
    public void Settings_that_no_longer_exist_do_no_harm()
    {
        using (var connection = _database.Open())
        using (var save = connection.CreateCommand())
        {
            save.CommandText = """
                INSERT INTO settings (id, content)
                VALUES (1, '{ "ShowInDiscord": true, "StartSteamEarly": true, "InstalledOnly": true }')
                """;
            save.ExecuteNonQuery();
        }

        Assert.True(new SettingsStorage(_database).Load().InstalledOnly);
    }

    [Fact]
    public void Settings_start_with_the_defaults_and_are_remembered()
    {
        var storage = new SettingsStorage(_database);
        Assert.Equivalent(Settings.ForFirstStart, storage.Load());

        var changed = new Settings { InstalledOnly = true, Window = new WindowPlacement(1, 2, 3, 4, true) };
        storage.Save(changed);

        Assert.Equivalent(changed, new SettingsStorage(new AlcoveDatabase(_database.FilePath)).Load());
    }

    [Fact]
    public void One_backup_is_made_per_day_and_a_week_is_kept()
    {
        var backups = new Backups(_database, _folder.File("backups"));
        var day = new DateOnly(2026, 12, 1);
        for (var i = 0; i < 10; i++)
        {
            backups.KeepDaily(day.AddDays(i));
            backups.KeepDaily(day.AddDays(i));
        }

        var files = Directory.GetFiles(backups.Folder).Select(Path.GetFileName).Order().ToList();
        Assert.Equal(7, files.Count);
        Assert.Equal("alcove-2026-12-04.db", files[0]);
    }

    [Fact]
    public void A_backup_opens_as_a_working_library()
    {
        OpenLibrary().Apply(new StoreScan(StoreId.Steam, [Found("A")]));
        var backups = new Backups(_database, _folder.File("backups"));
        backups.KeepDaily(new DateOnly(2026, 12, 27));

        var copy = new AlcoveDatabase(Directory.GetFiles(backups.Folder).Single());

        Assert.Single(new Library(new LibraryStorage(copy), new SessionLog(copy)).Entries);
    }

    [Fact]
    public async Task A_backup_can_be_made_while_the_helper_is_writing()
    {
        var library = OpenLibrary();
        library.Apply(new StoreScan(StoreId.Steam, [Found("A")]));
        var game = library.Entries[0].Game.Id;
        var backups = new Backups(_database, _folder.File("backups"));
        using var finished = new CancellationTokenSource();
        var writing = Task.Run(() =>
        {
            for (var minute = 0; !finished.IsCancellationRequested; minute++)
            {
                new SessionLog(_database).Save([NewSession(game, minute)]);
            }
        });

        for (var day = 1; day <= 28; day++)
        {
            backups.KeepDaily(new DateOnly(2026, 2, day));
        }

        await finished.CancelAsync();
        await writing;
        Assert.Equal(7, Directory.GetFiles(backups.Folder).Length);
    }

    [Fact]
    public async Task Copying_a_whole_database_waits_for_the_helper()
    {
        var copy = _folder.File("copy.db");
        _database.CopyTo(copy);
        using var helper = _database.Open();
        var busy = helper.BeginTransaction();

        var replacing = Task.Run(() => _database.ReplaceWith(copy));
        await Task.WhenAny(replacing, Task.Delay(300));
        await busy.DisposeAsync();

        await replacing;
    }

    [Fact]
    public void A_restored_backup_replaces_the_library_and_keeps_what_was_there()
    {
        var library = OpenLibrary();
        library.Apply(new StoreScan(StoreId.Steam, [Found("Old")]));
        var backups = new Backups(_database, _folder.File("backups"));
        backups.KeepDaily(new DateOnly(2026, 1, 1));
        library.Apply(new StoreScan(StoreId.Steam, [Found("New")]));

        Assert.True(backups.TryRestoreAtNextStart(Path.Combine(backups.Folder, "alcove-2026-01-01.db")));
        Assert.Equal(2, OpenLibrary().Entries.Count);
        backups.FinishRestore();
        backups.FinishRestore();

        Assert.Equal("Old", Assert.Single(OpenLibrary().Entries).Game.Name);
        var replaced = new AlcoveDatabase(Path.Combine(backups.Folder, "before-restore.db"));
        Assert.Equal(2, new LibraryStorage(replaced).LoadGames().Count);
    }

    [Fact]
    public void A_file_that_isnt_a_library_is_refused()
    {
        var other = _folder.File("notes.db");
        File.WriteAllText(other, "just some text, long enough to not look like an empty database file");

        Assert.False(new Backups(_database, _folder.File("backups")).TryRestoreAtNextStart(other));
    }

    [Fact]
    public void Remembers_the_hours_at_the_start_of_each_year()
    {
        var marks = new YearMarks(_database);
        var game = Guid.NewGuid();
        Assert.Null(marks.Load(2027));

        marks.Save(2027, new Dictionary<Guid, TimeSpan> { [game] = TimeSpan.FromHours(3) });

        Assert.Equal(TimeSpan.FromHours(3), marks.Load(2027)?[game]);
        Assert.Null(marks.Load(2028));
    }

    [Fact]
    public void Finds_every_games_sessions_in_a_period()
    {
        var log = new SessionLog(_database);
        var early = NewSession(Guid.NewGuid(), 0);
        var late = NewSession(Guid.NewGuid(), 10);
        log.Save([early, late]);

        Assert.Equal([early], log.LoadSessions(early.StartedAt, late.StartedAt));
        Assert.Equal([early, late], log.LoadSessions(early.StartedAt, late.StartedAt.AddSeconds(1)));
    }

    private static FoundGame Found(string name) => new() { StoreGameId = name, Name = name, IsInstalled = true };

    private static PlaySession NewSession(Guid game, int minute) =>
        new(Guid.NewGuid(), game, Now.AddMinutes(minute), Now.AddMinutes(minute + 1), TimeSpan.FromMinutes(1));

    private static void Repeat(Action<int> action)
    {
        for (var i = 0; i < 100; i++)
        {
            action(i);
        }
    }

    private Library OpenLibrary()
    {
        var database = new AlcoveDatabase(_database.FilePath);
        return new Library(new LibraryStorage(database), new SessionLog(database));
    }
}
