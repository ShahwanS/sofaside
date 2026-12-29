using System.Net;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>What a game looks like and who made it.</summary>
public sealed record GameDescription(Artwork Artwork, GameDetails Details);

/// <summary>
/// GOG's public list of games, which also knows those of other shops. It is open to everyone, so it is asked without
/// saying who the user is.
/// </summary>
/// <param name="http">Sends the requests.</param>
/// <param name="cacheFolder">Where the answers are kept.</param>
public sealed class GamesDatabase(HttpClient http, string cacheFolder)
{
    private const string Address = "https://gamesdb.gog.com/platforms/";

    private readonly AnswerCache _answers = new(cacheFolder);

    /// <param name="platform">GOG's word for the shop, such as "gog" or "riot".</param>
    /// <param name="id">The shop's identifier for the game.</param>
    /// <param name="cancellation">Stops the request.</param>
    /// <returns>Null when GOG doesn't know the game.</returns>
    public async Task<GameDescription?> FindAsync(string platform, string id, CancellationToken cancellation)
    {
        var answer = await _answers.GetAsync(id, Ask).ConfigureAwait(false);
        return answer is { } release && release.TryGetProperty("game", out var game)
            ? new GameDescription(ReadArtwork(game), ReadDetails(game))
            : null;

        async Task<JsonElement?> Ask()
        {
            var address = $"{Address}{platform}/external_releases/{Uri.EscapeDataString(id)}";
            try
            {
                return await http.GetAsync(address, null, cancellation).ConfigureAwait(false);
            }
            catch (HttpRequestException problem) when (problem.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }
        }
    }

    private static Artwork ReadArtwork(JsonElement game) => new(
        Cover: Picture(game, "vertical_cover", "_glx_vertical_cover", "jpg"),
        Background: Picture(game, "background", "", "jpg"),
        Logo: Picture(game, "logo", "", "png"));

    /// <summary>GOG's pictures have a gap in their address for the size.</summary>
    private static string? Picture(JsonElement game, string kind, string size, string type) =>
        game.TryGetProperty(kind, out var picture) && picture.ValueKind == JsonValueKind.Object
            ? picture.Text("url_format")?.Replace("{formatter}", size).Replace("{ext}", type)
            : null;

    private static GameDetails ReadDetails(JsonElement game) => new()
    {
        Developers = Names(game, "developers"),
        Publishers = Names(game, "publishers"),
        Description = game.TryGetProperty("summary", out var summary) ? summary.Text("*") : null,
        Genres = game.Items("genres")
            .Select(item => item.TryGetProperty("name", out var names) ? names.Text("*") : null)
            .OfType<string>()
            .ToList(),
    };

    private static List<string> Names(JsonElement game, string kind) =>
        game.Items(kind).Select(item => item.Text("name")).OfType<string>().ToList();
}
