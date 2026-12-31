using System.IO;
using System.Net.Http;
using Sofaside.Core.Discovery;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Metadata;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Riot;
using Sofaside.Stores.Xbox;

namespace Sofaside.App.Startup;

/// <summary>What others know about a game. Asks nobody unless the user allows looking games up online.</summary>
internal sealed class OnlineFacts(HttpClient http, AppFolders folders, LogFile log, Func<bool> mayAsk)
{
    private readonly StorePages _pages = new(folders.StorePages, http, log);
    private readonly CriticReviews _reviews = new(folders.StorePages, http, log);
    private readonly SteamDevelopers _developers = new(http, log);

    public GamesDatabase Descriptions { get; } = new(http, Path.Combine(folders.Catalogue, "gog"));

    public MicrosoftCatalog Microsoft { get; } = new(http, Path.Combine(folders.Catalogue, "microsoft"));

    /// <summary>The saved store page, or a new one.</summary>
    public async Task<StorePage?> FindPageAsync(Game game) =>
        mayAsk() ? await _pages.GetAsync(game, CancellationToken.None) : _pages.FindSaved(game);

    public void ForgetPage(Game game) => _pages.Forget(game);

    public Task<string?> FindTitleAsync(string name, CancellationToken cancellation) =>
        _pages.FindTitleAsync(name, cancellation);

    public Task<IReadOnlyList<Review>> FindReviewsAsync(int steamAppId) =>
        _reviews.FindAsync(steamAppId, mayAsk(), CancellationToken.None);

    public Task<IReadOnlyList<Wish>> FindGamesByAsync(string developer) => mayAsk()
        ? _developers.FindGamesAsync(developer, AppServices.Country, CancellationToken.None)
        : Task.FromResult<IReadOnlyList<Wish>>([]);

    /// <summary>For games that Steam may not have: GOG's public list knows Riot's, and Microsoft its own.</summary>
    public Task<GameDescription?> DescribeAsync(Game game, CancellationToken cancellation) =>
        game.Store == StoreId.Riot
            ? Descriptions.FindAsync("riot", RiotStore.NameInDatabase(game), cancellation)
            : game.Store == StoreId.Xbox
                ? Microsoft.FindAsync(game.StoreGameId, cancellation)
                : Task.FromResult<GameDescription?>(null);
}
