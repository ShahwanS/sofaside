using CommunityToolkit.Mvvm.Input;
using Sofaside.App.FreeGames;
using Sofaside.App.Preferences;
using Sofaside.App.Shelves;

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

    [RelayCommand]
    private void ShowFreeGames() => StartAt(new FreeGamesViewModel(_services, this));

    [RelayCommand]
    private void ShowSettings() => StartAt(new SettingsViewModel(_services, this));

    private void StartAt(PageViewModel page)
    {
        Viewer = null;
        _visited.Clear();
        Page = page;
        Search = "";
    }
}
