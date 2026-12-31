using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Epic;

/// <summary>
/// The user's Epic account, reached the way Epic's own launcher does it. None of this is documented by Epic.
/// </summary>
/// <param name="http">Sends the requests.</param>
/// <param name="cacheFolder">Where descriptions of games are kept.</param>
public sealed partial class EpicAccount(HttpClient http, string cacheFolder) : IStoreAccount
{
    /// <summary>These two name the launcher, not the user. They are the same for everyone and widely known.</summary>
    private const string ClientId = "34a02cf8f4414e29b15921876da36f9a";
    private const string ClientSecret = "daafbccc737745039dffe53d94fc76cf";

    private const string TokenAddress =
        "https://account-public-service-prod03.ol.epicgames.com/account/api/oauth/token";
    private const string LibraryAddress = "https://library-service.live.use1a.on.epicgames.com/library/api/public/";
    private const string CatalogueAddress =
        "https://catalog-public-service-prod06.ol.epicgames.com/catalog/api/shared/namespace/";
    private const string VersionsAddress =
        "https://launcher-public-service-prod06.ol.epicgames.com/launcher/api/public/assets/Windows?label=Live";
    private const string LastPage = "https://www.epicgames.com/id/api/redirect";

    /// <summary>Far more than anyone has. Only there so a strange answer can't keep Sofaside asking forever.</summary>
    private const int MostPages = 200;

    private readonly AnswerCache _catalogue = new(cacheFolder);

    public StoreId Store => StoreId.Epic;

    public string DisplayName => "Epic Games";

    public Uri SignInPage { get; } = new("https://www.epicgames.com/id/login?redirectUrl="
        + Uri.EscapeDataString($"{LastPage}?clientId={ClientId}&responseType=code"));

    public bool IsLastPage(Uri address) => address.GetLeftPart(UriPartial.Path) == LastPage;

    public string? FindCode(LastSignInPage page) =>
        IsLastPage(page.Address) && Code().Match(page.Text) is { Success: true } match
            ? match.Groups[1].Value
            : null;

    public Task<StoreSession> SignInAsync(string code, CancellationToken cancellation) =>
        AskForSessionAsync(new() { ["grant_type"] = "authorization_code", ["code"] = code }, cancellation);

    public Task<StoreSession> RenewAsync(StoreSession session, CancellationToken cancellation) => AskForSessionAsync(
        new() { ["grant_type"] = "refresh_token", ["refresh_token"] = session.RefreshToken },
        cancellation);

    public async Task<IReadOnlyList<FoundGame>> FindGamesAsync(StoreSession session, CancellationToken cancellation)
    {
        var played = FindPlayedAsync(session, cancellation);
        var owned = await FindOwnedAsync(session, cancellation).ConfigureAwait(false);
        var games = await StoreRequests
            .ForEachAsync(owned, (item, token) => DescribeAsync(item, session, token), cancellation)
            .ConfigureAwait(false);
        var hours = await played.ConfigureAwait(false);
        return games
            .OfType<FoundGame>()
            .DistinctBy(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase)
            .Select(game => game with
            {
                Played = hours.TryGetValue(game.StoreGameId, out var time) ? time : null,
            })
            .ToList();
    }

    /// <summary>Asks which version of each game the launcher would install now.</summary>
    public async Task FindVersionsAsync(
        StoreSession session, PublishedVersions versions, CancellationToken cancellation)
    {
        var answer = await http.GetAsync(VersionsAddress, session, cancellation).ConfigureAwait(false);
        foreach (var asset in answer.EnumerateArray())
        {
            if (asset.Text("appName") is { } game && asset.Text("buildVersion") is { } newest)
            {
                versions.Set(game, installed => installed != newest);
            }
        }
    }

    [GeneratedRegex("""authorizationCode"\s*:\s*"([0-9a-zA-Z]+)""")]
    private static partial Regex Code();

