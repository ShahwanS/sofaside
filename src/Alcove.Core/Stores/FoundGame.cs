using Alcove.Core.Games;

namespace Alcove.Core.Stores;

/// <summary>A game as one store describes it, before it is matched with the library.</summary>
public sealed record FoundGame
{
    /// <summary>Set only when importing from another app whose identifiers are worth keeping.</summary>
    public Guid? Id { get; init; }

    public required string StoreGameId { get; init; }
    public required string Name { get; init; }
    public bool IsInstalled { get; init; }
    public string? InstallFolder { get; init; }
    public LaunchTarget? Launch { get; init; }
    public GameDetails Details { get; init; } = GameDetails.Empty;
    public Artwork Artwork { get; init; } = Artwork.None;

    /// <summary>Null when the store doesn't say.</summary>
    public TimeSpan? Played { get; init; }

    public DateTimeOffset? LastPlayed { get; init; }
    public bool IsFavourite { get; init; }
    public bool IsHidden { get; init; }
}
