namespace Sofaside.Core.Ordering;

/// <summary>Rules for an order the user arranges by dragging.</summary>
public static class ManualOrder
{
    /// <summary>
    /// Applies a new order of the visible items. Items hidden by a filter keep the places they had.
    /// </summary>
    public static IReadOnlyList<T> Merge<T>(IReadOnlyList<T> everything, IReadOnlyList<T> visible)
        where T : notnull
    {
        var known = everything.ToHashSet();
        var moved = new Queue<T>(visible.Where(known.Contains).Distinct());
        var movedSet = moved.ToHashSet();
        return everything.Select(item => movedSet.Contains(item) ? moved.Dequeue() : item).ToList();
    }

    /// <summary>Sorts by the saved order. Items it doesn't mention go last, by <paramref name="fallback"/>.</summary>
    public static IReadOnlyList<T> Sort<T, TKey>(
        IEnumerable<T> items,
        Func<T, TKey> key,
        IReadOnlyList<TKey> savedOrder,
        Func<IEnumerable<T>, IOrderedEnumerable<T>> fallback)
        where TKey : notnull
    {
        var rank = new Dictionary<TKey, int>();
        foreach (var saved in savedOrder)
        {
            rank.TryAdd(saved, rank.Count);
        }

        return fallback(items).ToList().OrderBy(item => rank.GetValueOrDefault(key(item), int.MaxValue)).ToList();
    }
}
