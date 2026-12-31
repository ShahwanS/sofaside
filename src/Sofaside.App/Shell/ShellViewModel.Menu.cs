using System.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.FreeGames;
using Sofaside.App.Preferences;
using Sofaside.App.Shelves;
using Sofaside.App.Updates;
using Sofaside.Core.Games;
using Sofaside.Infrastructure.Updates;

namespace Sofaside.App.Shell;

/// <summary>The pages in the menu. Each one starts a new way back.</summary>
internal sealed partial class ShellViewModel
{
    public void ShowNeighbouringPage(int step)
    {
        if (!HasMenu)
        {
            return;
        }

        var pages = new List<(bool IsHere, Action Show)>
        {
            (IsHome, ShowHome), (IsLibrary, ShowLibrary), (IsFreeGames, ShowFreeGames), (IsSettings, ShowSettings),
        };
        // A page that isn't in the menu, such as a game's, counts as the first.
        var current = Math.Max(0, pages.FindIndex(page => page.IsHere));
        pages[Math.Clamp(current + step, 0, pages.Count - 1)].Show();
    }

    [RelayCommand]
    public void ShowHome() => StartAt(NewHome());

    [RelayCommand]
    public void ShowLibrary() => StartAt(NewLibrary());

    /// <summary>Shows letters to press, or puts them away again.</summary>
    public void SearchLibrary()
    {
        if (HasMenu)
        {
            if (!IsLibrary)
            {
                ShowLibrary();
            }

            ((LibraryViewModel)Page).ToggleSearching();
        }
    }

    partial void OnPageChanged(PageViewModel oldValue, PageViewModel newValue)
    {
        // There is none before the first page.
        oldValue?.PropertyChanged -= OnPagePropertyChanged;
        newValue.PropertyChanged += OnPagePropertyChanged;
    }

    private void OnPagePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LibraryViewModel.CanLeaveSearch))
        {
            OnPropertyChanged(nameof(CanGoBack));
        }
    }

    [RelayCommand]
    private void ShowFreeGames() => StartAt(new FreeGamesViewModel(_services, this));

    [RelayCommand]
    private void ShowSettings() => StartAt(new SettingsViewModel(_services, this));

    [RelayCommand]
    private void ReportProblem()
    {
        if (!_services.Launcher.TryOpen(new LaunchTarget(UpdateSource.ReportPage($"{AppUpdates.Current}"))))
        {
            Say("Couldn't open your browser.");
        }
    }

    private void StartAt(PageViewModel page)
    {
        Viewer = null;
        _visited.Clear();
        Page = page;
        Search = "";
    }
}
