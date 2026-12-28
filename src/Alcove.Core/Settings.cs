using Alcove.Core.Ordering;

namespace Alcove.Core;

public enum WhenGameStarts
{
    Stay,
    Minimise,
    Close,
}

/// <summary>Everything the user can choose. The defaults are the app's opinion of what's sensible.</summary>
public sealed record Settings
{
    public bool CountHoursInBackground { get; init; } = true;
    public WhenGameStarts WhenGameStarts { get; init; } = WhenGameStarts.Stay;
    public bool StartSteamEarly { get; init; } = true;
    public bool LookUpGamesOnline { get; init; } = true;
    public bool UseController { get; init; } = true;
    public double CoverWidth { get; init; } = 158;
    public LibrarySort Sort { get; init; } = LibrarySort.MyOrder;
    public bool InstalledOnly { get; init; }
    public WindowPlacement? Window { get; init; }
    public bool PlayniteImported { get; init; }
}

public sealed record WindowPlacement(double Left, double Top, double Width, double Height, bool IsMaximised);
