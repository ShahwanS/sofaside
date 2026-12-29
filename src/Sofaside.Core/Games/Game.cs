using System.Text.RegularExpressions;

namespace Sofaside.Core.Games;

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

    /// <summary>What the store says. Screens show <see cref="Facts"/>.</summary>
    public GameDetails Details { get; init; } = GameDetails.Empty;

    /// <summary>Only the details the user changed.</summary>
    public GameDetails OwnDetails { get; init; } = GameDetails.Empty;

    public Artwork Artwork { get; init; } = Artwork.None;

    /// <summary>Pictures the user chose. They win over everything a store offers.</summary>
    public Artwork OwnArtwork { get; init; } = Artwork.None;

    /// <summary>Command line options the user wants to add when the game starts.</summary>
    public string? ExtraOptions { get; init; }

    /// <summary>Names of the user's own groups. A collection exists for as long as a game is in it.</summary>
    public IReadOnlyList<string> Collections { get; init; } = [];

    public DateTimeOffset? LastPlayedInStore { get; init; }
    public bool IsFavourite { get; init; }
    public bool IsHidden { get; init; }

    /// <summary>The user's details where they gave some, otherwise the store's.</summary>
    public GameDetails Facts => OwnDetails.FillFrom(Details);

    /// <summary>What a game looks like on a page. A page only has to redraw it when this changes.</summary>
    public (string Name, Artwork FromStore, Artwork Own) Look => (Name, Artwork, OwnArtwork);

    /// <summary>Wallpaper apps, mod kits and similar things that stores list next to games.</summary>
    public bool IsSoftware => Facts.Genres.Any(SoftwareGenres.Contains) || ModKitName().IsMatch(Name);

    [GeneratedRegex(@"\b(REDkit|ModKit|SDK|Wallpaper Engine|Redistributables)\b")]
    private static partial Regex ModKitName();

    /// <summary>A cover that Sofaside drew has the old name on it, so it goes.</summary>
    public Game WithName(string name) => name == Name
        ? this
        : this with { Name = name, Artwork = Artwork with { Drawn = null } };
}
