namespace Sofaside.Core.Games;

/// <summary>Descriptive facts about a game. None of them are needed to list or start it.</summary>
public sealed record GameDetails
{
    public static readonly GameDetails Empty = new();

    public string? Description { get; init; }
    public DateOnly? Released { get; init; }
    public IReadOnlyList<string> Genres { get; init; } = [];
    public IReadOnlyList<string> Developers { get; init; } = [];
    public IReadOnlyList<string> Publishers { get; init; } = [];
    public IReadOnlyList<string> Series { get; init; } = [];
    public int? CriticScore { get; init; }
    public int? CommunityScore { get; init; }

    public int? BestScore => CriticScore ?? CommunityScore;

    /// <summary>Keeps every fact already known and takes the missing ones from <paramref name="other"/>.</summary>
    public GameDetails FillFrom(GameDetails other) => this with
    {
        Description = string.IsNullOrWhiteSpace(Description) ? other.Description : Description,
        Released = Released ?? other.Released,
        Genres = FirstNonEmpty(Genres, other.Genres),
        Developers = FirstNonEmpty(Developers, other.Developers),
        Publishers = FirstNonEmpty(Publishers, other.Publishers),
        Series = FirstNonEmpty(Series, other.Series),
        CriticScore = CriticScore ?? other.CriticScore,
        CommunityScore = CommunityScore ?? other.CommunityScore,
    };

    private static IReadOnlyList<string> FirstNonEmpty(IReadOnlyList<string> known, IReadOnlyList<string> other) =>
        known.Count > 0 ? known : other;
}
