using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

/// <summary>Everything one store reported in one look.</summary>
/// <param name="Store">The store that was read.</param>
/// <param name="Games">The games it can describe.</param>
/// <param name="ListsAllInstalled">
/// True when a game missing from the list is definitely not installed. False for one-off imports.
/// </param>
public sealed record StoreScan(StoreId Store, IReadOnlyList<FoundGame> Games, bool ListsAllInstalled = true)
{
    /// <summary>
    /// Play time by the store's own game id. May cover games missing from <see cref="Games"/>, because a store can
    /// remember hours for a game it no longer describes. Used only for games already in the library.
    /// </summary>
    public IReadOnlyDictionary<string, PlayRecord> PlayRecords { get; init; } =
        new Dictionary<string, PlayRecord>();

    /// <summary>
    /// Adds what the user's account says. This PC knows best what is installed, the account knows what is owned.
    /// </summary>
    public StoreScan WithOwned(IReadOnlyList<FoundGame> owned)
    {
        var games = Games.ToDictionary(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase);
        foreach (var game in owned)
        {
            games[game.StoreGameId] = games.TryGetValue(game.StoreGameId, out var here)
                ? here with
                {
                    Details = here.Details.FillFrom(game.Details),
                    Artwork = here.Artwork.FillFrom(game.Artwork),
                    Played = here.Played ?? game.Played,
                    LastPlayed = here.LastPlayed ?? game.LastPlayed,
                }
                : game;
        }

        return this with { Games = games.Values.ToList() };
    }
}
