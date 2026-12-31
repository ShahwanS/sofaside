using System.Net;
using Sofaside.Core.Stores;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Tests;

public sealed class EpicAccountTests : IDisposable
{
    private const string Library = "https://library-service.live.use1a.on.epicgames.com/library/api/public/";
    private const string Token = "https://account-public-service-prod03.ol.epicgames.com/account/api/oauth/token";
    private const string Catalogue =
        "https://catalog-public-service-prod06.ol.epicgames.com/catalog/api/shared/namespace/";

    private static readonly StoreSession Session = new("me", "Sam", "access", "refresh", DateTimeOffset.MaxValue);
    private readonly TemporaryFolder _cache = new();
    private readonly FakeStore _epic = new();
    private readonly HttpClient _http;
    private readonly EpicAccount _account;

    public EpicAccountTests()
    {
        _http = new HttpClient(_epic);
        _account = new EpicAccount(_http, _cache.Path);
    }

    public void Dispose()
    {
        _http.Dispose();
        _cache.Dispose();
    }

    [Theory]
    [InlineData("https://www.epicgames.com/id/api/redirect?clientId=x", "abc123")]
    [InlineData("https://www.epicgames.com/id/login", null)]
    [InlineData("https://www.epicgames.com.example.test/id/api/redirect", null)]
    [InlineData("http://www.epicgames.com/id/api/redirect", null)]
    public void Takes_a_code_only_from_epics_last_page(string address, string? expected) =>
        Assert.Equal(expected, _account.FindCode(
            new LastSignInPage(new Uri(address), """{ "authorizationCode": "abc123" }""")));

    [Fact]
    public void There_is_no_code_before_the_user_signed_in() => Assert.Null(_account.FindCode(new LastSignInPage(
        new Uri("https://www.epicgames.com/id/api/redirect"), """{"authorizationCode":null,"sid":null}""")));

    [Fact]
    public async Task Exchanges_the_code_for_a_session()
    {
        _epic.On(Token, """
            { "access_token": "a", "refresh_token": "r", "expires_in": 7200, "account_id": "me", "displayName": "Sam" }
            """);

        var session = await _account.SignInAsync("abc", CancellationToken.None);

        Assert.Equal(new StoreSession("me", "Sam", "a", "r", session.ExpiresAt), session);
        Assert.True(session.ExpiresAt > DateTimeOffset.Now.AddHours(1));
        Assert.Contains("code=abc", _epic.Asked.Single().Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Knows_the_newest_version_of_each_game()
    {
        _epic.On("https://launcher-public-service-prod06.ol.epicgames.com/launcher/api/public/assets/Windows", """
            [{ "appName": "Calluna", "buildVersion": "1.1", "labelName": "Live-Windows" }, { "appName": "Broken" }]
            """);
        var versions = new PublishedVersions();

        await _account.FindVersionsAsync(Session, versions, CancellationToken.None);

        Assert.True(versions.IsOld("Calluna", "1.0"));
        Assert.False(versions.IsOld("Calluna", "1.1"));
        Assert.False(versions.IsOld("Broken", "1.0"));
        Assert.Equal("access", _epic.Asked.Single().Token);
    }

    [Fact]
    public async Task Says_when_the_user_has_to_sign_in_again()
    {
        _epic.On(Token, "{}", HttpStatusCode.BadRequest);

        await Assert.ThrowsAsync<SignInRefusedException>(() => _account.RenewAsync(Session, CancellationToken.None));
    }

    [Fact]
    public async Task Lists_games_from_all_pages_with_their_hours_and_leaves_out_the_rest()
    {
        _epic
            .On(Library + "items?includeMetadata=true&platform=Windows&cursor=next", """
                { "records": [{ "namespace": "n2", "catalogItemId": "c2", "appName": "Fennel" }] }
                """)
            .On(Library + "items", """
                { "responseMetadata": { "nextCursor": "next" }, "records": [
                  { "namespace": "n1", "catalogItemId": "c1", "appName": "Calluna" },
                  { "namespace": "n3", "catalogItemId": "c3", "appName": "Extra" },
                  { "namespace": "ue", "catalogItemId": "c4", "appName": "Engine" },
                  { "namespace": "n5", "catalogItemId": "c5", "appName": "Test", "sandboxType": "PRIVATE" },
                  { "namespace": "n6", "catalogItemId": "gone", "appName": "Gone" }] }
                """)
            .On(Library + "playtime/account/me/all", """[{ "artifactId": "Calluna", "totalTime": 5400 }]""")
            .On(Catalogue + "n1", Describe("c1", "Control", ""))
            .On(Catalogue + "n2", Describe("c2", "Borderlands 3", ""))
            .On(Catalogue + "n3", Describe("c3", "Control: Extra", """, "mainGameItem": { "id": "c1" }"""));

        var games = await _account.FindGamesAsync(Session, CancellationToken.None);

        Assert.Equal(["Control", "Borderlands 3"], games.Select(game => game.Name));
        Assert.Equal(["Calluna", "Fennel"], games.Select(game => game.StoreGameId));
        Assert.Equal(TimeSpan.FromMinutes(90), games[0].Played);
        Assert.Null(games[1].Played);
        Assert.DoesNotContain(games, game => game.IsInstalled);
    }

    [Fact]
    public async Task Asks_about_each_game_only_once()
    {
        _epic
            .On(Library + "items", """
                { "records": [{ "namespace": "n1", "catalogItemId": "c1", "appName": "Calluna" }] }
                """)
            .On(Catalogue + "n1", Describe("c1", "Control", ""));

        await _account.FindGamesAsync(Session, CancellationToken.None);
        var again = await _account.FindGamesAsync(Session, CancellationToken.None);

        Assert.Single(again);
        Assert.Single(_epic.Asked, asked => asked.Address.StartsWith(Catalogue, StringComparison.Ordinal));
    }

    private static string Describe(string id, string title, string more) => $$"""
        { "{{id}}": { "title": "{{title}}", "categories": [{ "path": "games" }, { "path": "applications" }],
          "releaseInfo": [{ "appId": "Other" }]{{more}} } }
        """;
}
