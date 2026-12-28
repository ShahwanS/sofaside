using System.Net;
using System.Text.RegularExpressions;
using Alcove.Core.Games;
using Alcove.Core.Stores;
using Alcove.Core.Text;
using Alcove.Stores.Reading;

namespace Alcove.Stores.Steam;

/// <summary>
/// Steam's games with 100% off, from its public search. Steam answers with a piece of its web page, and doesn't say
/// there when an offer ends.
/// </summary>
public sealed partial class SteamGiveaways(HttpClient http) : IGiveaways
{
    private const string OnlyGames = "998";
    private const string Search = "https://store.steampowered.com/search/results/"
        + "?query&start=0&count=50&maxprice=free&specials=1&infinite=1&l=english&category1=" + OnlyGames;
    private const string Covers = "https://cdn.cloudflare.steamstatic.com/steam/apps/";

    public StoreId Store => StoreId.Steam;

    public string DisplayName => "Steam";

    public async Task<IReadOnlyList<Giveaway>> FindAsync(string country, CancellationToken cancellation)
    {
        var answer = await http.GetAsync($"{Search}&cc={country}", null, cancellation).ConfigureAwait(false);
        return (answer.Text("results_html") ?? "")
            .Split("<a ")
            .Where(row => row.Contains("data-discount=\"100\"", StringComparison.Ordinal))
            .Select(Read)
            .OfType<Giveaway>()
            .ToList();
    }

    private static Giveaway? Read(string row) =>
        AppId().Match(row) is { Success: true } id && Title().Match(row) is { Success: true } title
            ? new Giveaway(
                StoreId.Steam,
                WebUtility.HtmlDecode(title.Groups[1].Value),
                $"{Covers}{id.Groups[1].Value}/library_600x900_2x.jpg",
                LaunchTarget.Link("steam://store/", id.Groups[1].Value))
            : null;

    [GeneratedRegex("data-ds-appid=\"(\\d+)\"")]
    private static partial Regex AppId();

    [GeneratedRegex("""class="title">([^<]+)<""")]
    private static partial Regex Title();
}
