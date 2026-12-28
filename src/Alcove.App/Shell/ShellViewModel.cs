using Alcove.App.Adding;
using Alcove.App.Editing;
using Alcove.App.FreeGames;
using Alcove.App.GamePages;
using Alcove.App.Home;
using Alcove.App.Playing;
using Alcove.App.Preferences;
using Alcove.App.Shelves;
using Alcove.App.Startup;
using Alcove.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Shell;

/// <summary>The window around the pages: where the user is, where they came from, and the search box.</summary>
internal sealed partial class ShellViewModel : ObservableObject, INavigator
{
    private readonly AppServices _services;
    private readonly Stack<PageViewModel> _visited = new();
    private IReadOnlyList<StoreResult> _lastResults = [];

    public ShellViewModel(AppServices services)
    {
        _services = services;
        Page = new HomeViewModel(services, this);
    }

    /// <summary>Null in tests, which must not change the taskbar.</summary>
    public TaskbarShortcuts? Shortcuts { get; init; }

    /// <summary>Raised with a short message to show for a few seconds.</summary>
    public event EventHandler<string>? MessageShown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome), nameof(IsLibrary), nameof(IsFreeGames))]
    [NotifyPropertyChangedFor(nameof(IsSettings), nameof(CanGoBack))]
    public partial PageViewModel Page { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoBack))]
    public partial ViewerViewModel? Viewer { get; private set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>Fills the screen with larger controls, for a controller and a sofa.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeskMode))]
    public partial bool IsCouchMode { get; private set; }

    public bool IsDeskMode => !IsCouchMode;

    public bool IsHome => Page is HomeViewModel;

    public bool IsLibrary => Page is LibraryViewModel;

    public bool IsFreeGames => Page is FreeGamesViewModel;

    public bool IsSettings => Page is SettingsViewModel;

    public bool CanGoBack => _visited.Count > 0 || Viewer is not null;

    /// <summary>Does what Alcove was started for, if anything.</summary>
    public void Start(StartRequest request)
    {
        IsCouchMode |= request.CouchMode;
        if (request.Game is not { } id)
        {
            return;
        }

        if (_services.Library.Find(id) is null)
        {
            Say("That game isn't in your library any more.");
            return;
        }

        _services.Launcher.RefreshPlaying();
        OpenGame(id);
        Page.PlayButton?.PressCommand.Execute(null);
    }

    public void OpenGame(Guid id)
    {
        if (_services.Library.Find(id) is { } entry)
        {
            GoTo(new GameViewModel(_services, this, entry));
        }
    }

    public void EditGame(Guid id)
    {
        if (_services.Library.Find(id) is { } entry)
        {
            GoTo(new EditGameViewModel(_services, this, entry.Game));
        }
    }

    public void AddGames() => GoTo(new AddGamesViewModel(_services, this));

    public void ShowGenre(string genre) => ShowFiltered(new LibraryViewModel(_services, this) { Genre = genre });

    public void ShowCollection(string collection) =>
        ShowFiltered(new LibraryViewModel(_services, this) { Collection = collection });

    public void ShowScreenshots(IReadOnlyList<string> screenshots, int first) =>
        Viewer = new ScreenshotViewModel(screenshots, first);

    public void ShowTrailers(IReadOnlyList<Trailer> trailers, int first) =>
        Viewer = new TrailerViewModel(trailers, first, _services.Folders.WebPlayer);

    public void Say(string message) => MessageShown?.Invoke(this, message);

    /// <summary>Reads every store again and shows what changed.</summary>
    public async Task RefreshLibraryAsync(CancellationToken cancellation = default)
    {
        _lastResults = await _services.Refresher.ReadAllAsync(cancellation);
        foreach (var scan in _lastResults.Select(result => result.Scan).OfType<Core.Stores.StoreScan>())
        {
            _services.Library.Apply(scan);
        }

        ShowChanges();
        await AddOwnedGamesAsync(cancellation);
        await FindNewGamesAsync(cancellation);
        await _services.RefreshWishlistAsync(() => Page.Refresh(), cancellation);
        if (await _services.FindMissingCoversAsync(cancellation))
        {
            Page.Refresh();
        }
    }

    /// <summary>What is on this PC shows at once. What the user's accounts say comes a moment later.</summary>
    private async Task AddOwnedGamesAsync(CancellationToken cancellation)
    {
        foreach (var owned in await _services.Accounts.FindGamesAsync(cancellation))
        {
            // Without knowing what is installed, taking these in would make every game look uninstalled.
            var local = _lastResults.First(result => result.Store.Id == owned.Store);
            if (!local.Failed)
            {
                var scan = local.Scan ?? new Core.Stores.StoreScan(owned.Store, []);
                _services.Library.Apply(scan.WithOwned(owned.Games));
            }
        }

        ShowChanges();
        UpdateShortcuts();
    }

    private void UpdateShortcuts() => _ = Shortcuts?.UpdateAsync(_services.Library.Entries);

    private async Task FindNewGamesAsync(CancellationToken cancellation)
    {
        if (!await _services.NewGames.RefreshAsync(cancellation))
        {
            return;
        }

        Page.Refresh();
        if (Page is not AddGamesViewModel)
        {
            Say("Found games that aren't in your library yet. Add them from there.");
        }
    }

    private void ShowChanges()
    {
        if (Page is SettingsViewModel)
        {
            Page = new SettingsViewModel(_services, this, _lastResults) { ScrollPosition = Page.ScrollPosition };
        }
        else
        {
            Page.Refresh();
        }
    }

    /// <summary>Called every few seconds while the window is visible.</summary>
    public async Task RefreshInstallsAsync(CancellationToken cancellation)
    {
        switch (await _services.Installs.RefreshAsync())
        {
            case InstallChange.Games:
                await RefreshLibraryAsync(cancellation);
                break;
            case InstallChange.Progress:
                Page.PlayButton?.Refresh();
                break;
        }
    }

    /// <summary>Called every few seconds while the window is visible.</summary>
    /// <param name="wasAway">True after a break, when a game may have come and gone unnoticed.</param>
    public void RefreshHours(bool wasAway = false)
    {
        if (_services.Launcher.RefreshPlaying() || wasAway)
        {
            _services.Library.RefreshHours();
            Page.Refresh();
            UpdateShortcuts();
        }
    }

    public void ShowNeighbouringPage(int step)
    {
        Action[] pages = [ShowHome, ShowLibrary, ShowFreeGames, ShowSettings];
        var current = IsSettings ? 3 : IsFreeGames ? 2 : IsLibrary ? 1 : 0;
        pages[Math.Clamp(current + step, 0, pages.Length - 1)]();
    }

    [RelayCommand]
    private void ToggleCouchMode() => IsCouchMode = !IsCouchMode;

    [RelayCommand]
    private void ShowHome() => StartAt(new HomeViewModel(_services, this));

    [RelayCommand]
    private void ShowLibrary() => StartAt(new LibraryViewModel(_services, this));

    [RelayCommand]
    private void ShowFreeGames() => StartAt(new FreeGamesViewModel(_services, this));

    [RelayCommand]
    private void ShowSettings() => StartAt(new SettingsViewModel(_services, this, _lastResults));

    [RelayCommand]
    public void GoBack()
    {
        if (Viewer is not null)
        {
            Viewer = null;
        }
        else if (_visited.TryPop(out var previous))
        {
            Page = previous;
            Page.Refresh();
            Search = (Page as LibraryViewModel)?.Search ?? "";
        }
    }

    [RelayCommand]
    private void SurpriseMe()
    {
        var games = _services.Library.Entries.Where(entry => !entry.Game.IsSoftware).ToList();
        var unexplored = games.Where(entry => entry.Played < TimeSpan.FromHours(1)).ToList();
        var pool = unexplored.Count > 0 ? unexplored : games;
        if (pool.Count > 0)
        {
            OpenGame(pool[Random.Shared.Next(pool.Count)].Game.Id);
        }
    }

    partial void OnSearchChanged(string value)
    {
        if (Page is not LibraryViewModel library)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return;
            }

            library = new LibraryViewModel(_services, this);
            GoTo(library);
        }

        // Going back to a search puts its words in the box again; the page is already right.
        if (library.Search == value)
        {
            return;
        }

        library.ScrollPosition = 0;
        library.Search = value;
    }

    private void ShowFiltered(LibraryViewModel library)
    {
        GoTo(library);
        Search = "";
    }

    private void GoTo(PageViewModel page)
    {
        Viewer = null;
        _visited.Push(Page);
        Page = page;
    }

    private void StartAt(PageViewModel page)
    {
        Viewer = null;
        _visited.Clear();
        Page = page;
        Search = "";
    }
}
