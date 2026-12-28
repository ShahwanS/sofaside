using System.Globalization;
using System.Net;
using System.Text.Json;
using Alcove.Core.Games;
using Alcove.Core.Stores;
using Alcove.Core.Text;
using Alcove.Stores.Reading;

namespace Alcove.Stores.Gog;

/// <summary>
/// The user's GOG account, reached the way GOG Galaxy does it. GOG doesn't document it; its community does, at
/// gogapidocs.readthedocs.io.
/// </summary>
/// <param name="http">Sends the requests.</param>
/// <param name="cacheFolder">Where descriptions of games are kept.</param>
public sealed class GogAccount(HttpClient http, string cacheFolder) : IStoreAccount
{
    /// <summary>These two name Galaxy, not the user. They are the same for everyone and widely known.</summary>
    private const string ClientId = "46899977096215655";
    private const string ClientSecret = "9d85c43b1482497dbbce61f6e4aa173a433796eeae2ca8c5f6129f2dc4de46d9";

    private const string Client = $"client_id={ClientId}&client_secret={ClientSecret}";
    private const string LastPage = "https://embed.gog.com/on_login_success";
    private const string DescriptionAddress = "https://gamesdb.gog.com/platforms/gog/external_releases/";

    /// <summary>Far more than anyone has. Only there so a strange answer can't keep Alcove asking forever.</summary>
    private const int MostPages = 200;

    private static readonly string ReturnAddress = Uri.EscapeDataString(LastPage + "?origin=client");

    private readonly AnswerCache _descriptions = new(cacheFolder);

    public StoreId Store => StoreId.Gog;

    public string DisplayName => "GOG";

    public Uri SignInPage { get; } = new("https://auth.gog.com/auth?response_type=code&layout=client2"
        + $"&client_id={ClientId}&redirect_uri={ReturnAddress}");

    public bool IsLastPage(Uri address) => address.GetLeftPart(UriPartial.Path) == LastPage;

    public string? FindCode(Uri address, string pageText) => !IsLastPage(address) ? null : address.Query
        .TrimStart('?')
        .Split('&')
        .Where(part => part.StartsWith("code=", StringComparison.Ordinal))
        .Select(part => Uri.UnescapeDataString(part["code=".Length..]))
        .FirstOrDefault(code => code.Length > 0);

    public async Task<StoreSession> SignInAsync(string code, CancellationToken cancellation)
    {
        var exchange = $"grant_type=authorization_code&code={Uri.EscapeDataString(code)}&redirect_uri={ReturnAddress}";
        var session = await AskForSessionAsync(exchange, "you", cancellation).ConfigureAwait(false);
        var user = await http.GetAsync("https://embed.gog.com/userData.json", session, cancellation)
            .ConfigureAwait(false);
        return session with { Name = user.Text("username") ?? session.Name };
    }

    public Task<StoreSession> RenewAsync(StoreSession session, CancellationToken cancellation) => AskForSessionAsync(
        $"grant_type=refresh_token&refresh_token={Uri.EscapeDataString(session.RefreshToken)}",
        session.Name,
        cancellation);

    public async Task<IReadOnlyList<FoundGame>> FindGamesAsync(StoreSession session, CancellationToken cancellation)
    {
        var played = FindPlayedAsync(session, cancellation);
        var pages = await ReadPagesAsync(
            page => $"https://embed.gog.com/account/getFilteredProducts?mediaType=1&sortBy=title&page={page}",
            "totalPages",
            session,
            cancellation).ConfigureAwait(false);
        var owned = pages.SelectMany(page => page.Items("products")).Where(product => product.Flag("isGame")).ToList();
        var games = await StoreRequests.ForEachAsync(owned, DescribeAsync, cancellation).ConfigureAwait(false);
        var records = await played.ConfigureAwait(false);
        return games
            .OfType<FoundGame>()
            .DistinctBy(game => game.StoreGameId)
            .Select(game => records.TryGetValue(game.StoreGameId, out var record)
                ? game with { Played = record.Played, LastPlayed = record.LastPlayed }
                : game)
            .ToList();
    }

    /// <summary>GOG's pictures have a gap in their address for the size.</summary>
    private static string? Picture(JsonElement game, string kind, string size, string type) =>
        game.TryGetProperty(kind, out var picture) && picture.ValueKind == JsonValueKind.Object
            ? picture.Text("url_format")?.Replace("{formatter}", size).Replace("{ext}", type)
            : null;

    private async Task<StoreSession> AskForSessionAsync(
        string exchange, string name, CancellationToken cancellation)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, $"https://auth.gog.com/token?{Client}&{exchange}");
        var answer = await http.ReadSessionAsync(request, cancellation).ConfigureAwait(false);
        return new StoreSession(
            answer.Required("user_id"),
            name,
            answer.Required("access_token"),
            answer.Required("refresh_token"),
            DateTimeOffset.Now.AddSeconds(answer.Number("expires_in") ?? 0));
    }

    private async Task<IReadOnlyList<JsonElement>> ReadPagesAsync(
        Func<int, string> address, string countName, StoreSession session, CancellationToken cancellation)
    {
        var pages = new List<JsonElement>();
        var count = 1;
        for (var page = 1; page <= Math.Min(count, MostPages); page++)
        {
            var answer = await http.GetAsync(address(page), session, cancellation).ConfigureAwait(false);
            count = (int)(answer.Number(countName) ?? 1);
            pages.Add(answer);
        }

        return pages;
    }

    private async Task<FoundGame?> DescribeAsync(JsonElement product, CancellationToken cancellation)
    {
        if (product.Number("id") is not { } number || product.Text("title") is not { } title)
        {
            return null;
        }

        var id = number.ToString(CultureInfo.InvariantCulture);
        var game = new FoundGame { StoreGameId = id, Name = title };
        var answer = await _descriptions.GetAsync(id, Ask).ConfigureAwait(false);
        return answer is { } release && release.TryGetProperty("game", out var described)
            ? game with { Artwork = ReadArtwork(described), Details = ReadDetails(described) }
            : game;

        async Task<JsonElement?> Ask()
        {
            try
            {
                // Open to everyone, so it is asked without saying who the user is.
                return await http.GetAsync(DescriptionAddress + id, null, cancellation).ConfigureAwait(false);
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

    private static GameDetails ReadDetails(JsonElement game) => new()
    {
        Developers = game.Items("developers").Select(item => item.Text("name")).OfType<string>().ToList(),
        Publishers = game.Items("publishers").Select(item => item.Text("name")).OfType<string>().ToList(),
        Genres = game.Items("genres")
            .Select(item => item.TryGetProperty("name", out var names) ? names.Text("*") : null)
            .OfType<string>()
            .ToList(),
    };

    /// <summary>Hours are a nice extra, and GOG only has them for games started from Galaxy.</summary>
    private async Task<Dictionary<string, PlayRecord>> FindPlayedAsync(
        StoreSession session, CancellationToken cancellation)
    {
        try
        {
            var user = Uri.EscapeDataString(session.Name);
            var pages = await ReadPagesAsync(
                page => $"https://embed.gog.com/u/{user}/games/stats?sort=recent_playtime&order=desc&page={page}",
                "pages",
                session,
                cancellation).ConfigureAwait(false);
            return GogPlayRecords.Read(pages, session.AccountId);
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or InvalidOperationException)
        {
            return [];
        }
    }
}
