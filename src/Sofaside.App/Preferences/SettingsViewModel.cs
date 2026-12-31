using System.IO;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Data.Sqlite;
using Microsoft.Win32;
using Sofaside.App.Accounts;
using Sofaside.App.Input;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.App.Updates;
using Sofaside.Core;
using Sofaside.Core.Games;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.App.Preferences;

/// <summary>A few short tabs. Every change is saved at once, so there is no Save button.</summary>
internal sealed partial class SettingsViewModel : PageViewModel
{
    private readonly AppServices _services;
    private readonly INavigator _navigator;

    public SettingsViewModel(AppServices services, INavigator navigator)
    {
        _services = services;
        _navigator = navigator;
        Stores = new StoreListViewModel(services, navigator);
        RemovedGames = ListRemoved();
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsGeneral), nameof(IsLibrary), nameof(IsStores), nameof(IsBackup))]
    public partial SettingsTab Tab { get; private set; }

    public bool IsGeneral => Tab == SettingsTab.General;

    public bool IsLibrary => Tab == SettingsTab.Library;

    public bool IsStores => Tab == SettingsTab.Stores;

    public bool IsBackup => Tab == SettingsTab.Backup;

    public UpdateViewModel Update => _services.Update;

    public StoreListViewModel Stores { get; }

    public ScanViewModel Scan => _services.Scan;

    public ControllerInfo Controller => _services.Controller;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRemovedGames))]
    public partial IReadOnlyList<RemovedGameViewModel> RemovedGames { get; private set; }

    public bool HasRemovedGames => RemovedGames.Count > 0;

    public bool CountHours
    {
        get => _services.Settings.CountHoursInBackground;
        set => _services.ChangeSettings(settings => settings with { CountHoursInBackground = value });
    }

    /// <summary>False where Sofaside mustn't change anything in Windows.</summary>
    public bool CanStartWithWindows => _services.Choices is not null;

    public bool StartsWithWindows
    {
        get => _services.Choices?.StartsWithWindows == true;
        set => _services.Choices?.StartsWithWindows = value;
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

    public string InstallFolder => _services.Settings.InstallFolder
        ?? InstallLocation.Suggest(StoreId.Gog, _services.Library.Entries);

    public bool HasSmallCovers => _services.Settings.CoverWidth < 150;

    public bool HasMediumCovers => _services.Settings.CoverWidth is >= 150 and < 190;

    public bool HasLargeCovers => _services.Settings.CoverWidth >= 190;

    public override void Refresh() => Stores.Refresh();

    private List<RemovedGameViewModel> ListRemoved() => _services.Library.HiddenGames
        .OrderBy(game => game.Name, StringComparer.CurrentCultureIgnoreCase)
        .Select(game => new RemovedGameViewModel(game.Name, new RelayCommand(() => PutBack(game))))
        .ToList();

    private void PutBack(Game game)
    {
        _services.Library.Update(game.Id, removed => removed with { IsHidden = false });
        RemovedGames = ListRemoved();
    }

    [RelayCommand]
    private void ShowTab(SettingsTab tab) => Tab = tab;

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
    private void ChooseInstallFolder()
    {
        var dialog = new OpenFolderDialog { Title = "Choose where new games go" };
        if (dialog.ShowDialog() == true)
        {
            _services.ChangeSettings(settings => settings with { InstallFolder = dialog.FolderName });
            OnPropertyChanged(nameof(InstallFolder));
        }
    }

    [RelayCommand]
    private void RestoreBackup()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose a backup",
            Filter = "Sofaside backups (*.db)|*.db",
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

            _navigator.Say("That file isn't a Sofaside backup.");
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            _services.Log.Write("Couldn't prepare the backup", problem);
            _navigator.Say("Couldn't read that backup.");
        }
    }

    [RelayCommand]
    private void ShowWhatsNew() => _navigator.ShowWhatsNew();

    [RelayCommand]
    private void OpenProjectPage() => _services.Launcher.TryOpen(new LaunchTarget(UpdateSource.ProjectPage));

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
