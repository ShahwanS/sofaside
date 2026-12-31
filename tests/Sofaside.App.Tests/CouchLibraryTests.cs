using Sofaside.App.Input;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;
using Sofaside.Core.Games;
using Sofaside.Core.Ordering;

namespace Sofaside.App.Tests;

public sealed class CouchLibraryTests : IDisposable
{
    private readonly TestApp _app = new();
    private readonly ShellViewModel _shell;

    public CouchLibraryTests()
    {
        _app.Add(StoreId.Steam, TestApp.Found("Hades", hours: 40), TestApp.Found("Portal 2", hours: 9));
        _shell = new ShellViewModel(_app.Services);
        _shell.ToggleCouchModeCommand.Execute(null);
    }

    private LibraryViewModel Library => (LibraryViewModel)_shell.Page;

    private IEnumerable<string> Shown => Library.Shelves.SelectMany(shelf => shelf.Games).Select(card => card.Name);

    public void Dispose() => _app.Dispose();

    [Fact]
    public void A_controller_can_search_from_any_page_and_leave_again()
    {
        Press(GamepadButtons.X);
        Assert.True(Library.IsSearching);

        foreach (var key in new[] { "P", "O", "X", "Delete", "R", "Space" })
        {
            Library.PressKey(key);
        }

        Assert.Equal("Por ", Library.Search);
        Assert.Equal(["Portal 2"], Shown);

        Press(GamepadButtons.B);
        Assert.False(Library.IsSearching);
        Assert.Equal(["Portal 2"], Shown);
        Assert.True(_shell.CanGoBack);

        Press(GamepadButtons.B);
        Assert.Equal(2, Shown.Count());
        Assert.False(_shell.CanGoBack);
    }

    [Fact]
    public void One_button_goes_through_the_ways_to_sort()
    {
        _shell.ShowLibrary();
        var ways = new List<LibrarySort>();
        for (var i = 0; i < 4; i++)
        {
            Library.SortNextCommand.Execute(null);
            ways.Add(_app.Services.Settings.Sort);
        }

        Assert.Equal(
            [LibrarySort.MostPlayed, LibrarySort.Recent, LibrarySort.Name, LibrarySort.MyOrder],
            ways);
    }

    private void Press(GamepadButtons button) => Assert.True(ControllerCommands.Run(_shell, button));
}
