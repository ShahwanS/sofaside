using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Home;
using Sofaside.App.Pictures;
using Sofaside.App.Startup;
using Sofaside.Core.Games;

namespace Sofaside.App.Couch;

/// <summary>The first page in couch mode: a row of games, and the chosen one fills the screen.</summary>
internal sealed partial class CouchHomeViewModel : PageViewModel
{
    private const int MostGames = 12;
    private const int WallSize = 16;
    private readonly AppServices _services;
    private readonly INavigator _navigator;

    public CouchHomeViewModel(AppServices services, INavigator navigator)
    {
        _services = services;
        _navigator = navigator;
        Tiles = BuildTiles(ChooseGames());
        Current = Tiles[0];
        Select(Current);
    }

    [ObservableProperty]
    public partial IReadOnlyList<CouchTileViewModel> Tiles { get; private set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CurrentIndex))]
    public partial CouchTileViewModel Current { get; private set; }

    /// <summary>Follows the chosen game once its picture is known, so the screen never goes dark in between.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string?>? Background { get; private set; }

    /// <summary>Those of the tiles on either side.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<IReadOnlyList<string?>> NextBackgrounds { get; private set; } = [];

    public int CurrentIndex => Tiles.ToList().IndexOf(Current);

    /// <summary>Covers behind the last tile, which has no picture of its own.</summary>
    public IReadOnlyList<IReadOnlyList<string?>> Wall => _services.Library.Entries
        .Where(entry => !entry.Game.IsSoftware)
        .OrderByDescending(entry => entry.Played)
        .Take(WallSize)
        .Select(entry => ArtworkSources.Cover(entry.Game))
        .ToList();

    public string LibrarySize =>
        $"{_services.Library.Entries.Count} games, "
        + $"{_services.Library.Entries.Count(entry => entry.Game.IsInstalled)} installed";

    public override PlayButtonViewModel? PlayButton => Current.Spotlight?.Play;

    /// <summary>
    /// Playing a game moves it to the front of the row, and it stays the chosen one. Someone who is still at the
    /// front stays there.
    /// </summary>
    public override void Refresh()
    {
        var games = ChooseGames();
        var shown = Tiles.Where(tile => !tile.IsLibrary).Select(tile => LookOf(tile.Spotlight!.Game));
        if (!games.Select(entry => LookOf(entry.Game)).SequenceEqual(shown))
        {
            var wasFirst = CurrentIndex == 0;
            var chosen = Current.Spotlight?.Game.Id;
            Tiles = BuildTiles(games);
            var same = Tiles.FirstOrDefault(tile => tile.Spotlight?.Game.Id == chosen);
            Select(wasFirst || same is null ? Tiles[0] : same);
        }

        PlayButton?.Refresh();
        OnPropertyChanged(nameof(LibrarySize));
    }

    /// <summary>Chooses the tile that many places further. The row ends at both sides.</summary>
    public void Move(int step) => Select(Tiles[Math.Clamp(CurrentIndex + step, 0, Tiles.Count - 1)]);

    /// <summary>The chosen tile plays its game. Any other, which only a mouse can press, is chosen first.</summary>
    [RelayCommand]
    private void Press(CouchTileViewModel tile)
    {
        if (tile != Current)
        {
            Select(tile);
        }
        else if (tile.Spotlight is { } spotlight)
        {
            spotlight.Play.PressCommand.Execute(null);
        }
        else
        {
            ShowLibrary();
        }
    }

    [RelayCommand]
    private void ShowLibrary() => _navigator.ShowLibrary();

    private List<LibraryEntry> ChooseGames()
    {
        var games = _services.Library.Entries
            .Where(entry => !entry.Game.IsSoftware)
            .OrderBy(entry => _services.Launcher.SessionOf(entry.Game) ?? TimeSpan.MaxValue)
            .ThenByDescending(entry => entry.LastPlayed)
            .ThenByDescending(entry => entry.Played)
            .ToList();
        var installed = games.Where(entry => entry.Game.IsInstalled).Take(MostGames).ToList();
        return installed.Count > 0 ? installed : games.Take(MostGames).ToList();
    }

    private List<CouchTileViewModel> BuildTiles(IEnumerable<LibraryEntry> games) =>
    [
        .. games.Select(entry => new CouchTileViewModel(new SpotlightViewModel(
            entry, new PlayButtonViewModel(entry.Game.Id, _services, _navigator), _navigator))),
        new CouchTileViewModel(null),
    ];

    private static (Guid, (string, Artwork, Artwork)) LookOf(Game game) => (game.Id, game.Look);

    private void Select(CouchTileViewModel tile)
    {
        Current.IsSelected = false;
        tile.IsSelected = true;
        Current = tile;
        _ = ShowBackgroundAsync(tile);
    }

    private async Task ShowBackgroundAsync(CouchTileViewModel tile)
    {
        if (tile.Spotlight is { Background: null } spotlight)
        {
            spotlight.Describe(await _services.Facts.FindPageAsync(spotlight.Game));
        }

        if (tile == Current)
        {
            Background = tile.Spotlight?.Background;
            NextBackgrounds = new[] { CurrentIndex + 1, CurrentIndex - 1 }
                .Select(index => Tiles.ElementAtOrDefault(index)?.Spotlight?.Background)
                .OfType<IReadOnlyList<string?>>()
                .ToList();
        }
    }
}
