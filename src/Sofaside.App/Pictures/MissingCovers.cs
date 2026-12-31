using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using Sofaside.App.Playing;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Stores.Gog;

namespace Sofaside.App.Pictures;

/// <summary>
/// Gives every game a cover. For one that has none, it asks the game's own store, then Steam, GOG and Microsoft by
/// name. When nobody knows the game, Sofaside draws a cover itself and asks again another time.
/// </summary>
internal sealed class MissingCovers(AppServices services)
{
    /// <returns>True when a cover was found.</returns>
    public async Task<bool> FindAsync(CancellationToken cancellation)
    {
        var foundAny = false;
        var games = services.Library.Entries.Select(entry => entry.Game).Where(game => game.Artwork.Cover is null);
        foreach (var game in games)
        {
            if (cancellation.IsCancellationRequested)
            {
                break;
            }

            foundAny |= (services.Settings.LookUpGamesOnline && await LookUpAsync(game, cancellation)) || Draw(game);
        }

        return foundAny;
    }

    private async Task<bool> LookUpAsync(Game game, CancellationToken cancellation) =>
        await TryAsync(game, () => services.Facts.DescribeAsync(game, cancellation))
        || await BorrowFromSteamAsync(game)
        || await TryAsync(game, () => services.GogCatalog.FindByNameAsync(game.Name, cancellation))
        || await TryAsync(game, () => services.Facts.Microsoft.FindByNameAsync(game.Name, cancellation));

    private async Task<bool> TryAsync(Game game, Func<Task<GameDescription?>> ask)
    {
        try
        {
            if (await ask() is not { Artwork.Cover: not null } found)
            {
                return false;
            }

            // Its logo is left out: for these games that is the cover once more.
            services.Library.Update(game.Id, current => current with
            {
                Artwork = current.Artwork.FillFrom(found.Artwork with { Logo = null }),
                Details = current.Details.FillFrom(found.Details),
            });
            return true;
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or OperationCanceledException)
        {
            services.Log.Write($"Couldn't look up {game.Name}", problem);
            return false;
        }
    }

    /// <summary>Works when Steam sells the game too.</summary>
    private async Task<bool> BorrowFromSteamAsync(Game game)
    {
        var appId = (await services.Facts.FindPageAsync(game))?.SteamAppId;
        var cover = ArtworkSources.CoverOnSteam(appId?.ToString(CultureInfo.InvariantCulture));
        if (cover is null || await services.PictureFiles.GetAsync(cover, mayDownload: true) is null)
        {
            return false;
        }

        services.Library.Update(
            game.Id, current => current with { Artwork = current.Artwork with { Cover = cover } });
        return true;
    }

    /// <returns>True when there is a new one.</returns>
    private bool Draw(Game game)
    {
        if (game.Artwork.Drawn is not null)
        {
            return false;
        }

        try
        {
            var drawn = services.PictureFiles.Keep(DrawnCover.Draw(game.Name, GamePrograms.Find(game)));
            services.Library.Update(
                game.Id, current => current with { Artwork = current.Artwork with { Drawn = drawn } });
            return true;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            services.Log.Write($"Couldn't draw a cover for {game.Name}", problem);
            return false;
        }
    }
}