    private async Task<StoreSession> AskForSessionAsync(
        Dictionary<string, string> fields, CancellationToken cancellation)
    {
        fields["token_type"] = "eg1";
        var client = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{ClientId}:{ClientSecret}"));
        var request = new HttpRequestMessage(HttpMethod.Post, TokenAddress)
        {
            Content = new FormUrlEncodedContent(fields),
            Headers = { Authorization = new AuthenticationHeaderValue("Basic", client) },
        };
        var answer = await http.ReadSessionAsync(request, cancellation).ConfigureAwait(false);
        return new StoreSession(
            answer.Required("account_id"),
            answer.Text("displayName") ?? "you",
            answer.Required("access_token"),
            answer.Required("refresh_token"),
            DateTimeOffset.Now.AddSeconds(answer.Number("expires_in") ?? 0));
    }

    private async Task<IReadOnlyList<OwnedItem>> FindOwnedAsync(StoreSession session, CancellationToken cancellation)
    {
        var owned = new List<OwnedItem>();
        string? cursor = null;
        for (var page = 0; page < MostPages; page++)
        {
            var address = LibraryAddress + "items?includeMetadata=true&platform=Windows"
                + (cursor is null ? "" : "&cursor=" + Uri.EscapeDataString(cursor));
            var answer = await http.GetAsync(address, session, cancellation).ConfigureAwait(false);
            owned.AddRange(answer.Items("records").Select(ReadOwned).OfType<OwnedItem>());
            cursor = answer.TryGetProperty("responseMetadata", out var more) ? more.Text("nextCursor") : null;
            if (cursor is null)
            {
                break;
            }
        }

        return owned;
    }

    /// <summary>"ue" is where Epic keeps things for the Unreal Engine; private items are tests by developers.</summary>
    private static OwnedItem? ReadOwned(JsonElement record) =>
        record.Text("namespace") is { } space && space != "ue" && record.Text("sandboxType") != "PRIVATE"
        && record.Text("catalogItemId") is { } item && record.Text("appName") is { } app
            ? new OwnedItem(space, item, app)
            : null;

    private async Task<FoundGame?> DescribeAsync(
        OwnedItem owned, StoreSession session, CancellationToken cancellation)
    {
        var item = await _catalogue.GetAsync(owned.CatalogueId, Ask).ConfigureAwait(false);

        // The account's name for the game is the one the launcher starts it by.
        return item is { } found && EpicCatalogue.ReadGame(found) is { } game
            ? game with { StoreGameId = owned.AppName }
            : null;

        async Task<JsonElement?> Ask()
        {
            var id = Uri.EscapeDataString(owned.CatalogueId);
            var address = $"{CatalogueAddress}{Uri.EscapeDataString(owned.Namespace)}/bulk/items?id={id}"
                + "&country=US&locale=en-US&includeMainGameDetails=true";
            try
            {
                var answer = await http.GetAsync(address, session, cancellation).ConfigureAwait(false);
                return answer.TryGetProperty(owned.CatalogueId, out var described) ? described : null;
            }
            catch (HttpRequestException problem) when (problem.StatusCode == HttpStatusCode.NotFound)
            {
                // Epic removed it from the shop altogether.
                return null;
            }
        }
    }

    /// <summary>Hours are a nice extra: without them the games are still worth showing.</summary>
    private async Task<Dictionary<string, TimeSpan>> FindPlayedAsync(
        StoreSession session, CancellationToken cancellation)
    {
        var played = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);
        try
        {
            var address = $"{LibraryAddress}playtime/account/{Uri.EscapeDataString(session.AccountId)}/all";
            var answer = await http.GetAsync(address, session, cancellation).ConfigureAwait(false);
            foreach (var item in answer.EnumerateArray())
            {
                if (item.Text("artifactId") is { } id && item.Number("totalTime") is { } seconds)
                {
                    played[id] = TimeSpan.FromSeconds(seconds);
                }
            }
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or InvalidOperationException)
        {
            return played;
        }

        return played;
    }

    private sealed record OwnedItem(string Namespace, string CatalogueId, string AppName);
}
