using System.Text.RegularExpressions;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Manual;

/// <summary>
/// Finds games that were installed without a store. Windows lists every installed program, so the user doesn't have to
/// say where they are.
/// </summary>
public static partial class InstalledGames
{
    /// <param name="programs">Windows' uninstall list.</param>
    /// <param name="known">Folders of games in the library, and folders the user doesn't want to see.</param>
    /// <param name="cancellation">Stops the search.</param>
    public static IReadOnlyList<FolderGame> Find(
        IEnumerable<RegistryRecord> programs,
        IReadOnlyCollection<string> known,
        CancellationToken cancellation)
    {
        var found = new List<FolderGame>();
        foreach (var program in programs)
        {
            cancellation.ThrowIfCancellationRequested();
            if (program["DisplayName"] is { } title
                && program["InstallLocation"]?.Trim('"') is { } folder
                && !OtherProgram().IsMatch(title)
                && MayHoldOneGame(folder)
                && FolderScanner.Look(Path.TrimEndingDirectorySeparator(folder), known) is { } game)
            {
                found.Add(game with { Name = FolderTitle.Tidy(title) });
            }
        }

        return found.DistinctBy(game => game.Folder, StringComparer.OrdinalIgnoreCase).ToList();
    }

    /// <summary>Recorders and other tools bring the same files as games. They live in the user's profile.</summary>
    private static bool MayHoldOneGame(string folder)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) + @"\AppData\";
        return Path.IsPathFullyQualified(folder)
            && Path.GetPathRoot(folder) != folder
            && !folder.StartsWith(profile, StringComparison.OrdinalIgnoreCase);
    }

    [GeneratedRegex(
        @"launcher|\bgalaxy\b|battle\.net|^steam$|ubisoft connect|^ea app|riot client|\bsdk\b|driver|redistributable"
        + @"|nvidia|geforce|radeon|unity hub|visual studio",
        RegexOptions.IgnoreCase)]
    private static partial Regex OtherProgram();
}
