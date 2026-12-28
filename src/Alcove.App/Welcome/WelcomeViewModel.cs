using System.IO;
using System.Runtime.InteropServices;
using System.Windows;
using Alcove.App.Accounts;
using Alcove.App.Controls;
using Alcove.App.Pictures;
using Alcove.App.Startup;
using Alcove.App.Updates;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Welcome;

/// <summary>
/// The very first page: what was found on this PC, and the few choices that matter. Nothing is looked up online and
/// nothing starts with Windows before the user has seen this.
/// </summary>
internal sealed partial class WelcomeViewModel(AppServices services, INavigator navigator) : PageViewModel
{
    private const int MostCovers = 24;
    private static readonly Rect ShelfArea = new(72, 96, 1296, 320);

    public StoreListViewModel Stores { get; } = new(services, navigator);

    public string Message => (services.Updater.Results.Count, services.Library.Entries.Count) switch
    {
        (0, _) => "Looking for your games…",
        (_, 0) => "No games found yet. They show up here as soon as you install one, from any store.",
        (_, 1) => "Found 1 game.",
        (_, var count) => $"Found {count} games, {InstalledCount} of them installed.",
    };

    public string OtherGames => services.NewGames.Count switch
    {
        0 => "Games without a store",
        1 => "1 game without a store",
        var count => $"{count} games without a store",
    };

    public string OtherGamesHint => services.NewGames.Count == 0
        ? "Choose a folder, and Alcove finds the games in it."
        : "Choose which ones to add.";

    public bool CanAddToStartMenu => services.StartMenu is not null;

    /// <summary>First what Alcove is, then the choices.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSettingUp))]
    public partial bool IsIntroducing { get; private set; } = true;

    public bool IsSettingUp => !IsIntroducing;

    /// <summary>The games found on this PC, which take their place on a shelf.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<CoverTile> Covers { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<CoverPlacement> Shelf { get; private set; } = [];

    [ObservableProperty]
    public partial bool CountHours { get; set; } = true;

    [ObservableProperty]
    public partial bool LookUpOnline { get; set; } = true;

    [ObservableProperty]
    public partial bool AddToStartMenu { get; set; } = true;

    public override void Refresh()
    {
        Stores.Refresh();
        FillShelf();
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(OtherGames));
        OnPropertyChanged(nameof(OtherGamesHint));
    }

    /// <summary>Stays as it is while the same games are found, so the covers are dealt only once.</summary>
    private void FillShelf()
    {
        var games = services.Library.Entries
            .Where(entry => !entry.Game.IsSoftware)
            .OrderByDescending(entry => entry.Played)
            .ThenByDescending(entry => entry.Game.IsInstalled)
            .Take(MostCovers)
            .ToList();
        if (games.Select(entry => entry.Game.Name).SequenceEqual(Covers.Select(cover => cover.Name)))
        {
            return;
        }

        // Everyone has hours in some games and none in most, so an hour is added to keep those visible.
        var shelf = CoverArrangements.Shelve(
            games.Select(entry => entry.Played.TotalHours + 1).ToList(), ShelfArea);
        Shelf = [];
        Covers = games.Zip(shelf, (entry, place) =>
            new CoverTile(entry.Game.Name, ArtworkSources.Cover(entry.Game), place.Width)).ToList();
        Shelf = shelf;
    }

    private int InstalledCount => services.Library.Entries.Count(entry => entry.Game.IsInstalled);

    [RelayCommand]
    private void GetStarted() => IsIntroducing = false;

    [RelayCommand]
    private void ShowOtherGames() => navigator.AddGames();

    [RelayCommand]
    private void Finish()
    {
        services.ChangeSettings(settings => settings with
        {
            NeedsWelcome = false,
            SeenVersion = AppUpdates.Current.ToString(),
            CountHoursInBackground = CountHours,
            LookUpGamesOnline = LookUpOnline,
        });
        if (AddToStartMenu)
        {
            CreateShortcut();
        }

        navigator.ShowHome();
        _ = navigator.RefreshLibraryAsync();
    }

    private void CreateShortcut()
    {
        try
        {
            services.StartMenu?.Create();
        }
        catch (Exception problem) when (problem is COMException or IOException or UnauthorizedAccessException)
        {
            services.Log.Write("Couldn't add Alcove to the Start menu", problem);
            navigator.Say("Couldn't add Alcove to the Start menu. Everything else is ready.");
        }
    }
}
