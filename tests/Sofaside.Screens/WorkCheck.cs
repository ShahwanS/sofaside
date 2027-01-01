using System.Diagnostics;
using System.Windows.Threading;
using Sofaside.App.Shell;
using Sofaside.App.Startup;
using Sofaside.Infrastructure;

namespace Sofaside.Screens;

/// <summary>Measures what Sofaside does apart from drawing: starting, reading every store, and lying still.</summary>
internal static class WorkCheck
{
    private static readonly TimeSpan UntilDrawn = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan LyingStill = TimeSpan.FromSeconds(12);

    public static async Task RunAsync(ShellWindow window, ShellViewModel shell, AppServices services)
    {
        // The window has begun its own first look by then, and this one waits for it.
        await Task.Delay(TimeSpan.FromSeconds(1));
        await shell.RefreshLibraryAsync();
        Time("Everything behind the window made", 5, () =>
            new AppServices(new AppFolders(services.Folders.Data)).Dispose());
        var game = services.Library.Entries[0].Game;
        Time("One game changed", 10, () =>
            services.Library.Update(game.Id, before => before with { IsFavourite = !before.IsFavourite }));
        Time("Home drawn up", 10, shell.Page.Refresh);
        Time("Looked at what runs", 10, () => services.Launcher.Refresh());
        shell.ShowLibraryCommand.Execute(null);
        Time("Library drawn up", 10, shell.Page.Refresh);
        await Task.Delay(UntilDrawn);

        await Watch(window, "Every store read again", () => shell.RefreshLibraryAsync());
        shell.ShowHomeCommand.Execute(null);
        await Task.Delay(UntilDrawn);
        await Watch(window, "Home lying still", () => Task.Delay(LyingStill));
        shell.ShowLibraryCommand.Execute(null);
        await Task.Delay(UntilDrawn);
        await Watch(window, "Library lying still", () => Task.Delay(LyingStill));

        using var self = Process.GetCurrentProcess();
        Console.WriteLine($"Memory: {self.PrivateMemorySize64 / 1024 / 1024} MB");
    }

    private static void Time(string what, int times, Action work)
    {
        var tries = new List<double>();
        for (var index = 0; index < times; index++)
        {
            var clock = Stopwatch.StartNew();
            work();
            tries.Add(clock.Elapsed.TotalMilliseconds);
        }

        tries.Sort();
        Console.WriteLine($"{what}: {tries[times / 2]:0.0} ms");
    }

    /// <summary>How busy the window's thread and the whole program are meanwhile.</summary>
    private static async Task Watch(ShellWindow window, string what, Func<Task> work)
    {
        var hooks = window.Dispatcher.Hooks;
        var (began, busy, longest) = (0L, TimeSpan.Zero, TimeSpan.Zero);
        using var self = Process.GetCurrentProcess();
        var (before, clock) = (self.TotalProcessorTime, Stopwatch.StartNew());
        hooks.OperationStarted += OnStarted;
        hooks.OperationCompleted += OnCompleted;
        await work();
        hooks.OperationStarted -= OnStarted;
        hooks.OperationCompleted -= OnCompleted;
        self.Refresh();
        var used = self.TotalProcessorTime - before;
        Console.WriteLine($"{what}: {clock.ElapsedMilliseconds} ms, window busy for {busy.TotalMilliseconds:0} ms, "
            + $"at most {longest.TotalMilliseconds:0} ms at once, {used / clock.Elapsed:P1} of one processor core");

        void OnStarted(object? sender, DispatcherHookEventArgs e) => began = Stopwatch.GetTimestamp();

        void OnCompleted(object? sender, DispatcherHookEventArgs e)
        {
            // The one that was already going on when this began.
            if (began == 0)
            {
                return;
            }

            var took = Stopwatch.GetElapsedTime(began);
            busy += took;
            longest = took > longest ? took : longest;
        }
    }
}
