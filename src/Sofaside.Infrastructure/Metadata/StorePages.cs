using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Text;

namespace Sofaside.Infrastructure.Metadata;

/// <summary>
/// Descriptions and screenshots from Steam's public store pages, kept on disk. Only a game's title or Steam number
/// is ever sent.
/// </summary>
public sealed class StorePages(string folder, HttpClient http, LogFile log)
{
    private const string Store = "https://store.steampowered.com/api";
    private static readonly TimeSpan FreshFor = TimeSpan.FromDays(90);
    private static readonly TimeSpan RetryUnknownAfter = TimeSpan.FromDays(14);

    /// <summary>The saved page however old it is, or null when there is none.</summary>
    public StorePage? FindSaved(Game game)
    {
        try
        {
            var path = PathFor(game);
            if (!File.Exists(path))
            {
                return null;
            }

            return Json.Read<StorePage>(File.ReadAllText(path));
        }
        catch (Exception problem) when (problem is JsonException or IOException)
        {
            log.Write($"Saved page for {game.Name} is unreadable", problem);
            return null;
        }
    }

    /// <summary>Looks the game up again next time, for example because its name was wrong.</summary>
    public void Forget(Game game)
    {
        try
        {
            File.Delete(PathFor(game));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            log.Write($"Couldn't forget the page of {game.Name}", problem);
        }
    }

    /// <summary>The saved page while it is fresh, otherwise a new one. An old page is better than none.</summary>
    public async Task<StorePage?> GetAsync(Game game, CancellationToken cancellation)
    {
        var saved = FindSaved(game);
        if (saved is not null && IsFresh(saved))
        {
            return saved;
        }

        try
        {
            var appId = await FindAppIdAsync(game, cancellation).ConfigureAwait(false);
            var page = appId is { } id
                ? await FetchAsync(id, cancellation).ConfigureAwait(false)
                : new StorePage();
            page = page with { FetchedAt = DateTimeOffset.Now };

            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(PathFor(game), JsonSerializer.Serialize(page, Json.Options), cancellation)
                .ConfigureAwait(false);
            return page;
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or IOException
            or KeyNotFoundException or InvalidOperationException
            || (problem is TaskCanceledException && !cancellation.IsCancellationRequested))
        {
            log.Write($"Couldn't look up {game.Name}", problem);
            return saved;
        }
    }

    /// <summary>How Steam writes a title, or null when it doesn't sell such a game.</summary>
    public async Task<string?> FindTitleAsync(string name, CancellationToken cancellation)
    {
        try
        {
            var found = await SearchAsync(name, cancellation).ConfigureAwait(false);
            return TitleMatcher.FindMatch(name, found, item => item.Name)?.Name;
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or KeyNotFoundException
            or InvalidOperationException
            || (problem is TaskCanceledException && !cancellation.IsCancellationRequested))
        {
            log.Write($"Couldn't look up the title {name}", problem);
            return null;
        }
    }

    private static bool IsFresh(StorePage page) => page.SteamAppId is null
        ? DateTimeOffset.Now - page.FetchedAt < RetryUnknownAfter
        : DateTimeOffset.Now - page.FetchedAt < FreshFor && page.Trailers is not null;

    private async Task<int?> FindAppIdAsync(Game game, CancellationToken cancellation)
    {
        if (game.Store == StoreId.Steam)
        {
            // Programs the user added to Steam by hand have longer numbers and no store page.
            return int.TryParse(game.StoreGameId, CultureInfo.InvariantCulture, out var id) ? id : null;
        }

        var found = await SearchAsync(game.Name, cancellation).ConfigureAwait(false);
        return TitleMatcher.FindMatch(game.Name, found, item => item.Name)?.Id;
    }

    private async Task<List<SearchResult>> SearchAsync(string name, CancellationToken cancellation)
    {
        var term = Uri.EscapeDataString(TitleMatcher.WithoutEdition(name));
        using var result = await ReadAsync($"{Store}/storesearch/?l=english&cc=US&term={term}", cancellation)
            .ConfigureAwait(false);
        return result.RootElement.GetProperty("items").EnumerateArray()
            .Select(item => new SearchResult(item.GetProperty("id").GetInt32(), item.Text("name") ?? ""))
            .ToList();
    }

    private async Task<StorePage> FetchAsync(int appId, CancellationToken cancellation)
    {
        using var result = await ReadAsync($"{Store}/appdetails?l=english&appids={appId}", cancellation)
            .ConfigureAwait(false);
        var answer = result.RootElement.GetProperty(appId.ToString(CultureInfo.InvariantCulture));
        return answer.GetProperty("success").GetBoolean()
            ? StorePageParser.Parse(answer.GetProperty("data")) with { SteamAppId = appId }
            : new StorePage { SteamAppId = appId, Trailers = [] };
    }

    private async Task<JsonDocument> ReadAsync(string address, CancellationToken cancellation) =>
        JsonDocument.Parse(await http.GetStringAsync(address, cancellation).ConfigureAwait(false));

    private string PathFor(Game game) => Path.Combine(folder, $"{game.Id}.json");

    private sealed record SearchResult(int Id, string Name);
}
