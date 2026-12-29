using Sofaside.Core.Games;

namespace Sofaside.Core.Stores;

/// <summary>A game that a store gives away for a while. Whoever claims it in time keeps it.</summary>
/// <param name="Store">Where to claim it.</param>
/// <param name="Name">The game's name.</param>
/// <param name="Cover">Address of its cover, if it has one.</param>
/// <param name="Page">What to open to claim it.</param>
/// <param name="From">When it starts, or null when it already did.</param>
/// <param name="Until">When it ends, or null when the store doesn't say.</param>
public sealed record Giveaway(
    StoreId Store,
    string Name,
    string? Cover,
    LaunchTarget Page,
    DateTimeOffset? From = null,
    DateTimeOffset? Until = null)
{
    /// <summary>The shop's name, when it isn't one that Sofaside reads itself.</summary>
    public string? Shop { get; init; }

    public bool HasStarted(DateTimeOffset now) => From is null || From <= now;

    public bool IsOver(DateTimeOffset now) => Until <= now;
}

/// <summary>A place that knows about games given away. Needs no account to look, only to claim.</summary>
public interface IGiveaways
{
    StoreId Store { get; }

    string DisplayName { get; }

    /// <summary>What stands above its games.</summary>
    string GroupTitle => DisplayName;

    /// <summary>What is free to keep now or soon. Leaves out games that are always free.</summary>
    /// <param name="country">Two letters. Giveaways differ per country.</param>
    /// <param name="cancellation">Stops the request.</param>
    Task<IReadOnlyList<Giveaway>> FindAsync(string country, CancellationToken cancellation);
}
