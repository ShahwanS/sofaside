using System.IO;
using System.Security;
using System.Text.Json;
using System.Xml;
using Microsoft.Data.Sqlite;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;

namespace Sofaside.App.Playing;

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
    /// <param name="cancellation">Stops reading.</param>
    /// <param name="progress">Told how many stores are done, of how many.</param>
    public async Task<IReadOnlyList<StoreResult>> ReadAllAsync(
        CancellationToken cancellation, IProgress<(int Done, int All)>? progress = null)
    {
        var done = 0;
        return WithoutRepeats(await Task.WhenAll(stores.Select(store => Task.Run(
            () =>
            {
                var result = Read(store, cancellation);
                progress?.Report((Interlocked.Increment(ref done), stores.Count));
                return result;
            },
            cancellation))));
    }

    /// <summary>
    /// A game bought on Steam or Epic can also show up in its publisher's launcher. Only the first store keeps it.
    /// </summary>
    internal static IReadOnlyList<StoreResult> WithoutRepeats(IEnumerable<StoreResult> results)
    {
        var folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return results.Select(result => result.Scan is { } scan
                ? result with { Scan = scan with { Games = scan.Games.Where(IsNew).ToList() } }
                : result)
            .ToList();

        bool IsNew(FoundGame game) =>
            !game.IsInstalled
            || game.InstallFolder is not { } folder
            || folders.Add(Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder)));
    }

    private StoreResult Read(IGameStore store, CancellationToken cancellation)
    {
        try
        {
            return new StoreResult(store, store.Scan(cancellation), Failed: false);
        }
        catch (Exception problem) when (problem is IOException or InvalidDataException or JsonException
            or XmlException or SqliteException or UnauthorizedAccessException or SecurityException
            or InvalidOperationException or ArgumentException)
        {
            log.Write($"Couldn't read {store.DisplayName}", problem);
            return new StoreResult(store, null, Failed: true);
        }
    }
}
