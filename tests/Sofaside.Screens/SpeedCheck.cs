using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Sofaside.App.Controls;
using Sofaside.App.Input;
using Sofaside.App.Pictures;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Screens;

/// <summary>Measures how quickly covers appear and how smoothly the library moves in couch mode.</summary>
internal static class SpeedCheck
{
    private const int ManyGames = 1200;
    private static readonly TimeSpan BetweenPresses = TimeSpan.FromMilliseconds(110);

    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, DirectionalInput input, AppServices services)
    {
        await AddManyAsync(services);
        services.ChangeSettings(settings => settings with { InstalledOnly = false });
        window.CouchMode.CoversScreen = false;
        shell.ToggleCouchModeCommand.Execute(null);
        window.Activate();
        await Task.Delay(TimeSpan.FromSeconds(1.5));
        Console.WriteLine($"{services.Library.Entries.Count} games, {window.ActualWidth} x {window.ActualHeight}");

        var clock = Stopwatch.StartNew();
        shell.ShowLibraryCommand.Execute(null);
        await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
        Console.WriteLine($"Library laid out after {clock.ElapsedMilliseconds} ms");
        await UntilCovered(window, clock, "Covers on the first screen");

        await MeasureFrames("Holding down for 6 seconds", async () =>
        {
            var longest = TimeSpan.Zero;
            for (var end = Stopwatch.StartNew(); end.Elapsed < TimeSpan.FromSeconds(6);)
            {
                var press = Stopwatch.StartNew();
                input.Move(FocusNavigationDirection.Down);
                await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.Loaded);
                longest = press.Elapsed > longest ? press.Elapsed : longest;
                await Task.Delay(BetweenPresses);
            }

            Console.WriteLine($"  Slowest press took {longest.TotalMilliseconds:0} ms");
        });
        await UntilCovered(window, Stopwatch.StartNew(), "Covers where it stopped");

        var page = Tour.FindAll<SmoothScrollViewer>(window).First(viewer => !viewer.IsSideways);
        page.JumpBy(-page.ScrollableHeight);
        await Task.Delay(TimeSpan.FromSeconds(1));
        var seen = 0;
        var covered = 0;
        await MeasureFrames("Scrolling fast for 5 seconds", async () =>
        {
            for (var end = Stopwatch.StartNew(); end.Elapsed < TimeSpan.FromSeconds(5);)
            {
                page.JumpBy(60);
                var covers = Visible(window).ToList();
                seen += covers.Count;
                covered += covers.Count(cover => cover.IsShowing);
                await Task.Delay(15);
            }
        });
        Console.WriteLine($"  {100.0 * covered / Math.Max(1, seen):0}% of the covers on screen were there");
        await UntilCovered(window, Stopwatch.StartNew(), "Covers where it stopped");

        using var self = Process.GetCurrentProcess();
        Console.WriteLine($"Memory: {self.PrivateMemorySize64 / 1024 / 1024} MB, "
            + $"{Tour.FindAll<Picture>(window).Count()} pictures exist");
        shell.ToggleCouchModeCommand.Execute(null);
    }

    /// <summary>Makes a library of a thousand games, each with a cover file of its own.</summary>
    private static async Task AddManyAsync(AppServices services)
    {
        if (services.Library.Entries.Count > ManyGames)
        {
            return;
        }

        var folder = Directory.CreateDirectory(Path.Combine(services.Folders.Data, "many")).FullName;
        var covers = new List<string>();
        foreach (var source in services.Library.Entries
            .SelectMany(entry => ArtworkSources.Cover(entry.Game)).OfType<string>())
        {
            if (await services.PictureFiles.GetAsync(source, mayDownload: false) is { } file)
            {
                covers.Add(file);
            }
        }

        var games = Enumerable.Range(0, ManyGames).Select(index =>
        {
            var cover = Path.Combine(folder, $"{index}.jpg");
            File.Copy(covers[index % covers.Count], cover, overwrite: true);
            return new FoundGame
            {
                StoreGameId = $"many-{index}",
                Name = $"Game {index}",
                Artwork = new Artwork { Cover = cover },
            };
        });
        services.Library.Apply(new StoreScan(StoreId.Epic, [.. games], ListsAllInstalled: false));
    }

    private static async Task MeasureFrames(string what, Func<Task> work)
    {
        var frames = new List<double>();
        var clock = Stopwatch.StartNew();
        var last = TimeSpan.Zero;
        CompositionTarget.Rendering += Count;
        await work();
        CompositionTarget.Rendering -= Count;
        frames.Sort();
        Console.WriteLine($"{what}: {frames.Count / clock.Elapsed.TotalSeconds:0} frames a second, "
            + $"slowest 1% took {frames[(int)(frames.Count * 0.99)]:0} ms, longest {frames[^1]:0} ms, "
            + $"{frames.Count(frame => frame > 34)} of {frames.Count} too slow");

        void Count(object? sender, EventArgs e)
        {
            var now = ((RenderingEventArgs)e).RenderingTime;
            if (last != TimeSpan.Zero && now != last)
            {
                frames.Add((now - last).TotalMilliseconds);
            }

            last = now;
        }
    }

    private static async Task UntilCovered(ShellWindow window, Stopwatch clock, string what)
    {
        var limit = TimeSpan.FromSeconds(8);
        while (clock.Elapsed < limit && !Visible(window).All(cover => cover.IsShowing))
        {
            await Task.Delay(10);
        }

        Console.WriteLine($"{what} after {clock.ElapsedMilliseconds} ms{(clock.Elapsed >= limit ? " (not all)" : "")}");
    }

    private static IEnumerable<Picture> Visible(ShellWindow window)
    {
        var screen = new Rect(window.RenderSize);
        return Tour.FindAll<Picture>(window)
            .Where(picture => picture is { IsVisible: true, ActualWidth: > 0, Sources.Count: > 0 })
            .Where(picture => picture.TransformToAncestor(window)
                .TransformBounds(new Rect(picture.RenderSize)).IntersectsWith(screen));
    }
}
