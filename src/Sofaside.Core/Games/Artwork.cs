namespace Sofaside.Core.Games;

/// <summary>Where a game's pictures are: file paths or web addresses.</summary>
public sealed record Artwork(string? Cover = null, string? Background = null, string? Logo = null)
{
    public static readonly Artwork None = new();

    /// <summary>A cover that Sofaside drew itself, used until there is a real one.</summary>
    public string? Drawn { get; init; }

    /// <summary>Keeps every picture already known and takes the missing ones from <paramref name="other"/>.</summary>
    public Artwork FillFrom(Artwork other) =>
        new(Cover ?? other.Cover, Background ?? other.Background, Logo ?? other.Logo) { Drawn = Drawn ?? other.Drawn };
}
