using System.Windows.Controls;
using System.Windows.Input;
using Sofaside.App;
using Sofaside.App.Controls;
using Sofaside.App.GamePages;
using Sofaside.App.Input;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;

namespace Sofaside.Screens;

/// <summary>The library as a list: choosing with the arrow keys, and a game chosen on the page beside it.</summary>
internal static class ListCheck
{
    public static async Task RunAsync(ShellWindow window, ShellViewModel shell, Func<string, Task> capture)
    {
        shell.ShowLibrary();
        var library = (LibraryViewModel)shell.Page;
        if (!library.IsList)
        {
            await capture("list-before");
            library.ToggleListCommand.Execute(null);
        }

        await capture("list");

        var rows = Tour.FindAll<ChoiceButton>(window).Where(b => b.DataContext is GameCardViewModel).ToList();
        rows[0].Focus();
        rows[0].MoveFocus(new TraversalRequest(FocusNavigationDirection.Down));
        rows[1].MoveFocus(new TraversalRequest(FocusNavigationDirection.Down));
        Expect(rows[2].IsFocused, "go down two rows");
        DirectionalInput.Press(rows[2]);
        await Task.Delay(200);
        Expect(library.Chosen!.Id == ((GameCardViewModel)rows[2].DataContext).Game.Id, "choose with a controller");
        await capture("list-chosen");
        rows[2].MoveFocus(new TraversalRequest(FocusNavigationDirection.Right));
        var reached = FocusManager.GetFocusedElement(window) as Button;
        Expect(reached?.DataContext is GameViewModel or MediaViewModel, "go right to the game");

        var pages = Tour.FindAll<SmoothScrollViewer>(window).Where(viewer => !viewer.IsSideways).ToList();
        pages[1].ScrollToVerticalOffset(900);
        await capture("list-scrolled");
        var last = library.Shelves[^1].Games[^1];
        last.OpenCommand.Execute(null);
        await capture("list-last");
        Expect(pages[0].VerticalOffset > 0, "bring the chosen row into view");
        shell.Search = "man";
        await capture("list-search");
        shell.Search = "";
        library.ToggleListCommand.Execute(null);
        Expect(library.Chosen is null, "go back to covers");
    }

    private static void Expect(bool worked, string what)
    {
        if (!worked)
        {
            throw new InvalidOperationException($"The list didn't {what}.");
        }
    }
}
