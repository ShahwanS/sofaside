using Sofaside.Core.Games;
using Sofaside.Core.Ordering;

namespace Sofaside.Core;

public enum WhenGameStarts
{
    Stay,
    Minimise,
    Close,
}

/// <summary>Everything the user can choose. The defaults are the app's opinion of what's sensible.</summary>
public sealed record Settings
{
    /// <summary>Until the user has chosen, nothing is looked up online and nothing starts with Windows.</summary>
    public static readonly Settings ForFirstStart = new()
    {
        NeedsWelcome = true,
        CountHoursInBackground = false,
        LookUpGamesOnline = false,
    };

    /// <summary>True until the user went through the welcome page.</summary>
    public bool NeedsWelcome { get; init; }

    /// <summary>The version whose news the user has seen.</summary>
    public string? SeenVersion { get; init; }

    public bool CountHoursInBackground { get; init; } = true;
    public WhenGameStarts WhenGameStarts { get; init; } = WhenGameStarts.Stay;
    public bool LookUpGamesOnline { get; init; } = true;
    public bool UseController { get; init; } = true;
    public double CoverWidth { get; init; } = 158;
    public LibrarySort Sort { get; init; } = LibrarySort.MyOrder;
    public bool InstalledOnly { get; init; }

    /// <summary>A list with the chosen game beside it, instead of covers.</summary>
    public bool LibraryAsList { get; init; }

    /// <summary>Stores that are folded away in that list.</summary>
    public IReadOnlyList<StoreId> FoldedStores { get; init; } = [];

    /// <summary>Where Sofaside installs games itself. Null until the user chose it or installed one.</summary>
    public string? InstallFolder { get; init; }

    public WindowPlacement? Window { get; init; }

    /// <summary>Where to look for games that don't come from a store.</summary>
    public IReadOnlyList<string> GameFolders { get; init; } = [];

    /// <summary>Folders in there that the user doesn't want to add.</summary>
    public IReadOnlyList<string> IgnoredFolders { get; init; } = [];
}

public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximised);
