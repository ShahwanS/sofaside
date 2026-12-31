using Sofaside.App.Editing;
using Sofaside.App.GamePages;
using Sofaside.App.Preferences;
using Sofaside.App.Shell;
using Sofaside.App.Startup;

namespace Sofaside.Screens;

/// <summary>Looks at what is said about games, and scans for games again.</summary>
internal static class FactsCheck
{
    public static async Task RunAsync(
        ShellViewModel shell,
        AppServices services,
        IReadOnlyList<string> games,
        Func<double, string, Task> scroll,
        Func<string, Task> capture)
    {
        foreach (var name in games)
        {
            var game = services.Library.Entries
                .First(entry => entry.Game.Name.Contains(name, StringComparison.OrdinalIgnoreCase)).Game;
            shell.OpenGame(game.Id);
            var page = (GameViewModel)shell.Page;
            for (var i = 0; i < 50 && page.MoreFromDeveloper.Count == 0; i++)
            {
                await Task.Delay(100);
            }

            var critics = page.Reviews.Select(review => $"{review.Critic} {review.Score}");
            var more = page.MoreFromDeveloper.Select(card => $"{card.Name} ({card.Note})");
            Console.WriteLine(page.Facts);
            Console.WriteLine($"  Critics: {string.Join(", ", critics)}");
            Console.WriteLine($"  {page.MoreTitle}: {string.Join(", ", more)}");
            await capture($"facts-{name}");
            await scroll(1100, $"facts-{name}-lower");
            shell.EditGame(game.Id);
            ((EditGameViewModel)shell.Page).ShowDetailsCommand.Execute(null);
            await capture($"facts-{name}-edit");
        }

        shell.ShowSettingsCommand.Execute(null);
        var settings = (SettingsViewModel)shell.Page;
        settings.ShowTabCommand.Execute(SettingsTab.Library);
        var scan = settings.Scan.ScanAsync();
        await capture("scan-running");
        Console.WriteLine(settings.Scan.Status);
        await scan;
        await capture("scan-done");
        Console.WriteLine(settings.Scan.Status);
    }
}
