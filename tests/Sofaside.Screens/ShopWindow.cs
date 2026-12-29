using System.Windows;
using Sofaside.App.Couch;
using Sofaside.App.Home;
using Sofaside.App.Shell;
using Sofaside.App.Shelves;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Screens;

/// <summary>
/// Pictures for the download page, of a made-up library. Give it an empty data folder: it hides every game it finds
/// on this PC, so nothing about the person who runs it ends up on the internet.
/// </summary>
internal static class ShopWindow
{
    private static readonly IReadOnlyList<Example> Library =
    [
        new(StoreId.Steam, "1145360", "Hades", 64, 1),
        new(StoreId.Steam, "367520", "Hollow Knight", 41, 9),
        new(StoreId.Steam, "504230", "Celeste", 23, 30),
        new(StoreId.Steam, "413150", "Stardew Valley", 118, 3),
        new(StoreId.Steam, "1245620", "ELDEN RING", 96, 12),
        new(StoreId.Steam, "268910", "Cuphead", 15, 60),
        new(StoreId.Steam, "553420", "TUNIC", 0, 0, IsInstalled: false),
        new(StoreId.Steam, "1562430", "DREDGE", 12, 45),
        new(StoreId.Steam, "646570", "Slay the Spire", 77, 5),
        new(StoreId.Steam, "632470", "Disco Elysium", 34, 20),
        new(StoreId.Steam, "1868140", "DAVE THE DIVER", 0, 0, IsInstalled: false),
        new(StoreId.Gog, "demo-1", "Baldur's Gate 3", 132, 2),
        new(StoreId.Gog, "demo-2", "Cyberpunk 2077", 58, 14),
        new(StoreId.Gog, "demo-3", "Outer Wilds", 22, 80),
        new(StoreId.Gog, "demo-4", "The Witcher 3: Wild Hunt", 87, 200),
        new(StoreId.Epic, "demo-5", "Control", 18, 40),
        new(StoreId.Epic, "demo-6", "Subnautica", 29, 90),
        new(StoreId.Epic, "demo-7", "Death Stranding", 0, 0, IsInstalled: false),
        new(StoreId.Xbox, "demo-8", "Forza Horizon 5", 26, 7),
        new(StoreId.Xbox, "demo-9", "Ori and the Will of the Wisps", 14, 16),
        new(StoreId.Itch, "demo-10", "Minit", 3, 100),
        new(StoreId.Itch, "demo-11", "A Short Hike", 2, 120),
    ];

    /// <summary>As many as the list shows without scrolling. The page lets visitors press them.</summary>
    private const int GamesToOpen = 10;

    /// <summary>The shape of a TV, at the size couch mode is drawn for.</summary>
    private static readonly Size Tv = new(1440, 810);

    public static async Task RunAsync(
        ShellWindow window, ShellViewModel shell, AppServices services, Func<string, Task> capture)
    {
        await Task.Delay(TimeSpan.FromSeconds(8));
        PutOut(services);
        await shell.RefreshLibraryAsync();
        await Task.Delay(TimeSpan.FromSeconds(6));
        PutOut(services);

        shell.ShowHomeCommand.Execute(null);
        var home = (HomeViewModel)shell.Page;
        foreach (var spotlight in home.Spotlights)
        {
            await capture("home-" + spotlight.Name);
            home.NextCommand.Execute(null);
        }

        await OpenEachGameAsync(shell, services, "game-", capture);
        shell.ShowLibrary();
        await capture("covers");
        ((LibraryViewModel)shell.Page).ToggleListCommand.Execute(null);
        foreach (var game in ((LibraryViewModel)shell.Page).Shelves[0].Games.Take(GamesToOpen))
        {
            game.OpenCommand.Execute(null);
            await Task.Delay(TimeSpan.FromSeconds(1));
            await capture("list-" + game.Name);
        }

        ((LibraryViewModel)shell.Page).ToggleListCommand.Execute(null);
        shell.ShowFreeGamesCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(3));
        await capture("free-games");
        shell.ShowSettingsCommand.Execute(null);
        await capture("settings");

        // Outside the visible screen, so whoever takes the pictures can go on working.
        window.CouchMode.CoversScreen = false;
        (window.Width, window.Height) = (Tv.Width, Tv.Height);
        shell.ShowHomeCommand.Execute(null);
        shell.ToggleCouchModeCommand.Execute(null);
        await GoThroughCouchModeAsync(shell, services, capture);
        shell.ToggleCouchModeCommand.Execute(null);
    }

    private static async Task GoThroughCouchModeAsync(
        ShellViewModel shell, AppServices services, Func<string, Task> capture)
    {
        await Task.Delay(TimeSpan.FromSeconds(2));
        var home = (CouchHomeViewModel)shell.Page;
        foreach (var tile in home.Tiles)
        {
            await capture("couch-" + tile.Name);
            home.Move(1);
        }

        await OpenEachGameAsync(shell, services, "couch-game-", capture);
        shell.ShowLibraryCommand.Execute(null);
        await capture("couch-all");
        shell.ShowFreeGamesCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(3));
        await capture("couch-free-games");
        // Not the settings: in couch mode they count the games on this PC.
    }

    private static async Task OpenEachGameAsync(
        ShellViewModel shell, AppServices services, string start, Func<string, Task> capture)
    {
        foreach (var example in Library)
        {
            shell.OpenGame(services.Library.Entries.Single(entry => example.Is(entry.Game)).Game.Id);
            await capture(start + example.Name);
            shell.GoBack();
        }
    }

    /// <summary>Shows the made-up library and nothing else. A second time puts right what a scan changed.</summary>
    private static void PutOut(AppServices services)
    {
        foreach (var store in Library.GroupBy(example => example.Store))
        {
            services.Library.Apply(new StoreScan(store.Key, store.Select(example => example.AsFound()).ToList()));
        }

        foreach (var entry in services.Library.Entries.Where(entry => !Library.Any(example => example.Is(entry.Game))))
        {
            services.Library.Update(entry.Game.Id, game => game with { IsHidden = true });
        }

        foreach (var game in services.Library.Entries.Select(entry => entry.Game))
        {
            var example = Library.Single(example => example.Is(game));
            services.Library.SetPlayed(game.Id, TimeSpan.FromHours(example.Hours));
        }
    }

    private sealed record Example(
        StoreId Store, string Id, string Name, double Hours, int DaysAgo, bool IsInstalled = true)
    {
        public bool Is(Game game) => game.Store == Store && game.StoreGameId == Id;

        public FoundGame AsFound() => new()
        {
            StoreGameId = Id,
            Name = Name,
            IsInstalled = IsInstalled,
            LastPlayed = Hours > 0 ? DateTimeOffset.Now.AddDays(-DaysAgo) : null,
        };
    }
}
