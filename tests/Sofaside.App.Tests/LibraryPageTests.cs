using Sofaside.App.Shelves;
using Sofaside.Core.Games;

namespace Sofaside.App.Tests;

public sealed class LibraryPageTests : IDisposable
{
    private readonly TestApp _app = new();

    public LibraryPageTests()
    {
        _app.Add(
            StoreId.Steam,
            TestApp.Found("Portal", hours: 9),
            TestApp.Found("Hades", hours: 40, genres: "Action"),
            TestApp.Found("Control", isInstalled: false, genres: "Action"));
        _app.Add(StoreId.Epic, TestApp.Found("Control"));
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public void Every_store_gets_its_own_shelf()
    {
        Assert.Equal(["Epic Games: Control", "Steam: Control, Hades, Portal"], Shown(OpenPage()).Order());
    }

    [Fact]
    public void A_tab_shows_one_store()
    {
        var page = OpenPage();

        page.ShowTabCommand.Execute(page.Tabs.Single(tab => tab.Name == "Epic Games"));

        Assert.Equal(["Epic Games: Control"], Shown(page));
    }

    [Fact]
    public void A_search_looks_in_every_store_whichever_tab_is_open()
    {
        var page = OpenPage();
        page.ShowTabCommand.Execute(page.Tabs.Single(tab => tab.Name == "Epic Games"));

        page.Search = "had";

        Assert.Equal(["Steam: Hades"], Shown(page));
    }

    [Fact]
    public void Installed_only_is_remembered_after_a_restart()
    {
        OpenPage().InstalledOnly = true;
        _app.Restart();

        Assert.Equal(["Epic Games: Control", "Steam: Hades, Portal"], Shown(OpenPage()).Order());
    }

    [Fact]
    public void A_refresh_without_news_keeps_the_covers_that_are_there()
    {
        var page = OpenPage();
        var before = page.Shelves;

        page.Refresh();
        Assert.Same(before, page.Shelves);

        _app.Services.Library.Update(_app.Find("Portal").Id, game => game with { IsInstalled = false });
        page.Refresh();
        Assert.NotSame(before, page.Shelves);
    }

    [Fact]
    public void A_genre_narrows_the_shelves()
    {
        var page = OpenPage();
        page.Genre = "Action";
        Assert.Equal(["Steam: Control, Hades"], Shown(page));
    }

    [Fact]
    public void A_dragged_game_stays_there_in_any_order_and_the_other_stores_look_the_same()
    {
        _app.Add(StoreId.Gog, TestApp.Found("Alan Wake", hours: 1), TestApp.Found("Gwent", hours: 5));
        var page = OpenPage();
        page.SortByCommand.Execute(page.SortOptions.Single(option => option.Name == "Most played"));
        Assert.Equal("Most played", page.SortName);
        Assert.Contains("Steam: Hades, Portal, Control", Shown(page));

        var steam = page.Shelves.Single(shelf => shelf.Name == "Steam").Games;
        steam.Move(2, 0);
        steam.Commit();

        Assert.Equal("My order", page.SortName);
        Assert.Contains("Steam: Control, Hades, Portal", Shown(page));
        Assert.Contains("GOG: Gwent, Alan Wake", Shown(page));
    }

    [Fact]
    public void A_dragged_game_keeps_its_place_after_a_restart()
    {
        var steam = OpenPage().Shelves.Single(shelf => shelf.Name == "Steam").Games;
        steam.Move(2, 0);
        steam.Commit();
        _app.Restart();

        Assert.Contains("Steam: Portal, Control, Hades", Shown(OpenPage()));
    }

    [Fact]
    public void A_dragged_store_moves_its_shelf()
    {
        var page = OpenPage();
        var last = page.Tabs[^1].Name;

        page.Tabs.Move(page.Tabs.Count - 1, 0);
        page.Tabs.Commit();

        Assert.Equal(last, page.Shelves[0].Name);
    }

    [Fact]
    public void An_empty_search_result_says_what_was_searched_for()
    {
        var page = OpenPage();
        page.Search = "zzz";
        Assert.Empty(page.Shelves);
        Assert.Contains("zzz", page.EmptyMessage);
    }

    private static IEnumerable<string> Shown(LibraryViewModel page) =>
        page.Shelves.Select(shelf => $"{shelf.Name}: {string.Join(", ", shelf.Games.Select(card => card.Name))}");

    private LibraryViewModel OpenPage() => new(_app.Services, _app);
}
