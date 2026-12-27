using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Shelf.App.Playing;
using Shelf.App.Startup;
using Shelf.Core;
using Shelf.Core.Games;

namespace Shelf.App.Preferences;

/// <summary>One short page. Every change is saved at once, so there is no Save button.</summary>
internal sealed partial class SettingsViewModel : PageViewModel
{
    private readonly AppServices _services;
    private readonly INavigator _navigator;

    public SettingsViewModel(AppServices services, INavigator navigator, IReadOnlyList<StoreResult> results)
    {
        _services = services;
        _navigator = navigator;
        Stores = results
            .Where(result => result.Store.Id != StoreId.Manual)
            .Select(result => new StoreStatusViewModel(result.Store.DisplayName, Describe(result)))
            .ToList();
        HiddenGames = ListHidden();
    }

    public IReadOnlyList<StoreStatusViewModel> Stores { get; }

    [ObservableProperty]
    public partial IReadOnlyList<HiddenGameViewModel> HiddenGames { get; private set; }

    public bool CountHours
    {
        get => _services.Settings.CountHoursInBackground;
        set => _services.ChangeSettings(settings => settings with { CountHoursInBackground = value });
    }

    public bool LookUpOnline
    {
        get => _services.Settings.LookUpGamesOnline;
        set => _services.ChangeSettings(settings => settings with { LookUpGamesOnline = value });
    }

    public bool UseController
    {
        get => _services.Settings.UseController;
        set => _services.ChangeSettings(settings => settings with { UseController = value });
    }

    public bool StaysOpen => _services.Settings.WhenGameStarts == WhenGameStarts.Stay;

    public bool Minimises => _services.Settings.WhenGameStarts == WhenGameStarts.Minimise;

    public bool Closes => _services.Settings.WhenGameStarts == WhenGameStarts.Close;

    public bool HasSmallCovers => _services.Settings.CoverWidth < 150;

    public bool HasMediumCovers => _services.Settings.CoverWidth is >= 150 and < 190;

    public bool HasLargeCovers => _services.Settings.CoverWidth >= 190;

    private static string Describe(StoreResult result) => result switch
    {
        { Failed: true } => "Couldn't be read. Showing the last known games.",
        { Scan: null } => "Not on this PC",
        { Scan.Games: var games } when games.Count(game => game.IsInstalled) is var installed =>
            installed == 1 ? "1 game installed" : $"{installed} games installed",
        _ => "",
    };

    private List<HiddenGameViewModel> ListHidden() => _services.Library.HiddenGames
        .OrderBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase)
        .Select(game => new HiddenGameViewModel(game.Name, new RelayCommand(() => ShowAgain(game))))
        .ToList();

    private void ShowAgain(Game game)
    {
        _services.Library.Update(game.Id, hidden => hidden with { IsHidden = false });
        HiddenGames = ListHidden();
    }

    [RelayCommand]
    private void ChooseWhenGameStarts(WhenGameStarts choice)
    {
        _services.ChangeSettings(settings => settings with { WhenGameStarts = choice });
        OnPropertyChanged(nameof(StaysOpen));
        OnPropertyChanged(nameof(Minimises));
        OnPropertyChanged(nameof(Closes));
    }

    [RelayCommand]
    private void ChooseCoverWidth(double width)
    {
        _services.ChangeSettings(settings => settings with { CoverWidth = width });
        OnPropertyChanged(nameof(HasSmallCovers));
        OnPropertyChanged(nameof(HasMediumCovers));
        OnPropertyChanged(nameof(HasLargeCovers));
    }

    [RelayCommand]
    private void OpenBackups()
    {
        try
        {
            _services.Backups.KeepDaily(DateOnly.FromDateTime(DateTime.Now));
            _services.Launcher.TryOpen(new LaunchTarget(_services.Backups.Folder));
        }
        catch (Exception problem) when (problem is IOException or SqliteException)
        {
            _services.Log.Write("Couldn't make a backup", problem);
            _navigator.Say("Couldn't make a backup. Check that the disk isn't full.");
        }
    }
}
