using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sofaside.Core.Discovery;
using Sofaside.Core.Text;

namespace Sofaside.Infrastructure.Metadata;

/// <summary>What else a developer made, from Steam's public search. Only the developer's name is sent.</summary>
public sealed partial class SteamDevelopers(HttpClient http, LogFile log)
{
    private const int MostGames = 20;
    private const string OnlyGames = "category1=998";

    /// <summary>Kept until Sofaside closes, because prices change.</summary>
    private readonly Dictionary<string, IReadOnlyList<Wish>> _known = new(StringComparer.OrdinalIgnoreCase);

    /// <returns>Its games on Steam. Empty when Steam knows none or can't be reached.</returns>
    public async Task<IReadOnlyList<Wish>> FindGamesAsync(
        string developer, string country, CancellationToken cancellation)
    {
        if (_known.TryGetValue(developer, out var known))
        {
            return known;
        }

        try
        {
            var name = Uri.EscapeDataString(developer);
            var ids = ParseIds(await http.GetStringAsync(
                $"https://store.steampowered.com/search/results?developer={name}&{OnlyGames}&json=1", cancellation));
            IReadOnlyList<Wish> games = ids.Count == 0
                ? []
                : await SteamItems.FetchAsync(http, ids, country, cancellation);
            _known[developer] = games;
            return games;
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or KeyNotFoundException
            or InvalidOperationException
            || (problem is TaskCanceledException && !cancellation.IsCancellationRequested))
        {
            log.Write($"Couldn't look up the games of {developer}", problem);
            return [];
        }
    }

    /// <summary>The answer has names and pictures. A game's number is only in the picture's address.</summary>
    public static IReadOnlyList<int> ParseIds(string json)
    {
        using var answer = JsonDocument.Parse(json);
        return answer.RootElement.Items("items")
            .Select(item => AppNumber().Match(item.Text("logo") ?? ""))
            .Where(match => match.Success)
            .Select(match => int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture))
            .Distinct()
            .Take(MostGames)
            .ToList();
    }

    [GeneratedRegex(@"/apps/(\d{1,9})/")]
    private static partial Regex AppNumber();
}
