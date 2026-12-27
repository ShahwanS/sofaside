using Alcove.Core.Games;
using Alcove.Core.Stores;

namespace Alcove.Stores.PlayniteImport;

/// <summary>What was brought over: games with their hours, and the order they were arranged in.</summary>
public sealed record PlayniteLibrary(
    IReadOnlyList<StoreScan> Scans,
    IReadOnlyList<StoreId> StoreOrder,
    IReadOnlyDictionary<StoreId, IReadOnlyList<Guid>> GameOrder);
