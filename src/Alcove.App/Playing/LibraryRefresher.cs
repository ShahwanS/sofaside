using System.IO;
using System.Security;
using System.Text.Json;
using Alcove.Core.Stores;
using Alcove.Infrastructure;

namespace Alcove.App.Playing;

/// <summary>What happened to one store during a refresh.</summary>
/// <param name="Store">The store.</param>
/// <param name="Scan">Its games, or null when it isn't on this PC or couldn't be read.</param>
/// <param name="Failed">True when it is here but couldn't be read.</param>
internal sealed record StoreResult(IGameStore Store, StoreScan? Scan, bool Failed);

/// <summary>
/// Reads all stores at the same time, away from the window's thread. One broken store never stops the rest.
/// </summary>
internal sealed class LibraryRefresher(IReadOnlyList<IGameStore> stores, LogFile log)
{
    public Task<StoreResult[]> ReadAllAsync(CancellationToken cancellation) =>
        Task.WhenAll(stores.Select(store => Task.Run(() => Read(store, cancellation), cancellation)));

    private StoreResult Read(IGameStore store, CancellationToken cancellation)
    {
        try
        {
            return new StoreResult(store, store.Scan(cancellation), Failed: false);
        }
        catch (Exception problem) when (problem is IOException or InvalidDataException or JsonException
            or UnauthorizedAccessException or SecurityException or InvalidOperationException or ArgumentException)
        {
            log.Write($"Couldn't read {store.DisplayName}", problem);
            return new StoreResult(store, null, Failed: true);
        }
    }
}
