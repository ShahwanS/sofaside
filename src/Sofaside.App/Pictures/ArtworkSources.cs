using System.Globalization;
using Sofaside.Core.Games;

namespace Sofaside.App.Pictures;

/// <summary>
/// Where to look for each kind of picture, best first: the user's own, then the store's. Steam's public artwork
/// fills the gaps, and a cover that Sofaside drew is better than none.
/// </summary>
internal static class ArtworkSources
{
    public static IReadOnlyList<string?> Cover(Game game) =>
        [game.OwnArtwork.Cover, game.Artwork.Cover, CoverOnSteam(SteamAppId(game, null)), game.Artwork.Drawn];

    public static string? CoverOnSteam(string? appId) => SteamPictures.Find(appId, SteamPictures.Cover);

    public static IReadOnlyList<string?> Wide(Game game, StorePage? page) =>
    [
        game.OwnArtwork.Background,
        SteamPictures.Find(SteamAppId(game, page), SteamPictures.Hero),
        game.Artwork.Background,
        page?.Background,
        page?.Screenshots.FirstOrDefault(),
        game.Artwork.Cover,
    ];

    public static IReadOnlyList<string?> Logo(Game game, StorePage? page) =>
        [game.Artwork.Logo, SteamPictures.Find(SteamAppId(game, page), SteamPictures.Logo)];

    private static string? SteamAppId(Game game, StorePage? page) =>
        page?.SteamAppId?.ToString(CultureInfo.InvariantCulture)
        ?? (game.Store == StoreId.Steam ? game.StoreGameId : null);
}
