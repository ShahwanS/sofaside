using System.IO;
using System.Runtime.InteropServices;
using Alcove.App.Accounts;
using Alcove.App.Startup;
using Alcove.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Welcome;

/// <summary>
/// The very first page: what was found on this PC, and the few choices that matter. Nothing is looked up online and
/// nothing starts with Windows before the user has seen this.
/// </summary>
internal sealed partial class WelcomeViewModel(AppServices services, INavigator navigator) : PageViewModel
{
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

    public bool HasSteam => services.Library.Entries.Any(entry => entry.Game.Store == StoreId.Steam);

    public bool CanAddToStartMenu => services.StartMenu is not null;

    [ObservableProperty]
    public partial bool CountHours { get; set; } = true;

    [ObservableProperty]
    public partial bool LookUpOnline { get; set; } = true;

    [ObservableProperty]
    public partial bool StartSteamEarly { get; set; } = true;

    [ObservableProperty]
    public partial bool AddToStartMenu { get; set; } = true;

    public override void Refresh()
    {
        Stores.Refresh();
        OnPropertyChanged(nameof(Message));
        OnPropertyChanged(nameof(OtherGames));
        OnPropertyChanged(nameof(OtherGamesHint));
        OnPropertyChanged(nameof(HasSteam));
    }

    private int InstalledCount => services.Library.Entries.Count(entry => entry.Game.IsInstalled);

    [RelayCommand]
    private void ShowOtherGames() => navigator.AddGames();

    [RelayCommand]
    private void Finish()
    {
        services.ChangeSettings(settings => settings with
        {
            NeedsWelcome = false,
            CountHoursInBackground = CountHours,
            LookUpGamesOnline = LookUpOnline,
            StartSteamEarly = StartSteamEarly,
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
