using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>
/// GOG's free games: those with 100% off in its catalogue, and the giveaway it now and then puts on its home page.
/// GOG doesn't document that page, so a giveaway that can't be read still gets a card that leads there.
/// </summary>
public sealed class GogGiveaways(HttpClient http) : IGiveaways
{
    private const string Catalogue = "https://catalog.gog.com/v1/catalog"
        + "?limit=48&price=between:0,0&discounted=eq:true&productType=in:game,pack&locale=en-US&currencyCode=EUR";
    private const string HomePage = "https://sections.gog.com/v1/pages/2f";
    private const string Site = "https://www.gog.com/en";

    public StoreId Store => StoreId.Gog;

    public string DisplayName => "GOG";

    public async Task<IReadOnlyList<Giveaway>> FindAsync(string country, CancellationToken cancellation)
    {
        var region = $"locale=en-US&isAuthenticated=false&currencyCode=EUR&countryCode={country}";
        var discounted = http.GetAsync($"{Catalogue}&countryCode={country}", null, cancellation);
        var home = await http.GetAsync($"{HomePage}?{region}", null, cancellation).ConfigureAwait(false);

        var found = new List<Giveaway>();
        foreach (var section in home.Items("sections").Where(IsGiveaway))
        {
            var address = $"{HomePage}/sections/{Uri.EscapeDataString(section.Text("sectionId") ?? "")}?{region}";
            found.Add(ReadSection(await http.GetAsync(address, null, cancellation).ConfigureAwait(false)));
        }

        found.AddRange((await discounted.ConfigureAwait(false)).Items("products").Select(ReadProduct));
        return found.DistinctBy(game => TitleMatcher.Simplify(game.Name)).ToList();
    }

    private static bool IsGiveaway(JsonElement section) =>
        section.Text("sectionType")?.Contains("GIVEAWAY", StringComparison.Ordinal) == true;

    private static Giveaway ReadSection(JsonElement section)
    {
        var properties = section.TryGetProperty("properties", out var inner) && inner.ValueKind == JsonValueKind.Object
            ? inner
            : section;
        var product = properties.TryGetProperty("product", out var game) && game.ValueKind == JsonValueKind.Object
            ? game
            : properties;
        DateTimeOffset? until = DateTimeOffset.TryParse(
            properties.Text("endDate"), CultureInfo.InvariantCulture, out var date) ? date : null;
        return new Giveaway(
            StoreId.Gog,
            product.Text("title") ?? "A free game on GOG",
            product.Text("coverVertical"),
            new LaunchTarget(Site),
            Until: until);
    }

    private static Giveaway ReadProduct(JsonElement product) => new(
        StoreId.Gog,
        product.Text("title") ?? "A free game on GOG",
        product.Text("coverVertical"),
        product.Text("slug") is { } slug ? LaunchTarget.Link(Site + "/game/", slug) : new LaunchTarget(Site));
}
