using System.Globalization;
using System.Net;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Steam;

/// <summary>
/// The user's Steam account, reached the way Steam's own website does it. Signing in there leaves a cookie that works
/// for months. Whoever shows it gets a token for a day, and with that Steam lists the user's games.
/// </summary>
/// <param name="http">Must not follow redirects or keep cookies: this class does both, to see where they go.</param>
/// <param name="findName">Knows the name that belongs to a Steam id, or null.</param>
public sealed class SteamAccount(HttpClient http, Func<string, string?> findName) : IStoreAccount
{
    private const string LastPage = "https://store.steampowered.com/explore/";
    private const string Games = "https://api.steampowered.com/IPlayerService/GetOwnedGames/v1/"
        + "?include_appinfo=1&include_played_free_games=1&language=english";

    private const string LongCookie = "steamRefresh_steam";
    private const string ShortCookie = "steamLoginSecure";
    private const int MostRedirects = 6;
    private const int MostTries = 4;

    private static readonly Uri RenewalPage =
        new("https://login.steampowered.com/jwt/refresh?redir=" + Uri.EscapeDataString(LastPage));

    /// <summary>Steam often says "too many requests" to the first one.</summary>
    public TimeSpan BetweenTries { get; init; } = TimeSpan.FromSeconds(2);

    public StoreId Store => StoreId.Steam;

    public string DisplayName => "Steam";

    public Uri SignInPage { get; } = new("https://store.steampowered.com/login/?redir=explore%2F");

    public SignInCookie? Cookie { get; } = new(RenewalPage, LongCookie);

    public bool IsLastPage(Uri address) => address.GetLeftPart(UriPartial.Path) == LastPage;

    public string? FindCode(LastSignInPage page) =>
        IsLastPage(page.Address) && !string.IsNullOrEmpty(page.Cookie) ? page.Cookie : null;

    public Task<StoreSession> SignInAsync(string code, CancellationToken cancellation) =>
        ExchangeAsync(code, cancellation);

    public Task<StoreSession> RenewAsync(StoreSession session, CancellationToken cancellation) =>
        ExchangeAsync(session.RefreshToken, cancellation);

    public async Task<IReadOnlyList<FoundGame>> FindGamesAsync(StoreSession session, CancellationToken cancellation)
    {
        var address = $"{Games}&steamid={session.AccountId}&access_token={Uri.EscapeDataString(session.AccessToken)}";
        var answer = await AskPatientlyAsync(address, cancellation).ConfigureAwait(false);
        return answer.GetProperty("response").Items("games").Select(Read).OfType<FoundGame>().ToList();
    }

    private static FoundGame? Read(JsonElement game)
    {
        if (game.Number("appid") is not { } id || game.Text("name") is not { } name)
        {
            return null;
        }

        var lastPlayed = (long)(game.Number("rtime_last_played") ?? 0);
        return new FoundGame
        {
            StoreGameId = id.ToString(CultureInfo.InvariantCulture),
            Name = name.Trim(),
            Played = TimeSpan.FromMinutes(game.Number("playtime_forever") ?? 0),
            LastPlayed = lastPlayed > 0 ? DateTimeOffset.FromUnixTimeSeconds(lastPlayed) : null,
        };
    }

    private async Task<JsonElement> AskPatientlyAsync(string address, CancellationToken cancellation)
    {
        for (var tries = 1; ; tries++)
        {
            try
            {
                return await http.GetAsync(address, null, cancellation).ConfigureAwait(false);
            }
            catch (HttpRequestException problem)
                when (problem.StatusCode == HttpStatusCode.TooManyRequests && tries < MostTries)
            {
                await Task.Delay(BetweenTries, cancellation).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Follows Steam from its sign-in site to its shop, which hands out the token.</summary>
    private async Task<StoreSession> ExchangeAsync(string longCookie, CancellationToken cancellation)
    {
        var address = RenewalPage;
        for (var step = 0; step < MostRedirects && IsSteam(address); step++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            if (address.Host == RenewalPage.Host)
            {
                request.Headers.Add("Cookie", $"{LongCookie}={longCookie}");
            }

            using var response = await http
                .SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellation).ConfigureAwait(false);
            longCookie = FindCookie(response, LongCookie) ?? longCookie;
            if (FindCookie(response, ShortCookie) is { } token)
            {
                return CreateSession(Uri.UnescapeDataString(token), longCookie);
            }

            if (response.Headers.Location is not { } next)
            {
                // Steam being out of order is no reason to ask the user to sign in again.
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException("Steam didn't renew the session.", null, response.StatusCode);
                }

                break;
            }

            address = new Uri(address, next);
        }

        throw new SignInRefusedException("Steam wants the user to sign in again.");
    }

    private static bool IsSteam(Uri address) => address.Scheme == Uri.UriSchemeHttps
        && address.Host.EndsWith(".steampowered.com", StringComparison.Ordinal);

    /// <summary>Empty when Steam takes the cookie back, which it does for someone who is signed out.</summary>
    private static string? FindCookie(HttpResponseMessage response, string name) =>
        !response.Headers.TryGetValues("Set-Cookie", out var cookies) ? null : cookies
            .Select(cookie => cookie.Split(';')[0].Split('=', 2))
            .Where(cookie => cookie.Length == 2 && cookie[0] == name)
            .Select(cookie => cookie[1])
            .LastOrDefault(value => value.Length > 0 && value != "deleted");

    /// <param name="shortCookie">The Steam id, two bars, and the token.</param>
    /// <param name="longCookie">What gets the next one.</param>
    private StoreSession CreateSession(string shortCookie, string longCookie) =>
        shortCookie.Split("||") is [var id, var token] && id.Length > 0 && id.All(char.IsAsciiDigit)
            ? new StoreSession(id, findName(id) ?? "you", token, longCookie, ExpiryOf(token))
            : throw new SignInRefusedException("Steam's answer has no token.");

    /// <summary>The middle part of the token says, among other things, how long it works.</summary>
    private static DateTimeOffset ExpiryOf(string token)
    {
        try
        {
            var middle = token.Split('.')[1].Replace('-', '+').Replace('_', '/');
            var padding = new string('=', (4 - (middle.Length % 4)) % 4);
            using var content = JsonDocument.Parse(Convert.FromBase64String(middle + padding));
            return DateTimeOffset.FromUnixTimeSeconds((long)content.RootElement.Number("exp")!);
        }
        catch (Exception problem) when (problem is FormatException or JsonException or IndexOutOfRangeException
            or InvalidOperationException)
        {
            throw new SignInRefusedException("Steam's token looks different.");
        }
    }
}
