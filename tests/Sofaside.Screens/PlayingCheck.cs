using System.Diagnostics;
using System.IO;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Sofaside.App.Couch;
using Sofaside.App.Home;
using Sofaside.App.Input;
using Sofaside.App.Playing;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.Core;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Screens;

/// <summary>
/// Plays a real program and ends it again, the way a user would. The character map of Windows stands in for the game.
/// </summary>
internal static class PlayingCheck
{
    private const string Name = "Character Map";
    private static readonly EnumerationOptions OneFolderDown =
        new() { RecurseSubdirectories = true, MaxRecursionDepth = 1, IgnoreInaccessible = true };
    private static readonly TimeSpan TimeToNotice = TimeSpan.FromSeconds(7);

    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, AppServices services, string output, Func<string, Task> capture)
    {
        var folder = Directory.CreateDirectory(Path.Combine(output, "game")).FullName;
        var program = Path.Combine(folder, "map.exe");
        File.Copy(Path.Combine(Environment.SystemDirectory, "charmap.exe"), program, overwrite: true);
        foreach (var words in Directory.GetFiles(Environment.SystemDirectory, "charmap.exe.mui", OneFolderDown))
        {
            // Without its words, which are in a folder for each language, it closes at once.
            var language = Directory.CreateDirectory(
                Path.Combine(folder, Path.GetFileName(Path.GetDirectoryName(words)!)));
            File.Copy(words, Path.Combine(language.FullName, "map.exe.mui"), overwrite: true);
        }

        services.Library.Apply(new StoreScan(
            StoreId.Manual,
            [
                new FoundGame
                {
                    StoreGameId = "map",
                    Name = Name,
                    IsInstalled = true,
                    InstallFolder = folder,
                    Launch = new LaunchTarget(program),
                },
            ],
            ListsAllInstalled: false));
        services.ChangeSettings(settings => settings with { WhenGameStarts = WhenGameStarts.Stay });
        var game = services.Library.Entries.Single(entry => entry.Game.Name == Name).Game;

        await capture("playing-before");
        shell.OpenGame(game.Id);
        shell.Page.PlayButton!.PressCommand.Execute(null);
        Expect(shell.Page.PlayButton.Text == "Starting…", "say that the game starts");
        await Task.Delay(TimeToNotice);
        Expect(shell.Page.PlayButton.Text == "Playing now", "notice the game");
        await capture("playing-game");

        shell.ShowHome();
        Expect(((HomeViewModel)shell.Page).Current!.Name == Name, "show the game on Home");
        await capture("playing-home");
        await AskToEnd(window, shell);
        await capture("playing-question");
        DirectionalInput.Press(Focused(window));
        await Task.Delay(300);
        Expect(shell.Question is null && IsRunning(services, game), "leave the game alone after a no");

        window.CouchMode.CoversScreen = false;
        shell.ToggleCouchModeCommand.Execute(null);
        await capture("playing-couch");
        Expect(((CouchHomeViewModel)shell.Page).Current.Name == Name, "show the game in couch mode");
        await AskToEnd(window, shell);
        Focused(window).MoveFocus(new TraversalRequest(FocusNavigationDirection.Right));
        await capture("playing-couch-question");
        Expect(Focused(window).Content is "End game", "reach the other answer with a controller");
        DirectionalInput.Press(Focused(window));
        await Task.Delay(TimeToNotice);
        Expect(!IsRunning(services, game), "end the game");
        Expect(services.Launcher.StateOf(game) == PlayState.Ready, "offer to play again");
        await capture("playing-ended");
        Console.WriteLine($"Ended the game. Focus is on {FocusManager.GetFocusedElement(window)}");
        shell.ToggleCouchModeCommand.Execute(null);
    }

    private static async Task AskToEnd(ShellWindow window, ShellViewModel shell)
    {
        DirectionalInput.Press(Tour.FindAll<Button>(window)
            .First(button => button is { IsVisible: true, Content: "End game" }));
        await Task.Delay(300);
        Expect(shell.Question is not null, "ask first");
        Expect(Focused(window).Content is "Keep playing", "put focus on the harmless answer");
    }

    private static ButtonBase Focused(ShellWindow window) => (ButtonBase)FocusManager.GetFocusedElement(window);

    private static bool IsRunning(AppServices services, Game game)
    {
        services.Launcher.Refresh();
        return services.Launcher.StateOf(game) == PlayState.Playing;
    }

    private static void Expect(bool worked, string what)
    {
        if (!worked)
        {
            throw new InvalidOperationException($"It didn't {what}.");
        }
    }
}
