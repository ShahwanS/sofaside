using Alcove.Core.Games;

namespace Alcove.Core.Stores;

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
}
