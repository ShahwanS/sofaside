using System.IO;
using System.Windows;
using Alcove.App.Recaps;
using Alcove.App.Shell;

namespace Alcove.Screens;

/// <summary>Turns through the year's scenes. The page itself waits, because the window isn't in front.</summary>
internal static class RecapCheck
{
    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, string output, Func<string, Task> capture)
    {
        shell.ShowRecapCommand.Execute(null);
        if (shell.Page is not RecapViewModel recap)
        {
            Console.WriteLine("Nothing to look back at.");
            return;
        }

        await Task.Delay(500);
        await capture("recap-opening");
        while (!recap.IsLast)
        {
            recap.NextCommand.Execute(null);
            await Task.Delay(TimeSpan.FromSeconds(0.45));
            if (recap.Scene is RecapScene.Total)
            {
                await capture("recap-moving");
            }

            await capture("recap-" + recap.Scene);
        }

        var page = Tour.FindAll<RecapPage>(window).Single();
        using var file = File.Create(Path.Combine(output, "recap-saved.png"));
        page.Save(file);
    }
}
