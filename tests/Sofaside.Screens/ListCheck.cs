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

        await WaitForNewsAsync(library);
        await capture("list");
        library.FoldCommand.Execute(library.Shelves[0]);
        await capture("list-folded");
        library.FoldCommand.Execute(library.Shelves[0]);
        window.UpdateLayout();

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
        CheckMoving(window, library);
    }

    /// <summary>What the stores say about updates draws the rows again, a few seconds after the start.</summary>
    private static async Task WaitForNewsAsync(LibraryViewModel library)
    {
        for (var quiet = 0; quiet < 6; quiet++)
        {
            var before = library.Shelves;
            await Task.Delay(1000);
            quiet = before == library.Shelves ? quiet : 0;
        }
    }

    /// <summary>What dragging does to the covers, without the mouse.</summary>
    private static void CheckMoving(ShellWindow window, LibraryViewModel library)
    {
        window.UpdateLayout();
        var games = library.Shelves.First(shelf => shelf.Count > 3).Games;
        var expected = new[] { games[1], games[2], games[0], games[3] };
        games.Move(0, 2);
        window.UpdateLayout();
        var shown = Tour.FindAll<Button>(window)
            .Where(button => button.DataContext is GameCardViewModel card && expected.Contains(card))
            .OrderBy(button => button.TranslatePoint(default, window).Y)
            .ThenBy(button => button.TranslatePoint(default, window).X)
            .Select(button => button.DataContext);
        Expect(shown.SequenceEqual(expected), "move a cover to its new place");
    }

    private static void Expect(bool worked, string what)
    {
        if (!worked)
        {
            throw new InvalidOperationException($"The list didn't {what}.");
        }
    }
}
