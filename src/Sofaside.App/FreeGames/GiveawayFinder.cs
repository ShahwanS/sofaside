using System.Net.Http;
using System.Text.Json;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;

namespace Sofaside.App.FreeGames;

/// <summary>What one store gives away.</summary>
/// <param name="Store">The store.</param>
/// <param name="Games">Its giveaways, or null when it couldn't be reached.</param>
internal sealed record StoreGiveaways(IGiveaways Store, IReadOnlyList<Giveaway>? Games);

/// <summary>
/// Asks the stores what they give away, but only when someone wants to see it and at most once an hour.
/// Not thread safe: use it from the window's thread.
/// </summary>
internal sealed class GiveawayFinder(IReadOnlyList<IGiveaways> stores, LogFile log)
{
    private static readonly TimeSpan FreshFor = TimeSpan.FromHours(1);

    private Task<StoreGiveaways[]>? _last;
    private DateTimeOffset _asked;

    public Task<StoreGiveaways[]> FindAsync(string country)
    {
        var isUsable = _last is { IsCompleted: false }
            || (_last is { IsCompletedSuccessfully: true, Result: var known }
                && DateTimeOffset.Now - _asked < FreshFor
                && known.All(store => store.Games is not null));
        if (!isUsable)
        {
            _asked = DateTimeOffset.Now;
            _last = Task.WhenAll(stores.Select(store => AskAsync(store, country)));
        }

        return _last!;
    }

    private async Task<StoreGiveaways> AskAsync(IGiveaways store, string country)
    {
        try
        {
            return new StoreGiveaways(store, await store.FindAsync(country, CancellationToken.None));
        }
        catch (Exception problem) when (problem is HttpRequestException or JsonException or KeyNotFoundException
            or InvalidOperationException or OperationCanceledException or System.IO.IOException)
        {
            log.Write($"Couldn't read the free games from {store.DisplayName}", problem);
            return new StoreGiveaways(store, null);
        }
    }
}
