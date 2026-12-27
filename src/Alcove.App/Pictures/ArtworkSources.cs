using System.Globalization;
using Alcove.Core.Games;

namespace Alcove.App.Pictures;

/// <summary>
/// Where to look for each kind of picture, best first: the user's own, then the store's. Steam's public artwork
/// fills the gaps.
/// </summary>
internal static class ArtworkSources
{
    public static IReadOnlyList<string?> Cover(Game game) =>
        [game.OwnArtwork.Cover, game.Artwork.Cover, CoverOnSteam(SteamAppId(game, null))];

    public static string? CoverOnSteam(string? appId) => OnSteam(appId, "library_600x900_2x.jpg");

    public static IReadOnlyList<string?> Wide(Game game, StorePage? page) =>
    [
        game.OwnArtwork.Background,
        OnSteam(SteamAppId(game, page), "library_hero.jpg"),
        game.Artwork.Background,
        page?.Background,
        page?.Screenshots.FirstOrDefault(),
        game.Artwork.Cover,
    ];

    public static IReadOnlyList<string?> Logo(Game game, StorePage? page) =>
        [game.Artwork.Logo, OnSteam(SteamAppId(game, page), "logo.png")];

    private static string? SteamAppId(Game game, StorePage? page) =>
        page?.SteamAppId?.ToString(CultureInfo.InvariantCulture)
        ?? (game.Store == StoreId.Steam ? game.StoreGameId : null);

    private static string? OnSteam(string? appId, string file) =>
        appId is null ? null : $"https://cdn.cloudflare.steamstatic.com/steam/apps/{appId}/{file}";
}
