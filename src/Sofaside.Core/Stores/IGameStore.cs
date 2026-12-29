using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

/// <summary>
/// One place games come from. Implementations read what is on this PC and never change it.
/// </summary>
public interface IGameStore
{
    StoreId Id { get; }

    string DisplayName { get; }

    /// <summary>
    /// Reads the store. Throws when its data can't be read; the caller keeps the last known games in that case.
    /// Returns null when the store isn't on this PC.
    /// </summary>
    StoreScan? Scan(CancellationToken cancellation);

    /// <summary>What to open to play the game, or null when this store can't start it.</summary>
    LaunchTarget? GetLaunchTarget(Game game);

    /// <summary>What to open to install the game, or null when it has to be done by hand.</summary>
    LaunchTarget? GetInstallTarget(Game game);
}
