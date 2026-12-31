using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Sofaside.App;
using Sofaside.App.Couch;
using Sofaside.App.Input;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;

namespace Sofaside.Screens;

/// <summary>Looks at the main pages in couch mode.</summary>
internal static class CouchCheck
{
    /// <param name="window">The window under test.</param>
    /// <param name="shell">Its view model.</param>
    /// <param name="controller">Pretends to be a PlayStation controller for one picture.</param>
    /// <param name="game">A game to open.</param>
    /// <param name="coversScreen">Also really covers the screen for a moment.</param>
    /// <param name="capture">Saves a picture.</param>
    public static async Task RunAsync(
        ShellWindow window,
        ShellViewModel shell,
        ControllerInfo controller,
        Guid game,
        bool coversScreen,
        Func<string, Task> capture)
    {
        window.CouchMode.CoversScreen = coversScreen;
        var before = new Rect(window.Left, window.Top, window.Width, window.Height);
        shell.ShowHomeCommand.Execute(null);
        shell.ToggleCouchModeCommand.Execute(null);
        window.Activate();
        await capture("couch-home");
        await CheckRow(window, shell, capture);
        shell.ShowLibraryCommand.Execute(null);
        await capture("couch-library");
        await CheckSearch(window, shell, capture);
        shell.OpenGame(game);
        controller.Update(new GamepadState("DualSense", GamepadKind.PlayStation, GamepadButtons.None));
        await capture("couch-game");
        controller.Update(GamepadState.None);
        Press(window, Key.Down);
        await capture("couch-game-lower");
        Press(window, Key.Down);
        await capture("couch-game-end");
        Console.WriteLine($"Couch mode: {window.ActualWidth} x {window.ActualHeight}, "
            + $"focus on {(Keyboard.FocusedElement as FrameworkElement)?.DataContext?.GetType().Name ?? "nothing"}");

        shell.ShowFreeGamesCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(3));
        await capture("couch-free-games");
        shell.ShowSettingsCommand.Execute(null);
        await capture("couch-settings");
        Press(window, Key.Down);
        Press(window, Key.Down);
        Press(window, Key.Down);
        await capture("couch-settings-lower");
        shell.ToggleCouchModeCommand.Execute(null);
        await Task.Delay(300);
        var after = new Rect(window.Left, window.Top, window.Width, window.Height);
        if (after != before || window.WindowState != WindowState.Normal || window.WindowStyle == WindowStyle.None)
        {
            throw new InvalidOperationException($"The window didn't return to {before} but to {after}.");
        }
    }

    /// <summary>Right has to choose the next game, and up has to lead back to it from the play button.</summary>
    private static async Task CheckRow(ShellWindow window, ShellViewModel shell, Func<string, Task> capture)
    {
        var home = (CouchHomeViewModel)shell.Page;
        var expected = home.CurrentIndex + 3;
        for (var press = 0; press < 3; press++)
        {
            Press(window, Key.Right);
            await Task.Delay(120);
        }

        await capture("couch-home-moved");
        ExpectFocusOn(home.Tiles[expected]);
        Press(window, Key.Down);
        await capture("couch-home-play");
        ExpectFocusOn(home.Tiles[expected].Spotlight!);
        Press(window, Key.Up);
        ExpectFocusOn(home.Tiles[expected]);
        Press(window, Key.Up);
        ExpectFocusOn(shell);
        Press(window, Key.Down);
        ExpectFocusOn(home.Tiles[expected]);
        home.Move(home.Tiles.Count);
        await capture("couch-home-end");
    }

    /// <summary>Types with nothing but a controller's buttons.</summary>
    private static async Task CheckSearch(ShellWindow window, ShellViewModel shell, Func<string, Task> capture)
    {
        var library = (LibraryViewModel)shell.Page;
        ControllerCommands.Run(shell, GamepadButtons.X);
        await Task.Delay(300);
        ExpectFocusOn("A");
        Press(window, Key.Right);
        Press(window, Key.Right);
        PressFocused();
        await capture("couch-search");
        if (library.Search != "C")
        {
            throw new InvalidOperationException($"The search says {library.Search} instead of C.");
        }

        Press(window, Key.Down);
        ExpectFocusOn("P");
        ControllerCommands.Run(shell, GamepadButtons.B);
        await Task.Delay(300);
        await capture("couch-search-found");
        if ((Keyboard.FocusedElement as FrameworkElement)?.DataContext is not GameCardViewModel)
        {
            throw new InvalidOperationException("Focus isn't on the first game that was found.");
        }

        ControllerCommands.Run(shell, GamepadButtons.B);
        library.SortNextCommand.Execute(null);
        await capture("couch-library-sorted");
    }

    private static void PressFocused() => DirectionalInput.Press((ButtonBase)Keyboard.FocusedElement);

    private static void Press(Window window, Key key) =>
        window.RaiseEvent(new KeyEventArgs(
            Keyboard.PrimaryDevice, PresentationSource.FromVisual(window)!, Environment.TickCount, key)
        {
            RoutedEvent = Keyboard.PreviewKeyDownEvent,
        });

    private static void ExpectFocusOn(object expected)
    {
        var focused = (Keyboard.FocusedElement as FrameworkElement)?.DataContext;
        if (!Equals(focused, expected))
        {
            throw new InvalidOperationException($"Focus is on {focused ?? "nothing"}, not on {expected}.");
        }
    }
}
