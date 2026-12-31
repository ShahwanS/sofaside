using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sofaside.App.Startup;
using Sofaside.Core.Discovery;
using Sofaside.Core.Games;

namespace Sofaside.App.Home;

/// <summary>The first page: one game in the spotlight, then rows starting with the most played.</summary>
internal sealed partial class HomeViewModel : PageViewModel
{
    private const int SpotlightSize = 5;
    private readonly AppServices _services;
    private readonly INavigator _navigator;
    private Guid? _playing;

    public HomeViewModel(AppServices services, INavigator navigator)
    {
        _services = services;
        _navigator = navigator;
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<HomeRowViewModel> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial IReadOnlyList<SpotlightViewModel> Spotlights { get; private set; } = [];

    [ObservableProperty]
    public partial SpotlightViewModel? Current { get; private set; }

    /// <summary>Replaces only what looks different, so the page doesn't flash each time the stores are read.</summary>
    public override void Refresh()
    {
        var library = _services.Library.Entries;
        var rows = BuildRows(library);
        if (rows.Count != Rows.Count || !rows.Zip(Rows).All(pair => pair.First.ShowsTheSameAs(pair.Second)))
        {
            Rows = rows;
        }

        var spotlights = ChooseSpotlights(library).ToList();
        if (!spotlights.Select(entry => LookOf(entry.Game)).SequenceEqual(Spotlights.Select(s => LookOf(s.Game))))
        {
            Spotlights = spotlights
                .Select(entry => new SpotlightViewModel(
                    entry,
                    new PlayButtonViewModel(entry.Game.Id, _services, _navigator),
                    _navigator))
                .ToList();
            Current = null;
            Turn(1);
        }

        // A game that just began takes the banner, until the user turns it.
        var playing = ChoosePlaying(library).FirstOrDefault()?.Game.Id;
        if (playing != _playing && Spotlights.FirstOrDefault(s => s.Game.Id == playing) is { } begun)
        {
            Select(begun);
        }

        _playing = playing;
        Current?.Play.Refresh();
        OnPropertyChanged(nameof(HasSpotlight));
        OnPropertyChanged(nameof(HasSeveral));
        OnPropertyChanged(nameof(IsEmpty));
    }

    public bool HasSpotlight => Spotlights.Count > 0;

    public bool HasSeveral => Spotlights.Count > 1;

    public bool IsEmpty => _services.Library.Entries.Count == 0;

    public override PlayButtonViewModel? PlayButton => Current?.Play;

    /// <summary>Someone who just pressed Play wants to see that game start, not the next one.</summary>
    public bool MayTurnByItself => !_services.Launcher.IsBusy;

    /// <summary>The wishlist comes second: the most played games always stay on top.</summary>
    private List<HomeRowViewModel> BuildRows(IReadOnlyList<LibraryEntry> library)
    {
        var rows = HomeRows.Build(library, DateTimeOffset.Now)
            .Select(row => HomeRowViewModel.From(row, _navigator))
            .ToList();
        if (_services.Wishlist.Count > 0)
        {
            var wishes = _services.Wishlist
                .Select(wish => new WishCardViewModel(wish, _services.Launcher, _navigator))
                .ToList();
            rows.Insert(Math.Min(1, rows.Count), new HomeRowViewModel("Your Steam wishlist", wishes));
        }

        return rows;
    }

    private static (Guid, (string, Artwork, Artwork)) LookOf(Game game) => (game.Id, game.Look);

    /// <summary>The one that was started last comes first.</summary>
    private IEnumerable<LibraryEntry> ChoosePlaying(IReadOnlyList<LibraryEntry> library) => library
        .Where(entry => _services.Launcher.SessionOf(entry.Game) is not null)
        .OrderBy(entry => _services.Launcher.SessionOf(entry.Game));

    /// <summary>
    /// What is being played or was played last comes first. Untouched games only fill a library without a past.
    /// </summary>
    private IEnumerable<LibraryEntry> ChooseSpotlights(IReadOnlyList<LibraryEntry> library)
    {
        var games = library.Where(entry => !entry.Game.IsSoftware).ToList();
        var recent = games.Where(e => e.LastPlayed is not null).OrderByDescending(e => e.LastPlayed).ToList();
        var fresh = games
            .Where(e => e.Game.IsInstalled && e.IsUntouched)
            .OrderByDescending(e => e.Game.Facts.BestScore);
        return ChoosePlaying(library)
            .Concat(recent.Where(e => e.Game.IsInstalled))
            .Concat(recent)
            .Concat(fresh)
            .Distinct()
            .Take(SpotlightSize);
    }

    [RelayCommand]
    private void AddGames() => _navigator.AddGames();

    [RelayCommand]
    private void Next() => Turn(1);

    [RelayCommand]
    private void Previous() => Turn(-1);

    /// <summary>Goes round, so there is always a next game. Without a current one it begins at the first.</summary>
    private void Turn(int step)
    {
        if (Spotlights.Count > 0)
        {
            var current = Current is null ? -1 : Spotlights.ToList().IndexOf(Current);
            Select(Spotlights[(current + step + Spotlights.Count) % Spotlights.Count]);
        }
    }

    private void Select(SpotlightViewModel spotlight)
    {
        // First the description: when it is already saved, the banner goes straight from one picture to the next.
        if (spotlight.Background is null)
        {
            _ = DescribeAsync(spotlight);
        }

        Current = spotlight;
    }

    private async Task DescribeAsync(SpotlightViewModel spotlight) =>
        spotlight.Describe(await _services.Facts.FindPageAsync(spotlight.Game));
}
