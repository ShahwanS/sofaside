using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

/// <summary>A game that a store is installing right now.</summary>
/// <param name="StoreGameId">The store's own identifier.</param>
/// <param name="Fraction">From 0 to 1, or null while the store is still working out how much there is to do.</param>
/// <param name="IsPaused">True when the store stopped for now.</param>
public sealed record InstallProgress(string StoreGameId, double? Fraction, bool IsPaused);

/// <summary>A store that tells how far its installs are. Not all of them do.</summary>
public interface IReportsInstalls
{
    StoreId Id { get; }

    IReadOnlyList<InstallProgress> FindInstalls();
}
