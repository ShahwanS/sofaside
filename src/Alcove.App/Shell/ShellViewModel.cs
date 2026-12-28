using Alcove.App.Adding;
using Alcove.App.Couch;
using Alcove.App.Editing;
using Alcove.App.FreeGames;
using Alcove.App.GamePages;
using Alcove.App.Home;
using Alcove.App.Preferences;
using Alcove.App.Recaps;
using Alcove.App.Shelves;
using Alcove.App.Startup;
using Alcove.App.Updates;
using Alcove.App.Welcome;
using Alcove.App.WhatsNew;
using Alcove.Core.Discovery;
using Alcove.Core.Games;
using Alcove.Core.Recaps;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Shell;

/// <summary>The window around the pages: where the user is, where they came from, and the search box.</summary>
internal sealed partial class ShellViewModel : ObservableObject, INavigator
{
    private readonly AppServices _services;
    private readonly PageHistory _visited = new();

    public ShellViewModel(AppServices services)
    {
        _services = services;
        Recap = new RecapOffer(services);
        Page = services.Settings.NeedsWelcome
            ? new WelcomeViewModel(services, this)
            : new HomeViewModel(services, this);
        services.Updater.Changed += (_, _) => Page.Refresh();
        services.OwnInstalls.MessageShown += (_, message) => Say(message);
        services.Updater.NewGamesFound += (_, _) => TellAboutNewGames();
    }

    public UpdateViewModel Update => _services.Update;

    public RecapOffer Recap { get; }

    /// <summary>Null in tests, which must not change the taskbar.</summary>
    public TaskbarShortcuts? Shortcuts { get; init; }

    /// <summary>Raised with a short message to show for a few seconds.</summary>
    public event EventHandler<string>? MessageShown;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsHome), nameof(IsLibrary), nameof(IsFreeGames))]
    [NotifyPropertyChangedFor(nameof(IsSettings), nameof(CanGoBack), nameof(HasMenu), nameof(FillsScreen))]
    [NotifyPropertyChangedFor(nameof(IsRecap))]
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
    public bool FillsScreen => IsCouchMode && Page is (CouchHomeViewModel or GameViewModel or RecapViewModel);

    public bool IsLibrary => Page is LibraryViewModel;

    public bool IsFreeGames => Page is FreeGamesViewModel;

    public bool IsRecap => Page is RecapViewModel;

    public bool IsSettings => Page is SettingsViewModel;

    public bool CanGoBack => !_visited.IsEmpty || Viewer is not null;

    /// <summary>Does what Alcove was started for, if anything.</summary>
    public void Start(StartRequest request)
    {
        IsCouchMode |= request.CouchMode;
        if (request.Game is not { } id)
        {
            TellWhatsNew();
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

    /// <summary>Once after each update with news. Someone who came to play a game sees it later.</summary>
    private void TellWhatsNew()
    {
        var settings = _services.Settings;
        if (!settings.NeedsWelcome && ReleaseNotes.HasNewsSince(settings.SeenVersion, AppUpdates.Current))
        {
            ShowWhatsNew();
            _services.ChangeSettings(before => before with { SeenVersion = AppUpdates.Current.ToString() });
        }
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

    public void ShowWhatsNew() => GoTo(new WhatsNewViewModel(this));

    [RelayCommand]
    public void ShowRecap()
    {
        var recap = Recap.LookBack();
        if (!recap.IsWorthShowing)
        {
            Say($"Play {YearRecap.FewestGames} games first. Then there is something to look back at.");
        }
        else if (!IsRecap)
        {
            GoTo(new RecapViewModel(recap, _services, this));
        }
    }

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

    public void UpdateShortcuts() => _ = Shortcuts?.UpdateAsync(_services.Library.Entries);

    private void TellAboutNewGames()
    {
        if (Page is not AddGamesViewModel and not WelcomeViewModel)
        {
            Say("Found games that aren't in your library yet. Add them from there.");
        }
    }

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
        if (Recap.IsInMenu)
        {
            pages.Insert(pages.Count - 1, (IsRecap, ShowRecap));
        }

        // A page that isn't in the menu, such as a game's, counts as the first.
        var current = Math.Max(0, pages.FindIndex(page => page.IsHere));
        pages[Math.Clamp(current + step, 0, pages.Count - 1)].Show();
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
        else if (_visited.Leave() is { } previous)
        {
            Page = previous;
            Page.Refresh();
            Search = (Page as LibraryViewModel)?.Search ?? "";
        }
    }

    [RelayCommand]
    private void SurpriseMe()
    {
        if (Surprise.Choose(_services.Library.Entries, Random.Shared) is { } game)
        {
            OpenGame(game.Id);
        }
    }

    private PageViewModel NewHome() =>
        IsCouchMode ? new CouchHomeViewModel(_services, this) : new HomeViewModel(_services, this);

    /// <summary>Couch mode has a first page of its own, also for someone who goes back to it later.</summary>
    partial void OnIsCouchModeChanged(bool value)
    {
        _visited.Replace(ForThisMode);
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
        _visited.Add(Page);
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
