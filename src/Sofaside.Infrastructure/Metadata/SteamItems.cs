using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Discovery;
using Sofaside.Core.Text;

namespace Sofaside.Infrastructure.Metadata;

/// <summary>Names, covers and prices of games on Steam, from its public service.</summary>
public static class SteamItems
{
    internal const string Service = "https://api.steampowered.com";
    private const string Pictures = "https://shared.cloudflare.steamstatic.com/store_item_assets/";

    /// <returns>Those that Steam shows in this country, in the order they were asked for.</returns>
    internal static async Task<IReadOnlyList<Wish>> FetchAsync(
        HttpClient http, IReadOnlyList<int> ids, string country, CancellationToken cancellation)
    {
        var answer = await http.GetStringAsync(ItemsAddress(ids, country), cancellation).ConfigureAwait(false);
        var order = ids.Select(id => id.ToString(CultureInfo.InvariantCulture)).ToList();
        return ParseItems(answer).OrderBy(item => order.IndexOf(item.StoreGameId)).ToList();
    }

    public static IReadOnlyList<Wish> ParseItems(string json)
    {
        using var answer = JsonDocument.Parse(json);
        return answer.RootElement.GetProperty("response").Items("store_items")
            .Where(item => item.Flag("visible"))
            .Select(ParseItem)
            .ToList();
    }

    private static Wish ParseItem(JsonElement item)
    {
        JsonElement? offer = item.TryGetProperty("best_purchase_option", out var option) ? option : null;
        return new Wish(
            item.GetProperty("appid").GetInt32().ToString(CultureInfo.InvariantCulture),
            item.Text("name") ?? "",
            item.TryGetProperty("assets", out var assets) ? CoverIn(assets) : null,
            offer?.Text("formatted_final_price"),
            (int)(offer?.Number("discount_pct") ?? 0));
    }

    private static string? CoverIn(JsonElement assets) =>
        assets.Text("asset_url_format") is { } format
        && (assets.Text("library_capsule_2x") ?? assets.Text("library_capsule")) is { } file
            ? Pictures + format.Replace("${FILENAME}", file, StringComparison.Ordinal)
            : null;

    private static string ItemsAddress(IEnumerable<int> ids, string country)
    {
        var question = JsonSerializer.Serialize(new
        {
            ids = ids.Select(id => new { appid = id }),
            context = new { language = "english", country_code = country },
            data_request = new { include_assets = true },
        });
        return $"{Service}/IStoreBrowseService/GetItems/v1/?input_json={Uri.EscapeDataString(question)}";
    }
}
