using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Sofaside.App;
using Sofaside.App.Editing;
using Sofaside.App.Preferences;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;

namespace Sofaside.Screens;

/// <summary>Sorts and removes with the small menus. Windows shows those on the visible screen for a moment.</summary>
internal static class MenuCheck
{
    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, string output, Func<string, Task> capture)
    {
        shell.ShowLibrary();
        await capture("library-bar");
        var library = (LibraryViewModel)shell.Page;
        var sort = Tour.FindAll<Button>(window).Single(button =>
            AutomationProperties.GetName(button).StartsWith("Sorted by", StringComparison.Ordinal));
        await PressAsync(sort, 3, Path.Combine(output, "menu-sort.png"));
        Expect(library.SortName == "A to Z", "sort by name");

        var card = Tour.FindAll<Button>(window).First(button => button.DataContext is GameCardViewModel);
        var game = ((GameCardViewModel)card.DataContext).Game;
        await PressAsync(card, 1, Path.Combine(output, "menu-card.png"));
        Expect(library.Shelves.SelectMany(shelf => shelf.Games).All(other => other.Game.Id != game.Id), "remove");

        shell.ShowSettingsCommand.Execute(null);
        var removed = ((SettingsViewModel)shell.Page).RemovedGames.Single(row => row.Name == game.Name);
        ((SettingsViewModel)shell.Page).ShowTabCommand.Execute(SettingsTab.Library);
        await capture("settings-removed");
        removed.PutBackCommand.Execute(null);
        shell.OpenGame(game.Id);
        await capture("game-removed-and-back");
        var more = Tour.FindAll<Button>(window).Single(button => AutomationProperties.GetName(button) == "More"
            && button.ContextMenu is not null);
        await PressAsync(more, 0, Path.Combine(output, "menu-more.png"));
        Expect(shell.Page is EditGameViewModel, "open the edit page");
        Console.WriteLine($"Sorted, removed {game.Name} and put it back");
    }

    private static async Task PressAsync(Button button, int index, string picture)
    {
        var menu = button.ContextMenu!;
        menu.PlacementTarget = button;
        menu.IsOpen = true;
        await Task.Delay(400);
        Save(menu, picture);
        var item = (MenuItem)menu.ItemContainerGenerator.ContainerFromIndex(index);
        Expect(item.Command is not null, $"find a command in {picture}");
        item.Command!.Execute(item.CommandParameter);
        menu.IsOpen = false;
        await Task.Delay(400);
    }

    private static void Save(FrameworkElement menu, string path)
    {
        var picture = new RenderTargetBitmap(
            (int)menu.ActualWidth, (int)menu.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        picture.Render(menu);
        using var file = File.Create(path);
        new PngBitmapEncoder { Frames = { BitmapFrame.Create(picture) } }.Save(file);
    }

    private static void Expect(bool worked, string what)
    {
        if (!worked)
        {
            throw new InvalidOperationException($"The menu didn't {what}.");
        }
    }
}
