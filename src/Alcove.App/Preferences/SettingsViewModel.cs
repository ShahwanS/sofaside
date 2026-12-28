using System.IO;
using System.Windows;
using Alcove.App.Accounts;
using Alcove.App.Playing;
using Alcove.App.Startup;
using Alcove.Core;
using Alcove.Core.Games;
using Alcove.Core.Stores;
using Alcove.Infrastructure.Discord;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;

namespace Alcove.App.Preferences;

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
            .Select(Describe)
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

    public bool StartSteamEarly
    {
        get => _services.Settings.StartSteamEarly;
        set => _services.ChangeSettings(settings => settings with { StartSteamEarly = value });
    }

    public static bool CanShowInDiscord => DiscordStatus.IsAvailable;

    public bool ShowInDiscord
    {
        get => _services.Settings.ShowInDiscord;
        set => _services.ChangeSettings(settings => settings with { ShowInDiscord = value });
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

    private StoreStatusViewModel Describe(StoreResult result)
    {
        var store = result.Store.Id;
        var account = _services.Accounts.Find(store);
        var status = account is null ? null : _services.Accounts.StatusOf(store);
        IRelayCommand command = status?.State is AccountState.SignedIn or AccountState.Unreachable
            ? new RelayCommand(() => SignOut(account!))
            : new AsyncRelayCommand(() => SignInAsync(account!));
        return StoreStatusViewModel.Create(result, status, command);
    }

    private async Task SignInAsync(IStoreAccount account)
    {
        if (SignInWindow.Ask(account, _services.Folders.SignInBrowser) is not { } code)
        {
            return;
        }

        if (!await _services.Accounts.SignInAsync(account, code))
        {
            _navigator.Say($"{account.DisplayName} didn't accept the sign-in. Try again in a moment.");
            return;
        }

        _navigator.Say($"Signed in to {account.DisplayName}. Getting your games…");
        await _navigator.RefreshLibraryAsync();
        var count = _services.Library.Entries.Count(entry => entry.Game.Store == account.Store);
        _navigator.Say(_services.Accounts.StatusOf(account.Store).State == AccountState.SignedIn
            ? $"{account.DisplayName} is up to date: {count} games."
            : $"{account.DisplayName} didn't send your games. Alcove tries again later.");
    }

    private void SignOut(IStoreAccount account)
    {
        _services.Accounts.SignOut(account.Store);
        _navigator.Say($"Signed out of {account.DisplayName}. Your games stay in the library.");
        _ = _navigator.RefreshLibraryAsync();
    }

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
    private void RestoreBackup()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a backup",
            Filter = "Alcove backups (*.db)|*.db",
            InitialDirectory = _services.Backups.Folder,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        const string question = "Go back to this backup? Games, hours, order and settings return to how they were "
            + "then. What you have now is kept in the backups folder as before-restore.db.";
        if (MessageBox.Show(question, "Restore a backup", MessageBoxButton.OKCancel) == MessageBoxResult.OK)
        {
            Restore(dialog.FileName);
        }
    }

    private void Restore(string file)
    {
        try
        {
            if (_services.Backups.TryRestoreAtNextStart(file))
            {
                _services.Restart();
                return;
            }

            _navigator.Say("That file isn't an Alcove backup.");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            _services.Log.Write("Couldn't prepare the backup", problem);
            _navigator.Say("Couldn't read that backup.");
        }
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
