using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Core.Ordering;
using Sofaside.Core.Stores;

namespace Sofaside.Core.Tests;

public class LibraryTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 20, 0, 0, TimeSpan.Zero);
    private readonly InMemoryStorage _storage = new();

    [Fact]
    public void A_new_scan_adds_its_games()
    {
        var library = LibraryWith(Installed("1", "Hades"));

        var entry = Assert.Single(library.Entries);
        Assert.Equal("Hades", entry.Game.Name);
        Assert.True(entry.Game.IsInstalled);
    }

    [Fact]
    public void Scanning_again_keeps_the_same_game_and_the_users_choices()
    {
        var library = LibraryWith(Installed("1", "Hades"));
        var id = library.Entries[0].Game.Id;
        library.Update(id, game => game with { IsFavourite = true });

        library.Apply(new StoreScan(StoreId.Steam, [Installed("1", "Hades")]));

        var game = Assert.Single(library.Entries).Game;
        Assert.Equal(id, game.Id);
        Assert.True(game.IsFavourite);
    }

    [Fact]
    public void Only_what_changed_is_saved()
    {
        var library = LibraryWith(Installed("1", "Hades"), Installed("2", "Portal"));
        Assert.Equal(["Hades", "Portal"], _storage.LastSaved);
        var before = library.Entries;

        library.Apply(new StoreScan(StoreId.Steam, [Installed("1", "Hades"), Installed("2", "Portal")]));
        Assert.Same(before, library.Entries);

        library.Update(before[1].Game.Id, game => game with { IsFavourite = true });
        Assert.Equal(["Portal"], _storage.LastSaved);
        Assert.Equal(2, new Library(_storage, _storage).Entries.Count);
    }

    [Fact]
    public void Extra_options_go_after_the_programs_own()
    {
        var target = new LaunchTarget(@"C:\game.exe", "-own");

        Assert.Equal("-own -windowed", target.With("-windowed").Arguments);
        Assert.Equal("-windowed", new LaunchTarget(@"C:\game.exe").With("-windowed").Arguments);
        Assert.Same(target, target.With(" "));
    }

    [Fact]
    public void A_game_missing_from_a_full_scan_is_kept_as_not_installed()
    {
        var library = LibraryWith(Installed("1", "Hades"), Installed("2", "Portal"));

        library.Apply(new StoreScan(StoreId.Steam, [Installed("1", "Hades")]));

        Assert.False(library.Entries.Single(e => e.Game.Name == "Portal").Game.IsInstalled);
    }

    [Fact]
    public void An_import_that_lists_only_some_games_uninstalls_nothing()
    {
        var library = LibraryWith(Installed("1", "Hades"));

        library.Apply(new StoreScan(StoreId.Steam, [], ListsAllInstalled: false));

        Assert.True(Assert.Single(library.Entries).Game.IsInstalled);
    }

    [Fact]
    public void One_store_never_changes_another()
    {
        var library = LibraryWith(Installed("1", "Hades"));

        library.Apply(new StoreScan(StoreId.Epic, []));

        Assert.True(Assert.Single(library.Entries).Game.IsInstalled);
    }

    [Fact]
    public void Hidden_games_stay_out_of_the_entries_after_a_scan()
    {
        var library = LibraryWith(Installed("1", "Hades"));
        library.Update(library.Entries[0].Game.Id, game => game with { IsHidden = true });

        library.Apply(new StoreScan(StoreId.Steam, [Installed("1", "Hades")]));

        Assert.Empty(library.Entries);
        Assert.Single(library.HiddenGames);
    }

    [Fact]
    public void Hours_from_the_store_and_from_sofaside_are_not_added_twice()
    {
        var library = LibraryWith(Installed("1", "Hades") with { Played = TimeSpan.FromHours(10) });
        var id = library.Entries[0].Game.Id;
        _storage.Save([new PlaySession(Guid.NewGuid(), id, Now, Now.AddHours(2), TimeSpan.FromHours(2))]);
        library.RefreshHours();
        Assert.Equal(TimeSpan.FromHours(12), library.Entries[0].Played);

        library.Apply(new StoreScan(StoreId.Steam, [Installed("1", "Hades") with { Played = TimeSpan.FromHours(12) }]));

        Assert.Equal(TimeSpan.FromHours(12), library.Entries[0].Played);
        Assert.Equal(Now.AddHours(2), library.Entries[0].LastPlayed);
    }

    [Fact]
    public void Dragging_while_a_filter_hides_a_game_leaves_that_game_in_place()
    {
        var library = LibraryWith(Installed("1", "A"), Installed("2", "B"), Installed("3", "C"));
        var ids = library.InOrder(StoreId.Steam, LibrarySort.MyOrder).Select(e => e.Game.Id).ToList();

        library.SetGameOrder(StoreId.Steam, [ids[2], ids[0]]);

        Assert.Equal(["C", "B", "A"], Names(library, LibrarySort.MyOrder));
    }

    [Fact]
    public void The_order_survives_a_restart_and_new_games_go_last()
    {
        var library = LibraryWith(Installed("1", "A"), Installed("2", "B"));
        var ids = library.InOrder(StoreId.Steam, LibrarySort.MyOrder).Select(e => e.Game.Id).ToList();
        library.SetGameOrder(StoreId.Steam, [ids[1], ids[0]]);

        var reopened = new Library(_storage, _storage);
        reopened.Apply(new StoreScan(
            StoreId.Steam,
            [Installed("0", "0 AD"), Installed("1", "A"), Installed("2", "B")]));

        Assert.Equal(["B", "A", "0 AD"], Names(reopened, LibrarySort.MyOrder));
    }

    [Fact]
    public void Most_played_sorts_by_hours_then_name()
    {
        var library = LibraryWith(
            Installed("1", "Zero"),
            Installed("2", "Lots") with { Played = TimeSpan.FromHours(50) },
            Installed("3", "Also zero"));

        Assert.Equal(["Lots", "Also zero", "Zero"], Names(library, LibrarySort.MostPlayed));
    }

    private static FoundGame Installed(string id, string name) => new()
    {
        StoreGameId = id,
        Name = name,
        IsInstalled = true,
        InstallFolder = @"E:\Steam\steamapps\common\" + name,
    };

    private static IEnumerable<string> Names(Library library, LibrarySort sort) =>
        library.InOrder(StoreId.Steam, sort).Select(entry => entry.Game.Name);

    private Library LibraryWith(params FoundGame[] games)
    {
        var library = new Library(_storage, _storage);
        library.Apply(new StoreScan(StoreId.Steam, games));
        return library;
    }
}
