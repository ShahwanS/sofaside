using Alcove.Core.Discovery;
using Alcove.Core.Games;
using Alcove.Core.Text;

namespace Alcove.App.Home;

internal sealed class HomeRowViewModel(HomeRow row, INavigator navigator)
{
    public string Title => row.Kind switch
    {
        HomeRowKind.MostPlayed => "Most played",
        HomeRowKind.JumpBackIn => "Jump back in",
        HomeRowKind.Favourites => "Favourites",
        HomeRowKind.NeverStarted => "Installed, never started",
        HomeRowKind.BecauseYouLike => $"Because you like {row.Subject}",
        HomeRowKind.HighlyRated => "Highly rated, still waiting for you",
        _ => "Been a while",
    };

    public IReadOnlyList<GameCardViewModel> Games { get; } =
        row.Entries.Select(entry => new GameCardViewModel(entry, NoteFor(row.Kind, entry), navigator)).ToList();

    public bool ShowsTheSameAs(HomeRowViewModel other) =>
        Title == other.Title && Games.Select(Describe).SequenceEqual(other.Games.Select(Describe));

    private static (Guid Id, string Note, (string, Artwork, Artwork) Look) Describe(GameCardViewModel card) =>
        (card.Game.Id, card.Note, card.Game.Look);

    private static string NoteFor(HomeRowKind kind, LibraryEntry entry) => kind switch
    {
        HomeRowKind.JumpBackIn or HomeRowKind.BeenAWhile => Wording.Ago(entry.LastPlayed, DateTimeOffset.Now),
        HomeRowKind.NeverStarted => string.Join(", ", entry.Game.Details.Genres.Take(2)),
        HomeRowKind.HighlyRated => $"{entry.Game.Details.BestScore} / 100",
        _ => Wording.PlayTime(entry.Played),
    };
}
