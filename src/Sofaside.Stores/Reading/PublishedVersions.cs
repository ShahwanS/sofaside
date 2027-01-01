using System.Collections.Concurrent;
using Sofaside.Core.Stores;

namespace Sofaside.Stores.Reading;

/// <summary>Tells old versions of games from new ones. Knows nothing until someone asked their store.</summary>
public sealed class PublishedVersions
{
    private readonly ConcurrentDictionary<string, Func<string, bool>> _games = new(StringComparer.OrdinalIgnoreCase);

    public bool IsEmpty => _games.IsEmpty;

    /// <param name="game">The store's own identifier.</param>
    /// <param name="isOld">Whether a version is older than the one everyone gets now. False when in doubt.</param>
    public void Set(string game, Func<string, bool> isOld) => _games[game] = isOld;

    /// <summary>The games that need an update.</summary>
    /// <param name="readInstalled">Reads the version of every installed game. Not asked while nothing is known.</param>
    public IReadOnlyList<InstallProgress> FindOld(Func<IEnumerable<(string Game, string? Version)>> readInstalled) =>
        IsEmpty
            ? []
            : readInstalled()
                .Where(installed => IsOld(installed.Game, installed.Version))
                .Select(installed => new InstallProgress(
                    installed.Game, null, IsPaused: false, InstallKind.UpdateNeeded))
                .ToList();

    /// <returns>False also when nobody knows.</returns>
    public bool IsOld(string game, string? installed) =>
        installed is not null && _games.TryGetValue(game, out var isOld) && isOld(installed);
}
