using System.Text.RegularExpressions;

namespace Shelf.Core.Games;

/// <summary>One game in the library. Immutable: a change produces a new value.</summary>
public sealed partial record Game
{
    private static readonly HashSet<string> SoftwareGenres = new(StringComparer.OrdinalIgnoreCase)
    {
        "Utilities", "Animation & Modeling", "Design & Illustration", "Video Production",
        "Audio Production", "Software Training", "Photo Editing",
    };

    public required Guid Id { get; init; }
    public required StoreId Store { get; init; }

    /// <summary>The store's own identifier. Unique within that store.</summary>
    public required string StoreGameId { get; init; }

    public required string Name { get; init; }
    public bool IsInstalled { get; init; }
    public string? InstallFolder { get; init; }

    /// <summary>Set when the game starts from a specific program instead of its store.</summary>
    public LaunchTarget? Launch { get; init; }

    public GameDetails Details { get; init; } = GameDetails.Empty;
    public Artwork Artwork { get; init; } = Artwork.None;
    public DateTimeOffset? LastPlayedInStore { get; init; }
    public bool IsFavourite { get; init; }
    public bool IsHidden { get; init; }

    /// <summary>Wallpaper apps, mod kits and similar things that stores list next to games.</summary>
    public bool IsSoftware => Details.Genres.Any(SoftwareGenres.Contains) || ModKitName().IsMatch(Name);

    [GeneratedRegex(@"\b(REDkit|ModKit|SDK|Wallpaper Engine|Redistributables)\b")]
    private static partial Regex ModKitName();
}
