namespace Alcove.Core.Games;

/// <summary>What Steam's public store page says about a game, whichever store the user owns it in.</summary>
public sealed record StorePage
{
    /// <summary>Null when Steam doesn't sell the game.</summary>
    public int? SteamAppId { get; init; }

    public DateTimeOffset FetchedAt { get; init; }
    public string? Summary { get; init; }
    public string? Background { get; init; }
    public IReadOnlyList<string> Screenshots { get; init; } = [];
    public GameDetails Details { get; init; } = GameDetails.Empty;
}
