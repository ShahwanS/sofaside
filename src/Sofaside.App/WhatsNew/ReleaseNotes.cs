namespace Sofaside.App.WhatsNew;

/// <summary>One thing that changed.</summary>
/// <param name="Icon">A character of Windows' icon font.</param>
/// <param name="Title">What it is.</param>
/// <param name="Text">What someone can do with it.</param>
internal sealed record ReleaseNote(string Icon, string Title, string Text);

/// <summary>What a version brought.</summary>
/// <param name="Version">The first version that has it.</param>
/// <param name="Title">The heading above the notes.</param>
/// <param name="Notes">The most interesting first.</param>
internal sealed record Release(Version Version, string Title, IReadOnlyList<ReleaseNote> Notes);

/// <summary>
/// What Sofaside tells after an update. Add a release here when there is something people will notice; after one
/// without news Sofaside just opens.
/// </summary>
internal static class ReleaseNotes
{
    /// <summary>The newest first.</summary>
    public static IReadOnlyList<Release> All { get; } =
    [
        new(new Version(0, 4, 0), "What's new in Sofaside",
        [
            new("\uE7FC", "PlayStation controllers too",
                "Xbox, PlayStation, Switch and most others, by cable or Bluetooth, with their own buttons on screen."),
            new("\uE768", "See what you're playing",
                "With the time so far, and a button to end the game."),
            new("\uE896", "Games that need an update",
                "Sofaside says so before you play. Riot's games open by themselves once theirs is done."),
            new("\uE721", "Search from the sofa",
                "Find and sort your games in couch mode with only a controller."),
            new("\uE735", "More about every game",
                "Other games by the same developer, and scores from more critics."),
            new("\uE895", "Updates are your choice",
                "Sofaside now asks first. For updates by themselves, switch them on in Settings."),
        ]),
        new(new Version(0, 3, 0), "What Sofaside can do",
        [
            new("\uE8FD", "All your games together",
                "Steam, Epic, GOG, Xbox and eight more stores, and games without one. As covers or as a list."),
            new("\uE823", "Hours for every game",
                "Counted for all of them, also while Sofaside is closed if you like."),
            new("\uE714", "A page for every game",
                "Trailers, screenshots, what it's about, and how long you've played."),
            new("\uE719", "What's free right now",
                "The games that Epic, GOG, Steam and smaller shops are giving away."),
            new("\uE7F4", "Couch mode",
                "Large covers for the TV, made for a controller."),
            new("\uE77B", "Games you haven't installed",
                "Sign in to Steam, Epic or GOG in Settings, and they show up too."),
            new("\uE895", "Updates by themselves",
                "New versions are fetched while you play and installed when you close Sofaside."),
        ]),
    ];

    /// <summary>Whether the version that runs now brought something the user hasn't been told.</summary>
    /// <param name="last">The version that ran before, or null when nobody noted it.</param>
    /// <param name="current">The version that runs now.</param>
    public static bool HasNewsSince(string? last, Version current)
    {
        var told = Version.TryParse(last, out var version) ? version : new Version(0, 0, 0);
        return All.Any(release => release.Version > told && release.Version <= current);
    }
}
