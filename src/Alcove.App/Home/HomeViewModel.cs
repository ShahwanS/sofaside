using Alcove.App.Startup;
using Alcove.Core.Discovery;
using Alcove.Core.Games;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Alcove.App.Home;

/// <summary>The first page: one game in the spotlight, then rows starting with the most played.</summary>
internal sealed partial class HomeViewModel : PageViewModel
{
    private const int RecentInSpotlight = 3;
    private const int SpotlightSize = 5;
    private readonly AppServices _services;
    private readonly INavigator _navigator;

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
        var rows = HomeRows.Build(library, DateTimeOffset.Now)
            .Select(row => new HomeRowViewModel(row, _navigator))
            .ToList();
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
            if (Spotlights.Count > 0)
            {
                Select(Spotlights[0]);
            }
        }

        Current?.Play.Refresh();
    }

    private static (Guid, (string, Artwork, Artwork)) LookOf(Game game) => (game.Id, game.Look);

    private static IEnumerable<LibraryEntry> ChooseSpotlights(IReadOnlyList<LibraryEntry> library)
    {
        var games = library.Where(entry => !entry.Game.IsSoftware).ToList();
        var recent = games.Where(e => e.LastPlayed is not null).OrderByDescending(e => e.LastPlayed).ToList();
        var fresh = games
            .Where(e => e.Game.IsInstalled && e.IsUntouched)
            .OrderByDescending(e => e.Game.Details.BestScore);
        return recent.Where(e => e.Game.IsInstalled).Take(RecentInSpotlight)
            .Concat(fresh.Take(SpotlightSize - RecentInSpotlight))
            .Concat(recent)
            .Distinct()
            .Take(SpotlightSize);
    }

    [RelayCommand]
    private void Select(SpotlightViewModel spotlight)
    {
        if (Current is not null)
        {
            Current.IsSelected = false;
        }

        spotlight.IsSelected = true;
        Current = spotlight;
        if (spotlight.Background is null)
        {
            _ = DescribeAsync(spotlight);
        }
    }

    private async Task DescribeAsync(SpotlightViewModel spotlight) =>
        spotlight.Describe(await _services.FindStorePageAsync(spotlight.Game));
}
