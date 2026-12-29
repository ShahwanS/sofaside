using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Reading;

/// <summary>
/// Free games in shops Sofaside doesn't read itself, such as itch.io, from the public list of GamerPower. Its people
/// ask to be named and linked to, so the page does both.
/// </summary>
public sealed partial class GiveawayList(HttpClient http) : IGiveaways
{
    /// <summary>The list is long and mostly tiny games. What many people claimed is usually worth a look.</summary>
    private const int MostGames = 12;

    private const string Address = "https://www.gamerpower.com/api/giveaways?platform=pc&type=game";

    /// <summary>Sofaside asks these shops directly, and they know better.</summary>
    private static readonly string[] AskedDirectly = ["Epic Games Store", "GOG"];

    public StoreId Store { get; } = new("gamerpower");

    public string DisplayName => "GamerPower";

    public string GroupTitle => "In other shops, found by GamerPower";

    public async Task<IReadOnlyList<Giveaway>> FindAsync(string country, CancellationToken cancellation)
    {
        var answer = await http.GetAsync(Address, null, cancellation).ConfigureAwait(false);
        if (answer.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        return answer.EnumerateArray()
            .Where(game => !AskedDirectly.Any(shop =>
                game.Text("platforms")?.Contains(shop, StringComparison.OrdinalIgnoreCase) == true))
            .OrderByDescending(game => game.Number("users"))
            .Select(Read)
            .OfType<Giveaway>()
            .Take(MostGames)
            .ToList();
    }

    private static Giveaway? Read(JsonElement game)
    {
        if (game.Text("title") is not { } title || game.Text("open_giveaway_url") is not { } page
            || !page.StartsWith("https://www.gamerpower.com/", StringComparison.Ordinal))
        {
            return null;
        }

        var parts = Title().Match(title);
        var shop = parts.Groups["shop"].Value.Replace(".", "", StringComparison.Ordinal).ToLowerInvariant();
        var (store, name) = shop switch
        {
            "itchio" => (StoreId.Itch, "itch.io"),
            "steam" => (StoreId.Steam, "Steam"),
            "" => (new StoreId("gamerpower"), null),
            _ => (new StoreId(shop), parts.Groups["shop"].Value),
        };
        return new Giveaway(
            store,
            parts.Groups["name"].Value.Trim(),
            game.Text("image"),
            new LaunchTarget(page),
            Until: ReadEnd(game.Text("end_date")))
        {
            Shop = name,
        };
    }

    /// <summary>"N/A" when nobody knows.</summary>
    private static DateTimeOffset? ReadEnd(string? text) => DateTimeOffset.TryParse(
        text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var end) ? end : null;

    /// <summary>For example "Fez (Steam) Key Giveaway".</summary>
    [GeneratedRegex(@"^(?<name>.+?)\s*(\((?<shop>[^()]+)\))?\s*(PC\s+)?(Key\s+)?(Giveaway)?$")]
    private static partial Regex Title();
}
