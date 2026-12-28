using Alcove.App.Adding;
using Alcove.App.Couch;
using Alcove.App.Editing;
using Alcove.App.FreeGames;
using Alcove.App.GamePages;
using Alcove.App.Home;
using Alcove.App.Playing;
using Alcove.App.Preferences;
using Alcove.App.Shelves;
using Alcove.App.Startup;
using Alcove.App.Updates;
using Alcove.App.Welcome;
using Alcove.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Shell;

/// <summary>The window around the pages: where the user is, where they came from, and the search box.</summary>
internal sealed partial class ShellViewModel : ObservableObject, INavigator
{
    private readonly AppServices _services;
    private readonly Stack<PageViewModel> _visited = new();

    public ShellViewModel(AppServices services)
    {
        _services = services;
        Page = services.Settings.NeedsWelcome
            ? new WelcomeViewModel(services, this)
            : new HomeViewModel(services, this);
        services.Updater.Changed += (_, _) => Page.Refresh();
        services.OwnInstalls.MessageShown += (_, message) => Say(message);
        services.Updater.NewGamesFound += (_, _) => TellAboutNewGames();
    }

    public UpdateViewModel Update => _services.Update;

    /// <summary>Null in tests, which must not change the taskbar.</summary>
    public TaskbarShortcuts? Shortcuts { get; init; }

    /// <summary>Raised with a short message to show for a few seconds.</summary>
    public event EventHandler<string>? MessageShown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome), nameof(IsLibrary), nameof(IsFreeGames))]
    [NotifyPropertyChangedFor(nameof(IsSettings), nameof(CanGoBack), nameof(HasMenu), nameof(FillsScreen))]
    public partial PageViewModel Page { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanGoBack))]
    public partial ViewerViewModel? Viewer { get; private set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    /// <summary>Fills the screen with larger controls, for a controller and a sofa.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeskMode), nameof(FillsScreen))]
    public partial bool IsCouchMode { get; private set; }

    public bool IsDeskMode => !IsCouchMode;

    /// <summary>The first start has one path, so nothing leads away from it.</summary>
    public bool HasMenu => !_services.Settings.NeedsWelcome;

    public bool IsHome => Page is HomeViewModel or CouchHomeViewModel;

    /// <summary>In couch mode, some pages lie on a picture as large as the screen.</summary>
    public bool FillsScreen => IsCouchMode && Page is (CouchHomeViewModel or GameViewModel);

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
        await _services.Updater.UpdateAsync(cancellation);
        UpdateShortcuts();
    }

    private void UpdateShortcuts() => _ = Shortcuts?.UpdateAsync(_services.Library.Entries);

    private void TellAboutNewGames()
    {
        if (Page is not AddGamesViewModel and not WelcomeViewModel)
        {
            Say("Found games that aren't in your library yet. Add them from there.");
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
        if (!HasMenu)
        {
            return;
        }

        Action[] pages = [ShowHome, ShowLibrary, ShowFreeGames, ShowSettings];
        var current = IsSettings ? 3 : IsFreeGames ? 2 : IsLibrary ? 1 : 0;
        pages[Math.Clamp(current + step, 0, pages.Length - 1)]();
    }

    [RelayCommand]
    private void ToggleCouchMode() => IsCouchMode = !IsCouchMode;

    [RelayCommand]
    public void ShowHome() => StartAt(NewHome());

    [RelayCommand]
    public void ShowLibrary() => StartAt(new LibraryViewModel(_services, this));

    [RelayCommand]
    private void ShowFreeGames() => StartAt(new FreeGamesViewModel(_services, this));

    [RelayCommand]
    private void ShowSettings() => StartAt(new SettingsViewModel(_services, this));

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

    private PageViewModel NewHome() =>
        IsCouchMode ? new CouchHomeViewModel(_services, this) : new HomeViewModel(_services, this);

    /// <summary>Couch mode has a first page of its own, also for someone who goes back to it later.</summary>
    partial void OnIsCouchModeChanged(bool value)
    {
        var visited = _visited.Reverse().Select(ForThisMode).ToList();
        _visited.Clear();
        visited.ForEach(_visited.Push);
        Page = ForThisMode(Page);

        PageViewModel ForThisMode(PageViewModel page) =>
            page is HomeViewModel or CouchHomeViewModel ? NewHome() : page;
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
