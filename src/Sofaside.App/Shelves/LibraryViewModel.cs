using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Controls;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Ordering;
using Sofaside.Core.Text;

namespace Sofaside.App.Shelves;

/// <summary>Every game, one shelf per store, in the user's own order unless they pick another.</summary>
internal sealed partial class LibraryViewModel : PageViewModel
{
    private readonly AppServices _services;
    private readonly INavigator _navigator;
    private readonly StoreTabViewModel _everything = new(null, "All") { IsSelected = true };
    private StoreTabViewModel _tab;

    /// <param name="services">The app's parts.</param>
    /// <param name="navigator">Opens other pages.</param>
    /// <param name="chosen">The game that was beside the list before, if any.</param>
    public LibraryViewModel(AppServices services, INavigator navigator, Guid? chosen = null)
    {
        _services = services;
        _navigator = navigator;
        _tab = _everything;
        Tabs = BuildTabs();
        if (IsList && chosen is { } id)
        {
            Choose(id);
        }

        InstalledOnly = services.Settings.InstalledOnly;
        Fill(isNarrowed: true);
    }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(StoreChoices), nameof(StoreName))]
    public partial ReorderableList<StoreTabViewModel> Tabs { get; private set; }

    [ObservableProperty]
    public partial IReadOnlyList<StoreShelfViewModel> Shelves { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(SortName))]
    public partial IReadOnlyList<SortOptionViewModel> SortOptions { get; private set; } = [];

    public string SortName => SortOptions.FirstOrDefault(option => option.IsSelected)?.Name ?? "";

    /// <summary>Set instead of shelves when nothing matches.</summary>
    [ObservableProperty]
    public partial string? EmptyMessage { get; private set; }

    [ObservableProperty]
    public partial bool InstalledOnly { get; set; }

    [ObservableProperty]
    public partial string? Genre { get; set; }

    [ObservableProperty]
    public partial string? Collection { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CollectionFilterViewModel> Collections { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasWords), nameof(CanLeaveSearch))]
    public partial string Search { get; set; } = "";

    public StoreTabViewModel Everything => _everything;

    public string AddText => _services.NewGames.Count switch
    {
        0 => "Add games",
        1 => "Add 1 new game",
        var count => $"Add {count} new games",
    };

    /// <summary>Beside the plus, and only while there is something to add.</summary>
    public string NewText => _services.NewGames.Count is > 0 and var count ? $"  {count} new" : "";

    public double CoverWidth => _services.Settings.CoverWidth;

    public override void Refresh()
    {
        Tabs = BuildTabs();
        OnPropertyChanged(nameof(AddText));
        OnPropertyChanged(nameof(NewText));
        Fill();
        Chosen?.Refresh();
    }

    partial void OnGenreChanged(string? value) => Fill(isNarrowed: true);

    partial void OnCollectionChanged(string? value) => Fill(isNarrowed: true);

    partial void OnSearchChanged(string value) => Fill();

    partial void OnInstalledOnlyChanged(bool value)
    {
        _services.ChangeSettings(settings => settings with { InstalledOnly = value });
        Fill(isNarrowed: true);
    }

    [RelayCommand]
    private void ShowTab(StoreTabViewModel tab)
    {
        _tab.IsSelected = false;
        tab.IsSelected = true;
        _tab = tab;
        OnPropertyChanged(nameof(StoreName));
        Fill(isNarrowed: true);
    }

    [RelayCommand]
    private void SortBy(SortOptionViewModel option)
    {
        _services.ChangeSettings(settings => settings with { Sort = option.Sort });
        Fill();
    }

    [RelayCommand]
    private void ToggleInstalledOnly() => InstalledOnly = !InstalledOnly;

    /// <summary>Pressing the chosen collection again shows everything.</summary>
    [RelayCommand]
    private void ShowCollection(string name) => Collection = Collection == name ? null : name;

    [RelayCommand]
    private void ClearGenre() => Genre = null;

    [RelayCommand]
    private void AddGames() => _navigator.AddGames();

    private ReorderableList<StoreTabViewModel> BuildTabs()
    {
        var tabs = _services.Library.Stores()
            .Select(store => new StoreTabViewModel(store, _services.Launcher.StoreName(store))
            {
                IsSelected = _tab.Store == store,
            })
            .ToList();
        _tab = tabs.FirstOrDefault(tab => tab.IsSelected) ?? _everything;
        _everything.IsSelected = _tab == _everything;
        return new ReorderableList<StoreTabViewModel>(tabs, SaveStoreOrder);
    }

    private void SaveStoreOrder(IReadOnlyList<StoreTabViewModel> tabs)
    {
        _services.Library.SetStoreOrder(tabs.Select(tab => tab.Store!.Value).ToList());
        Fill();
    }

    private void Fill(bool isNarrowed = false)
    {
        var sort = _services.Settings.Sort;
        SortOptions =
        [
            new(LibrarySort.MyOrder, "My order", sort == LibrarySort.MyOrder),
            new(LibrarySort.MostPlayed, "Most played", sort == LibrarySort.MostPlayed),
            new(LibrarySort.Recent, "Recent", sort == LibrarySort.Recent),
            new(LibrarySort.Name, "A to Z", sort == LibrarySort.Name),
        ];

        var collections = _services.Library.Collections();
        if (Collection is not null && !collections.Contains(Collection))
        {
            // Its last game was taken out. Setting this fills the page again.
            Collection = null;
            return;
        }

        Collections = collections.Select(name => new CollectionFilterViewModel(name, name == Collection)).ToList();

        // A search looks everywhere, whichever tab is open.
        var words = TitleMatcher.Simplify(Search);
        var shelves = _services.Library.Stores()
            .Where(store => _tab.Store is null || _tab.Store == store || words.Length > 0)
            .Select(store => BuildShelf(store, sort, words))
            .Where(shelf => shelf.Count > 0)
            .ToList();

        // New covers for the same games would blink, and take the controller away from the chosen one.
        if (!shelves.Select(shelf => shelf.Look).SequenceEqual(Shelves.Select(shelf => shelf.Look)))
        {
            Shelves = shelves;
        }

        EmptyMessage = Shelves.Count > 0 ? null : DescribeNothing();
        UpdateChosen(isNarrowed);
    }

    private StoreShelfViewModel BuildShelf(StoreId store, LibrarySort sort, string words)
    {
        var cards = _services.Library.InOrder(store, sort)
            .Where(entry => !InstalledOnly || entry.Game.IsInstalled)
            .Where(entry => Genre is null || entry.Game.Facts.Genres.Contains(Genre))
            .Where(entry => Collection is null || entry.Game.Collections.Contains(Collection))
            .Where(entry => words.Length == 0 || TitleMatcher.Simplify(entry.Game.Name).Contains(words))
            .Select(entry => new GameCardViewModel(
                entry,
                NoteFor(entry, sort),
                _navigator,
                isDimmed: !entry.Game.IsInstalled));
        return new StoreShelfViewModel(
            _services.Launcher.StoreName(store),
            store,
            new ReorderableList<GameCardViewModel>(cards, games => SaveOrder(store, games)))
        {
            IsOpen = words.Length > 0 || !_services.Settings.FoldedStores.Contains(store),
        };
    }

    /// <summary>A dragged game stays where it was dropped, so from then on the user's order counts.</summary>
    private void SaveOrder(StoreId store, IReadOnlyList<GameCardViewModel> games)
    {
        if (_services.Settings.Sort is not LibrarySort.MyOrder and var sort)
        {
            _services.Library.StartOwnOrder(sort);
            _services.ChangeSettings(settings => settings with { Sort = LibrarySort.MyOrder });
        }

        _services.Library.SetGameOrder(store, games.Select(card => card.Game.Id).ToList());
        Fill();
    }

    private string NoteFor(LibraryEntry entry, LibrarySort sort) => entry switch
    {
        _ when _services.Launcher.StateOf(entry.Game) == PlayState.Playing => "Playing now",
        _ when _services.Launcher.NeedsUpdate(entry.Game) => "Update needed",
        _ when sort == LibrarySort.Recent => Wording.LastPlayed(entry, DateTimeOffset.Now),
        { IsStarted: false, Game.IsInstalled: false } => "Not installed",
        _ => Wording.PlayTime(entry),
    };

    private string DescribeNothing() => (Search.Trim(), _services.Library.Entries.Count) switch
    {
        (_, 0) => "No games yet. Install one from any store, or add your own with the button above.",
        ("", _) => "No games match these filters. Turn off Installed only, or pick another store.",
        (var search, _) => $"Nothing called “{search}” in your library.",
    };
}
