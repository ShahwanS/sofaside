using System.IO;
using Sofaside.App.Adding;
using Sofaside.App.Shell;

namespace Sofaside.Screens;

/// <summary>Adds games from made-up folders, so the user's real ones stay out of it.</summary>
internal static class AddGamesCheck
{
    private static readonly string[] Files =
    [
        "HollowKnight/hollow_knight.exe", "HollowKnight/UnityPlayer.dll", "INSIDE [Repack]/INSIDE.exe",
        "INSIDE [Repack]/steam_api64.dll", "Paint Tool/paint.exe",
    ];

    public static async Task RunAsync(ShellViewModel shell, Func<string, Task> capture)
    {
        var root = Directory.CreateTempSubdirectory("sofaside-tour-").FullName;
        foreach (var path in Files.Select(file => Path.Combine(root, file)))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            await File.WriteAllTextAsync(path, "");
        }

        shell.AddGames();
        var page = (AddGamesViewModel)shell.Page;
        await page.AddFolderAsync(root);
        await capture("add-games");
        await page.AddChosenCommand.ExecuteAsync(null);
        Directory.Delete(root, recursive: true);
        if (page.Games.Count != 1)
        {
            throw new InvalidOperationException($"{page.Games.Count} folders were left, not only the paint program.");
        }
    }
}
