using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

public enum InstallKind
{
    Install,

    /// <summary>The game is here, and the store is changing its files right now.</summary>
    Update,

    /// <summary>There is a newer version, but nobody is getting it yet.</summary>
    UpdateNeeded,
}

/// <summary>What a store is doing with a game's files, or knows it has to do.</summary>
/// <param name="StoreGameId">The store's own identifier.</param>
/// <param name="Fraction">From 0 to 1, or null while the store is still working out how much there is to do.</param>
/// <param name="IsPaused">True when the store stopped for now.</param>
/// <param name="Kind">Whether the game is new here or already installed.</param>
public sealed record InstallProgress(
    string StoreGameId, double? Fraction, bool IsPaused, InstallKind Kind = InstallKind.Install);

/// <summary>A store that tells how far its installs and updates are. Not all of them do.</summary>
public interface IReportsInstalls
{
    StoreId Id { get; }

    /// <summary>
    /// Whether a game that was started during its update opens by itself afterwards. If not, it has to be started
    /// again.
    /// </summary>
    bool OpensGameAfterUpdate => true;

    /// <summary>Whether starting a game gets its update first. If not, the old version opens.</summary>
    bool UpdatesBeforeStarting => true;

    IReadOnlyList<InstallProgress> FindInstalls();
}
