using Sofaside.Core.Stores;
using Sofaside.Stores.Gog;

namespace Sofaside.Stores.Tests;

public sealed class GogAccountTests : IDisposable
{
    private const string Products =
        "https://embed.gog.com/account/getFilteredProducts?mediaType=1&sortBy=title&page=";
    private const string Description = "https://gamesdb.gog.com/platforms/gog/external_releases/";

    private static readonly StoreSession Session = new("42", "Sam", "access", "refresh", DateTimeOffset.MaxValue);
    private readonly TemporaryFolder _cache = new();
    private readonly FakeStore _gog = new();
    private readonly HttpClient _http;
    private readonly GogAccount _account;

    public GogAccountTests()
    {
        _http = new HttpClient(_gog);
        _account = new GogAccount(_http, new GamesDatabase(_http, _cache.Path));
    }

    public void Dispose()
    {
        _http.Dispose();
        _cache.Dispose();
    }

    [Theory]
    [InlineData("https://embed.gog.com/on_login_success?origin=client&code=a%2Bb", "a+b")]
    [InlineData("https://embed.gog.com/on_login_success?origin=client", null)]
    [InlineData("https://login.gog.com/auth?code=abc", null)]
    [InlineData("https://embed.gog.com.example.test/on_login_success?code=abc", null)]
    public void Takes_a_code_only_from_gogs_last_page(string address, string? expected) =>
        Assert.Equal(expected, _account.FindCode(new LastSignInPage(new Uri(address), "")));

    [Fact]
    public async Task Signs_in_and_learns_the_users_name()
    {
        _gog
            .On("https://auth.gog.com/token?", """
                { "access_token": "a", "refresh_token": "r", "expires_in": 3600, "user_id": "42" }
                """)
            .On("https://embed.gog.com/userData.json", """{ "username": "Sam" }""");

        var session = await _account.SignInAsync("a+b", CancellationToken.None);

        Assert.Equal(new StoreSession("42", "Sam", "a", "r", session.ExpiresAt), session);
        Assert.Contains("code=a%2Bb&", _gog.Asked[0].Address, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Lists_games_with_pictures_and_hours()
    {
        _gog
            .On(Products + "1", """
                { "totalPages": 2, "products": [
                  { "id": 1207658924, "title": "The Witcher", "isGame": true },
                  { "id": 5, "title": "A film", "isGame": false }] }
                """)
            .On(Products + "2", """
                { "totalPages": 2, "products": [{ "id": 7, "title": "Beneath a Steel Sky", "isGame": true }] }
                """)
            .On("https://embed.gog.com/u/Sam/games/stats", """
                { "pages": 1, "_embedded": { "items": [
                  { "game": { "id": "1207658924" },
                    "stats": { "42": { "playtime": 90, "lastSession": "2026-01-02T03:04:05+00:00" } } },
                  { "game": { "id": "7" }, "stats": [] }] } }
                """)
            .On(Description + "1207658924", """
                { "game": { "vertical_cover": { "url_format": "https://e.test/a{formatter}.{ext}" },
                  "developers": [{ "name": "CD Projekt RED" }], "genres": [{ "name": { "*": "RPG" } }] } }
                """);

        var games = await _account.FindGamesAsync(Session, CancellationToken.None);

        Assert.Equal(["1207658924", "7"], games.Select(game => game.StoreGameId));
        Assert.Equal("https://e.test/a_glx_vertical_cover.jpg", games[0].Artwork.Cover);
        Assert.Equal(["RPG"], games[0].Details.Genres);
        Assert.Equal(TimeSpan.FromMinutes(90), games[0].Played);
        Assert.Equal(2026, games[0].LastPlayed?.Year);
        Assert.Null(games[1].Played);
    }

    [Fact]
    public async Task The_token_only_goes_to_places_that_need_it()
    {
        _gog.On(Products, """{ "products": [{ "id": 7, "title": "Beneath a Steel Sky", "isGame": true }] }""");

        await _account.FindGamesAsync(Session, CancellationToken.None);

        Assert.Null(_gog.Asked.Single(asked => asked.Address.StartsWith(Description, StringComparison.Ordinal)).Token);
        Assert.Equal("access", _gog.Asked[0].Token);
    }
}
