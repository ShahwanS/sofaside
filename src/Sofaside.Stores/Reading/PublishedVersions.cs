using System.Collections.Concurrent;

namespace Sofaside.Stores.Reading;

/// <summary>Tells old versions of games from new ones. Knows nothing until someone asked their store.</summary>
public sealed class PublishedVersions
{
    private readonly ConcurrentDictionary<string, Func<string, bool>> _games = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmpty => _games.IsEmpty;

    /// <param name="game">The store's own identifier.</param>
    /// <param name="isOld">Whether a version is older than the one everyone gets now. False when in doubt.</param>
    public void Set(string game, Func<string, bool> isOld) => _games[game] = isOld;

    /// <returns>False also when nobody knows.</returns>
    public bool IsOld(string game, string? installed) =>
        installed is not null && _games.TryGetValue(game, out var isOld) && isOld(installed);
}
