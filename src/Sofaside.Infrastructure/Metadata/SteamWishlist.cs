using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Discovery;
using Sofaside.Core.Text;

namespace Sofaside.Infrastructure.Metadata;

/// <summary>
/// The user's Steam wishlist, from Steam's public service. It needs the Steam id but no sign-in, so a private
/// wishlist looks like an empty one. The last answer is kept on disk and shows at once on the next start.
/// </summary>
public sealed class SteamWishlist(string folder, HttpClient http, LogFile log)
{
    private const int MostWishes = 30;
    private const string Service = "https://api.steampowered.com";
    private const string Pictures = "https://shared.cloudflare.steamstatic.com/store_item_assets/";

    public IReadOnlyList<Wish> LoadSaved(long steamId)
    {
        try
        {
            var path = PathFor(steamId);
            return File.Exists(path) ? Json.Read<List<Wish>>(File.ReadAllText(path)) : [];
        }
        catch (Exception problem) when (problem is JsonException or IOException or UnauthorizedAccessException)
        {
            log.Write("The saved wishlist is unreadable", problem);
            return [];
        }
    }

    /// <param name="steamId">Whose wishlist.</param>
    /// <param name="country">Two letters. Prices differ per country.</param>
    /// <param name="cancellation">Stops the request.</param>
    /// <returns>The wishlist, or null when Steam can't be reached.</returns>
    public async Task<IReadOnlyList<Wish>?> FetchAsync(long steamId, string country, CancellationToken cancellation)
    {
        try
        {
            var list = await http.GetStringAsync(
                $"{Service}/IWishlistService/GetWishlist/v1/?steamid={steamId}", cancellation).ConfigureAwait(false);
            var ids = ParseIds(list).Take(MostWishes).ToList();
            var wishes = ids.Count == 0
                ? []
                : ParseItems(await http.GetStringAsync(ItemsAddress(ids, country), cancellation).ConfigureAwait(false));

            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(
                PathFor(steamId), JsonSerializer.Serialize(wishes, Json.Options), cancellation).ConfigureAwait(false);
            return wishes;
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or IOException
            or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException
            || (problem is TaskCanceledException && !cancellation.IsCancellationRequested))
        {
            log.Write("Couldn't read the wishlist", problem);
            return null;
        }
    }

    /// <summary>In the user's own order. Games they never ranked have priority 0 and follow, newest first.</summary>
    public static IReadOnlyList<int> ParseIds(string json)
    {
        using var answer = JsonDocument.Parse(json);
        return answer.RootElement.GetProperty("response").Items("items")
            .Select(item => (
                Id: item.GetProperty("appid").GetInt32(),
                Rank: item.Number("priority") is > 0 and var rank ? rank : double.MaxValue,
                Added: item.Number("date_added")))
            .OrderBy(item => item.Rank)
            .ThenByDescending(item => item.Added)
            .Select(item => item.Id)
            .ToList();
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

    private string PathFor(long steamId) => Path.Combine(folder, $"wishlist-{steamId}.json");
}
