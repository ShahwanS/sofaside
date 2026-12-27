namespace Shelf.Core.Hours;

/// <summary>
/// Combines hours reported by a store with hours Shelf counted, without counting the same time twice.
/// </summary>
/// <param name="Baseline">Total agreed the last time the store reported something new.</param>
/// <param name="CountedAtBaseline">How much Shelf had counted by then; only time after that is added.</param>
/// <param name="ReportedByStore">The store's figure at that moment, to notice when it changes.</param>
public sealed record HoursLedger(TimeSpan Baseline, TimeSpan CountedAtBaseline, TimeSpan ReportedByStore)
{
    public static readonly HoursLedger Empty = new(TimeSpan.Zero, TimeSpan.Zero, TimeSpan.Zero);

    public TimeSpan Total(TimeSpan countedByShelf) =>
        Baseline + Max(countedByShelf - CountedAtBaseline, TimeSpan.Zero);

    /// <summary>
    /// Takes in a new store figure. The store may include sessions Shelf also counted, so the larger total wins
    /// and the two are never added together.
    /// </summary>
    public HoursLedger Report(TimeSpan storeTotal, TimeSpan countedByShelf) =>
        storeTotal == ReportedByStore
            ? this
            : new HoursLedger(Max(storeTotal, Total(countedByShelf)), countedByShelf, storeTotal);

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}
