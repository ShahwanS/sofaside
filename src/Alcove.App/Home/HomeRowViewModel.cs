using Alcove.Core.Discovery;
using Alcove.Core.Games;
using Alcove.Core.Text;

namespace Alcove.App.Home;

/// <summary>A titled strip of covers.</summary>
internal sealed record HomeRowViewModel(string Title, IReadOnlyList<CardViewModel> Games)
{
    public static HomeRowViewModel From(HomeRow row, INavigator navigator) => new(
        TitleOf(row),
        row.Entries.Select(entry => new GameCardViewModel(entry, NoteFor(row.Kind, entry), navigator)).ToList());

    public bool ShowsTheSameAs(HomeRowViewModel other) =>
        Title == other.Title && Games.Select(card => card.Look).SequenceEqual(other.Games.Select(card => card.Look));

    private static string TitleOf(HomeRow row) => row.Kind switch
    {
        HomeRowKind.MostPlayed => "Most played",
        HomeRowKind.JumpBackIn => "Jump back in",
        HomeRowKind.Favourites => "Favourites",
        HomeRowKind.NeverStarted => "Installed, never started",
        HomeRowKind.BecauseYouLike => $"Because you like {row.Subject}",
        HomeRowKind.HighlyRated => "Highly rated, still waiting for you",
        _ => "Been a while",
    };

    private static string NoteFor(HomeRowKind kind, LibraryEntry entry) => kind switch
    {
        HomeRowKind.JumpBackIn or HomeRowKind.BeenAWhile => Wording.Ago(entry.LastPlayed, DateTimeOffset.Now),
        HomeRowKind.NeverStarted => string.Join(", ", entry.Game.Facts.Genres.Take(2)),
        HomeRowKind.HighlyRated => $"{entry.Game.Facts.BestScore} / 100",
        _ => Wording.PlayTime(entry.Played),
    };
}
