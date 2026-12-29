namespace Sofaside.Core.Games;

/// <summary>A game together with how much it has been played: what the screens work with.</summary>
public sealed record LibraryEntry(Game Game, TimeSpan Played, DateTimeOffset? LastPlayed)
{
    /// <summary>Anything shorter is a launch that failed or was cancelled.</summary>
    public static readonly TimeSpan StartedThreshold = TimeSpan.FromMinutes(1);

    public bool IsStarted => Played >= StartedThreshold;

    /// <summary>Some stores remember when a game was opened but not for how long.</summary>
    public bool IsUntouched => !IsStarted && LastPlayed is null;

    /// <summary>
    /// Only these stores say it when a game was never played. For the others, no hours just means nobody counted.
    /// </summary>
    public bool IsNeverPlayed => IsUntouched && (Game.Store == StoreId.Steam || Game.Store == StoreId.Itch);
}
