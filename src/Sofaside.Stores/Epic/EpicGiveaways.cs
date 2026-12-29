using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Epic;

/// <summary>Epic's free games, from the list its own store page shows. Also says what comes next.</summary>
public sealed class EpicGiveaways(HttpClient http) : IGiveaways
{
    private const string List = "https://store-site-backend-static.ak.epicgames.com/freeGamesPromotions";
    private const string StorePage = "https://store.epicgames.com/en-US/";

    public StoreId Store => StoreId.Epic;

    public string DisplayName => "Epic Games";

    public async Task<IReadOnlyList<Giveaway>> FindAsync(string country, CancellationToken cancellation)
    {
        var address = $"{List}?locale=en-US&country={country}&allowCountries={country}";
        var answer = await http.GetAsync(address, null, cancellation).ConfigureAwait(false);
        return answer.GetProperty("data").GetProperty("Catalog").GetProperty("searchStore").Items("elements")
            .Select(Read)
            .OfType<Giveaway>()
            .ToList();
    }

    private static Giveaway? Read(JsonElement game)
    {
        if (game.Text("title") is not { } name
            || !game.TryGetProperty("promotions", out var promotions) || promotions.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // The list also holds ordinary discounts. A percentage of 0 means: 0% of the price is left.
        var offer = promotions.Items("promotionalOffers").Concat(promotions.Items("upcomingPromotionalOffers"))
            .SelectMany(group => group.Items("promotionalOffers"))
            .FirstOrDefault(offer => offer.TryGetProperty("discountSetting", out var discount)
                && discount.Number("discountPercentage") == 0);
        return offer.ValueKind == JsonValueKind.Object
            ? new Giveaway(
                StoreId.Epic, name, FindCover(game), FindPage(game), Date(offer, "startDate"), Date(offer, "endDate"))
            : null;
    }

    private static string? FindCover(JsonElement game) => game.Items("keyImages")
        .Where(image => image.Text("type") is "OfferImageTall" or "Thumbnail")
        .OrderByDescending(image => image.Text("type") == "OfferImageTall")
        .Select(image => image.Text("url"))
        .FirstOrDefault();

    /// <summary>A game that is still a secret has no page of its own yet.</summary>
    private static LaunchTarget FindPage(JsonElement game)
    {
        var mappings = game.Items("offerMappings");
        if (game.TryGetProperty("catalogNs", out var space) && space.ValueKind == JsonValueKind.Object)
        {
            mappings = mappings.Concat(space.Items("mappings"));
        }

        var name = game.Text("productSlug") is { } slug && slug != "[]"
            ? slug.Split('/')[0]
            : mappings.Select(mapping => mapping.Text("pageSlug")).OfType<string>().FirstOrDefault();
        return name is null ? new LaunchTarget(StorePage + "free-games") : LaunchTarget.Link(StorePage + "p/", name);
    }

    private static DateTimeOffset? Date(JsonElement offer, string name) =>
        DateTimeOffset.TryParse(offer.Text(name), CultureInfo.InvariantCulture, out var date) ? date : null;
}
