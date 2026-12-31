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
            var address = $"{SteamItems.Service}/IWishlistService/GetWishlist/v1/?steamid={steamId}";
            var list = await http.GetStringAsync(address, cancellation).ConfigureAwait(false);
            var ids = ParseIds(list).Take(MostWishes).ToList();
            var wishes = ids.Count == 0
                ? []
                : await SteamItems.FetchAsync(http, ids, country, cancellation).ConfigureAwait(false);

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

    private string PathFor(long steamId) => Path.Combine(folder, $"wishlist-{steamId}.json");
}
