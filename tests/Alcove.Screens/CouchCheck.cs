using System.Windows;
using System.Windows.Input;
using Alcove.App.Shell;

namespace Alcove.Screens;

/// <summary>Looks at the main pages in couch mode.</summary>
internal static class CouchCheck
{
    /// <param name="window">The window under test.</param>
    /// <param name="shell">Its view model.</param>
    /// <param name="game">A game to open.</param>
    /// <param name="coversScreen">Also really covers the screen for a moment.</param>
    /// <param name="capture">Saves a picture.</param>
    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, Guid game, bool coversScreen, Func<string, Task> capture)
    {
        window.CouchMode.CoversScreen = coversScreen;
        var before = new Rect(window.Left, window.Top, window.Width, window.Height);
        shell.ShowHomeCommand.Execute(null);
        shell.ToggleCouchModeCommand.Execute(null);
        window.Activate();
        await capture("couch-home");
        shell.ShowLibraryCommand.Execute(null);
        await capture("couch-library");
        shell.OpenGame(game);
        await capture("couch-game");
        Console.WriteLine($"Couch mode: {window.ActualWidth} x {window.ActualHeight}, "
            + $"focus on {(Keyboard.FocusedElement as FrameworkElement)?.DataContext?.GetType().Name ?? "nothing"}");

        shell.ToggleCouchModeCommand.Execute(null);
        await Task.Delay(300);
        var after = new Rect(window.Left, window.Top, window.Width, window.Height);
        if (after != before || window.WindowState != WindowState.Normal || window.WindowStyle == WindowStyle.None)
        {
            throw new InvalidOperationException($"The window didn't return to {before} but to {after}.");
        }
    }
}
