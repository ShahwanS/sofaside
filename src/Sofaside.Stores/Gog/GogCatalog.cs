using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>GOG's shop, asked by a game's name. For games from anywhere that have no cover yet.</summary>
/// <param name="http">Sends the requests.</param>
/// <param name="cacheFolder">Where the answers are kept.</param>
public sealed class GogCatalog(HttpClient http, string cacheFolder)
{
    private const string Address = "https://catalog.gog.com/v1/catalog"
        + "?limit=10&countryCode=US&locale=en-US&currencyCode=USD&productType=in:game&query=like:";

    private readonly AnswerCache _answers = new(cacheFolder, AnswerCache.NamesChangeAfter);

    /// <returns>Null when GOG doesn't sell a game with that name.</returns>
    public async Task<GameDescription?> FindByNameAsync(string name, CancellationToken cancellation)
    {
        var answer = await _answers.GetAsync(AnswerCache.IdFor(name), Ask).ConfigureAwait(false);
        var games = (answer?.Items("products") ?? [])
            .Select(game => new Offer(game.Text("title") ?? "", game.Text("coverVertical")))
            .ToList();
        return TitleMatcher.FindMatch(name, games, game => game.Title) is { } found
            ? new GameDescription(new Artwork(Cover: found.Cover), GameDetails.Empty)
            : null;

        async Task<JsonElement?> Ask() => await http
            .GetAsync(Address + Uri.EscapeDataString(TitleMatcher.WithoutEdition(name)), null, cancellation)
            .ConfigureAwait(false);
    }

    private sealed record Offer(string Title, string? Cover);
}
