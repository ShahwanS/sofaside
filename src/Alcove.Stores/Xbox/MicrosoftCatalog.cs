using System.Text.Json;
using Alcove.Core.Games;
using Alcove.Core.Text;
using Alcove.Stores.Gog;
using Alcove.Stores.Reading;

namespace Alcove.Stores.Xbox;

/// <summary>
/// The public list behind the Microsoft Store. It knows every Xbox game, also those that Steam doesn't sell, and it is
/// asked without saying who the user is.
/// </summary>
/// <param name="http">Sends the requests.</param>
/// <param name="cacheFolder">Where the answers are kept.</param>
public sealed class MicrosoftCatalog(HttpClient http, string cacheFolder)
{
    private const string Address = "https://displaycatalog.mp.microsoft.com/v7.0/products/lookup"
        + "?alternateId=PackageFamilyName&market=US&languages=en-US&fieldsTemplate=Details&Value=";

    private readonly AnswerCache _answers = new(cacheFolder);

    /// <returns>Null when Microsoft doesn't know the app.</returns>
    public async Task<GameDescription?> FindAsync(string familyName, CancellationToken cancellation)
    {
        var answer = await _answers.GetAsync(familyName.Replace('.', '_'), Ask).ConfigureAwait(false);
        return answer?.Items("Products").SelectMany(product => product.Items("LocalizedProperties"))
            .Select(Read)
            .FirstOrDefault();

        async Task<JsonElement?> Ask() =>
            await http.GetAsync(Address + Uri.EscapeDataString(familyName), null, cancellation).ConfigureAwait(false);
    }

    private static GameDescription Read(JsonElement product) => new(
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
}
