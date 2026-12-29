using CommunityToolkit.Mvvm.ComponentModel;
using Sofaside.App.Home;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.App.FreeGames;

/// <summary>What the stores give away right now, and what comes next.</summary>
internal sealed partial class FreeGamesViewModel : PageViewModel
{
    private readonly AppServices _services;
    private readonly INavigator _navigator;
    private readonly GiveawayFinder _finder;
    private StoreGiveaways[] _found = [];

    public FreeGamesViewModel(AppServices services, INavigator navigator, GiveawayFinder? finder = null)
    {
        _services = services;
        _navigator = navigator;
        _finder = finder ?? services.Giveaways;
        Loading = LoadAsync();
    }

    /// <summary>Done when the stores answered.</summary>
    public Task Loading { get; }

    /// <summary>One group per store that has something, then what comes next.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<HomeRowViewModel> Groups { get; private set; } = [];

    /// <summary>What there is to say about stores without a group.</summary>
    [ObservableProperty]
    public partial string? Message { get; private set; }

    public override void Refresh()
    {
        // Until the stores answered there is nothing to show, and then the page fills itself.
        Show();
    }

    private async Task LoadAsync()
    {
        if (!_services.Settings.LookUpGamesOnline)
        {
            Message = "Switch on \"Look games up online\" in Settings to see what's free.";
            return;
        }

        Message = "Looking in the stores…";
        _found = await _finder.FindAsync(AppServices.Country);
        Show();
    }

    private void Show()
    {
        if (_found.Length == 0)
        {
            return;
        }

        var now = DateTimeOffset.Now;
        var known = WithoutRepeats(now);
        var games = known.SelectMany(store => store.Games).ToList();
        var groups = known
            .Select(store => new HomeRowViewModel(store.Title, store.Games
                .Where(game => game.HasStarted(now))
                .Select(game => ToCard(game, now))
                .ToList()))
            .Append(new HomeRowViewModel("Coming next", games
                .Where(game => !game.HasStarted(now))
                .OrderBy(game => game.From)
                .Select(game => ToCard(game, now))
                .ToList()))
            .Where(group => group.Games.Count > 0)
            .ToList();
        if (groups.Count != Groups.Count || !groups.Zip(Groups).All(pair => pair.First.ShowsTheSameAs(pair.Second)))
        {
            Groups = groups;
        }

        var empty = _found.Where(store =>
            store.Games is not null && Groups.All(group => group.Title != store.Store.GroupTitle));
        var silent = _found.Where(store => store.Games is null);
        Message = string.Join(" ", new[]
        {
            Describe("Nothing to claim right now at", empty),
            Describe("Couldn't reach", silent),
        }.OfType<string>());
    }

    /// <summary>A list of other people's giveaways may name one that the store itself already told about.</summary>
    private List<(string Title, List<Giveaway> Games)> WithoutRepeats(DateTimeOffset now)
    {
        var seen = new HashSet<(StoreId, string)>();
        return _found.Select(store => (
            store.Store.GroupTitle,
            (store.Games ?? [])
                .Where(game => !game.IsOver(now) && seen.Add((game.Store, TitleMatcher.Simplify(game.Name))))
                .ToList())).ToList();
    }

    private static string? Describe(string start, IEnumerable<StoreGiveaways> stores)
    {
        var names = string.Join(" or ", stores.Select(store => store.Store.DisplayName));
        return names.Length > 0 ? $"{start} {names}." : null;
    }

    private GiveawayCardViewModel ToCard(Giveaway game, DateTimeOffset now)
    {
        var owned = _services.Library.Entries.Where(entry => entry.Game.Store == game.Store).ToList();
        var isOwned = TitleMatcher.FindMatch(game.Name, owned, entry => entry.Game.Name) is not null;
        var note = isOwned
            ? "In your library"
            : (game.HasStarted(now), game.From, game.Until) switch
            {
                (false, { } from, _) => $"From {Wording.Moment(from, now)}",
                (true, _, { } until) => $"Until {Wording.Moment(until, now)}",
                _ => "Free for a limited time",
            };
        if (!isOwned && game.Shop is { } shop)
        {
            note = $"{shop}, {note[..1].ToLowerInvariant()}{note[1..]}";
        }

        return new GiveawayCardViewModel(game, note, isOwned, _services.Launcher, _navigator);
    }
}
