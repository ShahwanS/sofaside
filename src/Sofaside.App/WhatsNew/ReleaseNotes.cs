namespace Sofaside.App.WhatsNew;

/// <summary>One thing that changed.</summary>
/// <param name="Icon">A character of Windows' icon font.</param>
/// <param name="Title">What it is.</param>
/// <param name="Text">What someone can do with it.</param>
internal sealed record ReleaseNote(string Icon, string Title, string Text);

/// <summary>What a version brought.</summary>
internal sealed record Release(Version Version, IReadOnlyList<ReleaseNote> Notes);

/// <summary>
/// What Sofaside tells after an update. Add a release here when there is something people will notice; after one
/// without news Sofaside just opens.
/// </summary>
internal static class ReleaseNotes
{
    /// <summary>The newest first.</summary>
    public static IReadOnlyList<Release> All { get; } =
    [
        new(new Version(0, 3, 0),
        [
            new("\uE8EC", "A new name",
                "Alcove is now Sofaside. Your library, hours and sign-ins came along."),
            new("\uE8FD", "The library as a list",
                "Press the list icon in the library: your games in a column, and the chosen one beside it."),
            new("\uE823", "Honest hours",
                "A game Sofaside hasn't counted yet says so, instead of claiming you never played it."),
        ]),
        new(new Version(0, 2, 0),
        [
            new("\uE895", "Updates by themselves",
                "New versions are fetched while you play and installed when you close Sofaside."),
            new("\uE77B", "Steam sign-in",
                "Sofaside alone only sees installed games. Sign in, in Settings, and all your Steam games show up."),
            new("\uE719", "More free games",
                "Giveaways from itch.io, IndieGala and other shops, next to Epic, GOG and Steam."),
            new("\uE7F4", "More of couch mode",
                "Free games and Settings now work from the sofa as well."),
            new("\uE711", "Little things",
                "Every game gets a cover, an X clears the search, and a right click removes a game."),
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
