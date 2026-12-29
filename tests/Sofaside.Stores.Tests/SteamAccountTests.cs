using System.Net;
using System.Text;
using Sofaside.Core.Stores;
using Sofaside.Stores.Steam;

namespace Sofaside.Stores.Tests;

public sealed class SteamAccountTests : IDisposable
{
    private const string Id = "76561197960265729";
    private static readonly DateTimeOffset Expiry = DateTimeOffset.FromUnixTimeSeconds(1_800_000_000);
    private readonly FakeSteam _steam = new();
    private readonly HttpClient _http;
    private readonly SteamAccount _account;

    public SteamAccountTests()
    {
        _http = new HttpClient(_steam);
        _account = new SteamAccount(_http, id => id == Id ? "Sam" : null) { BetweenTries = TimeSpan.Zero };
    }

    public void Dispose() => _http.Dispose();

    [Theory]
    [InlineData("https://store.steampowered.com/explore/", "long", "long")]
    [InlineData("https://store.steampowered.com/explore/", null, null)]
    [InlineData("https://store.steampowered.com/login/", "long", null)]
    [InlineData("https://store.steampowered.com.example.test/explore/", "long", null)]
    public void Takes_the_cookie_only_after_the_user_signed_in(string address, string? cookie, string? expected) =>
        Assert.Equal(expected, _account.FindCode(new LastSignInPage(new Uri(address), "", cookie)));

    [Fact]
    public async Task Exchanges_the_cookie_for_a_token_and_shows_it_only_to_the_sign_in_site()
    {
        var session = await _account.SignInAsync("long", CancellationToken.None);

        Assert.Equal(new StoreSession(Id, "Sam", FakeSteam.Token, "longer", Expiry), session);
        Assert.Equal(["steamRefresh_steam=long", null], _steam.Cookies);
    }

    [Theory]
    [InlineData("https://store.steampowered.com/explore/")]
    [InlineData("https://example.test/")]
    public async Task Asks_the_user_to_sign_in_again_when_steam_hands_out_nothing(string next)
    {
        _steam.Next = next;

        await Assert.ThrowsAsync<SignInRefusedException>(() => _account.SignInAsync("old", CancellationToken.None));

        Assert.DoesNotContain("example.test", _steam.Hosts);
    }

    [Fact]
    public async Task A_steam_that_is_out_of_order_does_not_end_the_session()
    {
        _steam.Next = null;

        await Assert.ThrowsAsync<HttpRequestException>(() => _account.SignInAsync("long", CancellationToken.None));
    }

    [Fact]
    public async Task Lists_every_game_with_its_hours_and_is_patient()
    {
        _steam.TimesTooBusy = 2;
        var session = await _account.SignInAsync("long", CancellationToken.None);

        var games = await _account.FindGamesAsync(session, CancellationToken.None);

        Assert.Equal(["Limbo", "Fez"], games.Select(game => game.Name));
        Assert.Equal(TimeSpan.FromMinutes(90), games[0].Played);
        Assert.Equal(2026, games[0].LastPlayed?.Year);
        Assert.Null(games[1].LastPlayed);
        Assert.All(games, game => Assert.False(game.IsInstalled));
    }

    /// <summary>Sends visitors on the same way as the real one: sign-in site, shop, done.</summary>
    private sealed class FakeSteam : HttpMessageHandler
    {
        public static readonly string Token =
            $"head.{Convert.ToBase64String(Encoding.UTF8.GetBytes("""{"exp":1800000000}""")).TrimEnd('=')}.sign";

        public string? Next { get; set; } = "https://store.steampowered.com/login/settoken?auth=x";
        public int TimesTooBusy { get; set; }
        public List<string?> Cookies { get; } = [];
        public List<string> Hosts { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            var address = request.RequestUri!;
            Hosts.Add(address.Host);
            return Task.FromResult(address.Host == "api.steampowered.com" ? ListGames() : Exchange(request));
        }

        private HttpResponseMessage Exchange(HttpRequestMessage request)
        {
            Cookies.Add(request.Headers.TryGetValues("Cookie", out var cookies) ? cookies.Single() : null);
            if (request.RequestUri!.Host == "store.steampowered.com")
            {
                var shop = new HttpResponseMessage(HttpStatusCode.OK);
                var value = request.RequestUri.AbsolutePath == "/login/settoken" ? $"{Id}%7C%7C{Token}" : "deleted";
                shop.Headers.Add("Set-Cookie", $"steamLoginSecure={value}; Path=/; Secure; HttpOnly");
                return shop;
            }

            if (Next is null)
            {
                return new HttpResponseMessage(HttpStatusCode.BadGateway);
            }

            var answer = new HttpResponseMessage(HttpStatusCode.Redirect);
            answer.Headers.Location = new Uri(Next);
            answer.Headers.Add("Set-Cookie", "steamRefresh_steam=longer; Path=/; Secure; HttpOnly");
            return answer;
        }

        private HttpResponseMessage ListGames() => TimesTooBusy-- > 0
            ? new HttpResponseMessage(HttpStatusCode.TooManyRequests)
            : new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""
                    { "response": { "game_count": 2, "games": [
                      { "appid": 48000, "name": "Limbo", "playtime_forever": 90, "rtime_last_played": 1767323045 },
                      { "appid": 224760, "name": "Fez ", "playtime_forever": 0, "rtime_last_played": 0 },
                      { "appid": 5 }] } }
                    """),
            };
    }
}
