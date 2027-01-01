using Sofaside.App.GamePages;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;
using Sofaside.Core.Games;

namespace Sofaside.App.Tests;

/// <summary>The library as a list, with the chosen game beside it.</summary>
public sealed class LibraryListTests : IDisposable
{
    private readonly TestApp _app = new();

    public LibraryListTests()
    {
        _app.Add(StoreId.Steam, TestApp.Found("Hades"), TestApp.Found("Limbo"), TestApp.Found("Portal"));
        _app.Add(StoreId.Gog, TestApp.Found("Gwent", isInstalled: false));
        _app.Services.ChangeSettings(settings => settings with { LibraryAsList = true });
    }

    public void Dispose() => _app.Dispose();

    [Fact]
    public void The_choice_between_list_and_covers_is_remembered()
    {
        new LibraryViewModel(_app.Services, _app).ToggleListCommand.Execute(null);
        _app.Restart();

        var page = new LibraryViewModel(_app.Services, _app);
        Assert.False(page.IsList);
        Assert.Null(page.Chosen);
    }

    [Fact]
    public void A_pressed_game_opens_beside_the_list()
    {
        var (shell, library) = OpenList();

        Row(library, "Limbo").OpenCommand.Execute(null);

        Assert.Same(library, shell.Page);
        Assert.Equal("Limbo", library.Chosen!.Name);
        Assert.Equal(["Limbo"], Rows(library).Where(row => row.IsChosen).Select(row => row.Name));
        Assert.False(shell.CanGoBack);
    }

    [Fact]
    public void The_list_comes_back_to_the_same_game()
    {
        var (shell, library) = OpenList();
        Row(library, "Portal").OpenCommand.Execute(null);

        shell.ShowHome();
        shell.ShowLibrary();

        Assert.Equal("Portal", ((LibraryViewModel)shell.Page).Chosen!.Name);
    }

    [Fact]
    public void A_filter_leads_to_one_of_its_games_but_a_search_keeps_the_page()
    {
        var (_, library) = OpenList();
        Row(library, "Portal").OpenCommand.Execute(null);

        library.Search = "lim";
        Assert.Equal("Portal", library.Chosen!.Name);

        library.Search = "";
        library.ShowTabCommand.Execute(library.StoreChoices.Single(tab => tab.Store == StoreId.Gog));
        Assert.Equal(("GOG", "Gwent"), (library.StoreName, library.Chosen!.Name));
    }

    [Fact]
    public void The_next_game_takes_the_place_of_a_removed_one()
    {
        var (shell, library) = OpenList();
        library.ShowTabCommand.Execute(library.StoreChoices.Single(tab => tab.Store == StoreId.Steam));
        Row(library, "Limbo").OpenCommand.Execute(null);

        library.Chosen!.RemoveCommand.Execute(null);

        Assert.Same(library, shell.Page);
        Assert.Equal("Portal", library.Chosen!.Name);
    }

    [Fact]
    public void A_folded_store_stays_folded_but_a_search_still_shows_its_games()
    {
        var (_, library) = OpenList();
        library.FoldCommand.Execute(Steam());
        Assert.False(Steam().IsOpen);

        library.Search = "lim";
        Assert.True(Steam().IsOpen);
        library.Search = "";
        Assert.False(Steam().IsOpen);

        _app.Restart();
        library = new LibraryViewModel(_app.Services, _app);
        Assert.False(Steam().IsOpen);
        Assert.Equal("Gwent", library.Chosen!.Name);

        library.FoldCommand.Execute(Steam());
        Assert.Empty(_app.Services.Settings.FoldedStores);

        StoreShelfViewModel Steam() => library.Shelves.Single(shelf => shelf.Store == StoreId.Steam);
    }

    [Fact]
    public void Couch_mode_still_opens_games_on_a_page_of_their_own()
    {
        var (shell, library) = OpenList();
        shell.ToggleCouchModeCommand.Execute(null);

        Row(library, "Limbo").OpenCommand.Execute(null);

        Assert.IsType<GameViewModel>(shell.Page);
    }

    private static IEnumerable<GameCardViewModel> Rows(LibraryViewModel library) =>
        library.Shelves.SelectMany(shelf => shelf.Games);

    private static GameCardViewModel Row(LibraryViewModel library, string name) =>
        Rows(library).Single(row => row.Name == name);

    private (ShellViewModel Shell, LibraryViewModel Library) OpenList()
    {
        var shell = new ShellViewModel(_app.Services);
        shell.ShowLibrary();
        return (shell, (LibraryViewModel)shell.Page);
    }
}
