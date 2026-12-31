using System.Globalization;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sofaside.Core.Games;
using Sofaside.Core.Text;

namespace Sofaside.Infrastructure.Metadata;

/// <summary>
/// Critics' scores from Wikidata, which are in the public domain and say who gave them. The critics' own services
/// need a key, and a key can't be kept secret in a program that everyone can read. Answers are kept on disk.
/// </summary>
public sealed partial class CriticReviews(string folder, HttpClient http, LogFile log)
{
    private const int MostShown = 6;
    private const string Service = "https://query.wikidata.org/sparql";
    private const string Entity = "http://www.wikidata.org/entity/";
    private static readonly TimeSpan FreshFor = TimeSpan.FromDays(30);

    /// <summary>Well-known critics by their number in Wikidata. The first ones are shown first.</summary>
    private static readonly List<(string Id, string Name, bool IsAverage)> Critics =
    [
        ("Q150248", "Metacritic", true), ("Q21039459", "OpenCritic", true), ("Q207708", "IGN", false),
        ("Q45836", "GameSpot", false), ("Q2283786", "PC Gamer", false), ("Q281243", "Eurogamer", false),
        ("Q14827300", "Eurogamer", false), ("Q27197", "Game Informer", false), ("Q793975", "Edge", false),
        ("Q960011", "GamesRadar+", false), ("Q459734", "GameStar", false), ("Q5265424", "Destructoid", false),
        ("Q7226423", "Polygon", false),
    ];

    /// <summary>Windows, and personal computers in general.</summary>
    private static readonly string[] Computers = ["Q1406", "Q16338"];

    /// <param name="steamAppId">Only this number is sent.</param>
    /// <param name="mayAsk">False to use only what was kept.</param>
    /// <param name="cancellation">Stops the request.</param>
    public async Task<IReadOnlyList<Review>> FindAsync(int steamAppId, bool mayAsk, CancellationToken cancellation)
    {
        var path = Path.Combine(folder, $"reviews-{steamAppId}.json");
        var isFresh = File.Exists(path) && DateTime.UtcNow - File.GetLastWriteTimeUtc(path) < FreshFor;
        try
        {
            if (mayAsk && !isFresh)
            {
                var answer = await AskAsync(steamAppId, cancellation).ConfigureAwait(false);
                Directory.CreateDirectory(folder);
                await File.WriteAllTextAsync(path, answer, cancellation).ConfigureAwait(false);
                return Parse(answer);
            }
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or IOException
            or KeyNotFoundException or InvalidOperationException or UnauthorizedAccessException
            || (problem is TaskCanceledException && !cancellation.IsCancellationRequested))
        {
            log.Write("Couldn't look up reviews", problem);
        }

        return LoadSaved(path);
    }

    public static IReadOnlyList<Review> Parse(string json)
    {
        using var answer = JsonDocument.Parse(json);
        var scores = answer.RootElement.GetProperty("results").Items("bindings")
            .Select(found => (
                Critic: Critics.FindIndex(critic => ValueOf(found, "by") == Entity + critic.Id),
                Score: ValueOf(found, "score") ?? "",
                Platform: ValueOf(found, "platform")?.Replace(Entity, "", StringComparison.Ordinal),
                Date: ValueOf(found, "date") ?? ""))
            .Where(found => found.Critic >= 0 && Points().IsMatch(found.Score))
            .Where(found => found.Platform is null || Computers.Contains(found.Platform));

        // Consoles can have other scores, so one for computers is better than one that doesn't say.
        return scores
            .OrderBy(found => found.Critic)
            .ThenBy(found => found.Platform is null)
            .ThenByDescending(found => found.Date, StringComparer.Ordinal)
            .Select(found => new Review(Critics[found.Critic].Name, found.Score, Critics[found.Critic].IsAverage))
            .DistinctBy(review => review.Critic)
            .Take(MostShown)
            .ToList();
    }

    private static string? ValueOf(JsonElement found, string name) =>
        found.TryGetProperty(name, out var field) ? field.Text("value") : null;

    private IReadOnlyList<Review> LoadSaved(string path)
    {
        try
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : [];
        }
        catch (Exception problem) when (problem is JsonException or IOException or KeyNotFoundException
            or InvalidOperationException or UnauthorizedAccessException)
        {
            log.Write("The saved reviews are unreadable", problem);
            return [];
        }
    }

    private async Task<string> AskAsync(int steamAppId, CancellationToken cancellation)
    {
        var question = string.Create(CultureInfo.InvariantCulture, $$"""
            SELECT ?by ?score ?platform ?date WHERE {
              ?game wdt:P1733 "{{steamAppId}}"; p:P444 ?review.
              ?review ps:P444 ?score; pq:P447 ?by.
              OPTIONAL { ?review pq:P400 ?platform }
              OPTIONAL { ?review pq:P585 ?date }
            }
            """);
        using var request = new HttpRequestMessage(
            HttpMethod.Get, $"{Service}?query={Uri.EscapeDataString(question)}");
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/sparql-results+json"));

        // Wikidata turns away programs that don't say what they are.
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue("game-launcher", "1.0"));
        using var answer = await http.SendAsync(request, cancellation).ConfigureAwait(false);
        answer.EnsureSuccessStatusCode();
        return await answer.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
    }

    /// <summary>Leaves out shares of critics, such as 66%, which are something else than a score.</summary>
    [GeneratedRegex(@"^\d+(\.\d+)?/\d+$")]
    private static partial Regex Points();
}
