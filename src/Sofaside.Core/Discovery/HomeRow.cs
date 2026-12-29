using Sofaside.Core.Games;

namespace Sofaside.Core.Discovery;

public enum HomeRowKind
{
    MostPlayed,
    JumpBackIn,
    Favourites,
    ReadyToPlay,
    BecauseYouLike,
    HighlyRated,
    BeenAWhile,
}

/// <summary>One strip of covers on Home.</summary>
/// <param name="Kind">Why these games are here.</param>
/// <param name="Subject">The genre, for rows about one.</param>
/// <param name="Entries">The games, best first.</param>
public sealed record HomeRow(HomeRowKind Kind, string? Subject, IReadOnlyList<LibraryEntry> Entries);
