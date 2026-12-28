using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using Alcove.App.Startup;
using Alcove.Core.Games;

namespace Alcove.App.Pictures;

/// <summary>Finds covers for games whose store has none on this PC.</summary>
internal sealed class MissingCovers(AppServices services)
{
    /// <returns>True when a cover was found.</returns>
    public async Task<bool> FindAsync(CancellationToken cancellation)
    {
        var foundAny = false;
        var games = services.Library.Entries.Select(entry => entry.Game).Where(game => game.Artwork.Cover is null);
        foreach (var game in games)
        {
            if (cancellation.IsCancellationRequested || !services.Settings.LookUpGamesOnline)
            {
                break;
            }

            foundAny |= await DescribeAsync(game, cancellation) || await BorrowFromSteamAsync(game);
        }

        return foundAny;
    }

    private async Task<bool> DescribeAsync(Game game, CancellationToken cancellation)
    {
        try
        {
            if (await services.DescribeAsync(game, cancellation) is not { Artwork.Cover: not null } found)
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
        var appId = (await services.FindStorePageAsync(game))?.SteamAppId;
        var cover = ArtworkSources.CoverOnSteam(appId?.ToString(CultureInfo.InvariantCulture));
        if (cover is null || await services.PictureFiles.GetAsync(cover, mayDownload: true) is null)
        {
            return false;
        }

        services.Library.Update(
            game.Id, current => current with { Artwork = current.Artwork with { Cover = cover } });
        return true;
    }
}
