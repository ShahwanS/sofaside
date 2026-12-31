using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Adding;
using Sofaside.App.Couch;
using Sofaside.App.Editing;
using Sofaside.App.FreeGames;
using Sofaside.App.GamePages;
using Sofaside.App.Home;
using Sofaside.App.Input;
using Sofaside.App.Preferences;
using Sofaside.App.Shelves;
using Sofaside.App.Startup;
using Sofaside.App.Updates;
using Sofaside.App.Welcome;
using Sofaside.App.WhatsNew;
using Sofaside.Core.Discovery;
using Sofaside.Core.Games;

namespace Sofaside.App.Shell;

/// <summary>The window around the pages: where the user is, where they came from, and the search box.</summary>
internal sealed partial class ShellViewModel : ObservableObject, INavigator
{
    private readonly AppServices _services;
    private readonly PageHistory _visited = new();
    private LibraryViewModel? _library;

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

    public ControllerInfo Controller => _services.Controller;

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
    [NotifyPropertyChangedFor(nameof(IsDeskMode), nameof(FillsScreen), nameof(CanGoBack))]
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

    public bool CanGoBack => !_visited.IsEmpty || Viewer is not null || IsInCouchSearch;

    private bool IsInCouchSearch => IsCouchMode && Page is LibraryViewModel { CanLeaveSearch: true };

    /// <summary>Does what Sofaside was started for, if anything.</summary>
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

        _services.Launcher.Refresh();
        OpenGame(id);
        Page.PlayButton?.PressCommand.Execute(null);
    }

    /// <summary>Once after each update with news. Someone who came to play a game sees it later.</summary>
    private void TellWhatsNew()
    {
        if (_services.TakeUnreadNews())
        {
            ShowWhatsNew();
        }
    }

    public void OpenGame(Guid id)
    {
        if (IsDeskMode && Page is LibraryViewModel { IsList: true } list)
        {
            Viewer = null;
            list.Choose(id);
        }
        else if (_services.Library.Find(id) is { } entry)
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

    public void RemoveGame(Guid id)
    {
        _services.Library.Update(id, game => game with { IsHidden = true });
        Say($"{_services.Library.Find(id)!.Game.Name} is out of your library. Settings can put it back.");
        if (Page is GameViewModel page && page.Id == id)
        {
            GoBack();
            return;
        }

        Page.Refresh();
    }

    public void AddGames() => GoTo(new AddGamesViewModel(_services, this));

    public void ShowWhatsNew() => GoTo(new WhatsNewViewModel(this));

    public void ShowGenre(string genre) => ShowFiltered(library => library.Genre = genre);

    public void ShowCollection(string collection) => ShowFiltered(library => library.Collection = collection);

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

    [RelayCommand]
    private void ToggleCouchMode() => IsCouchMode = !IsCouchMode;

    /// <summary>Never leaves the page, also when a key arrives twice: from the browser and from the window.</summary>
    [RelayCommand]
    private void CloseViewer() => Viewer = null;

    [RelayCommand]
    public void GoBack()
    {
        if (Question is not null)
        {
            Question = null;
        }
        else if (Viewer is not null)
        {
            Viewer = null;
        }
        else if (IsInCouchSearch)
        {
            ((LibraryViewModel)Page).LeaveSearch();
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

    /// <summary>A list opens at the game that was beside it the last time.</summary>
    private LibraryViewModel NewLibrary() =>
        _library = new LibraryViewModel(_services, this, _library?.Chosen?.Id);

    private PageViewModel NewHome() =>
        IsCouchMode ? new CouchHomeViewModel(_services, this) : new HomeViewModel(_services, this);

    /// <summary>Couch mode has a first page of its own, also for someone who goes back to it later.</summary>
    partial void OnIsCouchModeChanged(bool value)
    {
        _visited.Replace(ForThisMode);
        Page = ForThisMode(Page);
        Search = (Page as LibraryViewModel)?.Search ?? "";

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

            library = NewLibrary();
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

    private void ShowFiltered(Action<LibraryViewModel> filter)
    {
        var library = NewLibrary();
        filter(library);
        GoTo(library);
        Search = "";
    }

    private void GoTo(PageViewModel page)
    {
        Viewer = null;
        _visited.Add(Page);
        Page = page;
    }
}
