using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Text;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Xbox;

/// <summary>
/// The public list behind the Microsoft Store. It knows every Xbox game, also those that Steam doesn't sell, and it is
/// asked without saying who the user is.
/// </summary>
/// <param name="http">Sends the requests.</param>
/// <param name="cacheFolder">Where the answers are kept.</param>
public sealed class MicrosoftCatalog(HttpClient http, string cacheFolder)
{
    private const string Catalog = "https://displaycatalog.mp.microsoft.com/v7.0/";
    private const string English = "market=US&languages=en-US&";
    private const string ByApp = "products/lookup?alternateId=PackageFamilyName&fieldsTemplate=Details&" + English
        + "Value=";
    private const string ByProduct = "products?fieldsTemplate=Details&" + English + "bigIds=";
    private const string Search = "productFamilies/autosuggest?productFamilyNames=Games&" + English + "query=";

    private readonly AnswerCache _answers = new(cacheFolder);
    private readonly AnswerCache _names = new(cacheFolder, AnswerCache.NamesChangeAfter);

    /// <returns>Null when Microsoft doesn't know the app.</returns>
    public async Task<GameDescription?> FindAsync(string familyName, CancellationToken cancellation) =>
        Read(await _answers
            .GetAsync(familyName.Replace('.', '_'), () => AskAsync(ByApp + familyName, cancellation))
            .ConfigureAwait(false));

    /// <summary>For games from anywhere that have no cover yet.</summary>
    /// <returns>Null when Microsoft doesn't sell a game with that name.</returns>
    public async Task<GameDescription?> FindByNameAsync(string name, CancellationToken cancellation)
    {
        var question = Search + Uri.EscapeDataString(TitleMatcher.WithoutEdition(name));
        var answer = await _names
            .GetAsync(AnswerCache.IdFor(name), () => AskAsync(question, cancellation)).ConfigureAwait(false);
        var games = (answer?.Items("Results") ?? [])
            .SelectMany(family => family.Items("Products"))
            .Select(game => new Suggestion(game.Text("ProductId") ?? "", game.Text("Title") ?? ""))
            .ToList();
        return TitleMatcher.FindMatch(name, games, game => game.Title) is { Id.Length: > 0 } match
            ? Read(await _answers
                .GetAsync(match.Id, () => AskAsync(ByProduct + match.Id, cancellation)).ConfigureAwait(false))
            : null;
    }

    private async Task<JsonElement?> AskAsync(string question, CancellationToken cancellation) =>
        await http.GetAsync(Catalog + question, null, cancellation).ConfigureAwait(false);

    private static GameDescription? Read(JsonElement? answer) => (answer?.Items("Products") ?? [])
        .SelectMany(product => product.Items("LocalizedProperties"))
        .Select(Describe)
        .FirstOrDefault();

    private static GameDescription Describe(JsonElement product) => new(
        new Artwork(
            Cover: Picture(product, "Poster", width: 720),
            Background: Picture(product, "SuperHeroArt", width: 1920)),
        new GameDetails
        {
            Description = product.Text("ProductDescription"),
            Developers = Names(product, "DeveloperName"),
            Publishers = Names(product, "PublisherName"),
        });

    /// <summary>The pictures are made for televisions, but Microsoft sends them in any size.</summary>
    private static string? Picture(JsonElement product, string purpose, int width) => product.Items("Images")
        .Where(picture => picture.Text("ImagePurpose") == purpose)
        .Select(picture => picture.Text("Uri"))
        .Where(address => address?.StartsWith("//", StringComparison.Ordinal) == true)
        .Select(address => $"https:{address}?w={width}")
        .FirstOrDefault();

    private static IReadOnlyList<string> Names(JsonElement product, string kind) =>
        product.Text(kind) is { Length: > 0 } name ? [name] : [];

    private sealed record Suggestion(string Id, string Title);
}
