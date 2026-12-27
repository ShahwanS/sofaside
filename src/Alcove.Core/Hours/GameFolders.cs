using System.Text.RegularExpressions;
using Alcove.Core.Games;

namespace Alcove.Core.Hours;

/// <summary>Answers which game a running program belongs to, by the folder it runs from.</summary>
public sealed partial class GameFolders
{
    private readonly IReadOnlyList<(string Folder, Guid GameId)> _folders;

    public GameFolders(IEnumerable<Game> games)
    {
        // Longest first, so a game installed inside another game's folder wins.
        _folders = games
            .Where(game => game.IsInstalled && !game.IsSoftware)
            .Select(game => (Folder: FolderOf(game), game.Id))
            .Where(entry => entry.Folder is not null)
            .Select(entry => (entry.Folder!, entry.Id))
            .OrderByDescending(entry => entry.Item1.Length)
            .ToList();
    }

    public Guid? FindGame(string programPath)
    {
        if (HelperProgram().IsMatch(Path.GetFileName(programPath)))
        {
            return null;
        }

        foreach (var (folder, gameId) in _folders)
        {
            if (programPath.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
            {
                return gameId;
            }
        }

        return null;
    }

    /// <summary>The game's own folder, ending in a slash. Null when unknown or shared with other things.</summary>
    public static string? FolderOf(Game game)
    {
        var folder = game.InstallFolder;
        if (string.IsNullOrWhiteSpace(folder) && game.Launch is { IsLink: false } launch)
        {
            folder = Path.GetDirectoryName(launch.Path);
        }

        if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder))
        {
            return null;
        }

        var normalised = Path.GetFullPath(folder).TrimEnd('\\', '/') + "\\";
        return IsShared(normalised) ? null : normalised;
    }

    private static bool IsShared(string folder)
    {
        const int driveRootLength = 3;
        var windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
        return folder.Length <= driveRootLength
            || folder.StartsWith(windows, StringComparison.OrdinalIgnoreCase)
            || SharedFolder().IsMatch(folder);
    }

    [GeneratedRegex(
        @"crash|unins|redist|dxsetup|^setup|easyanticheat|^beservice|^eac|dotnet|webhelper|cefprocess",
        RegexOptions.IgnoreCase)]
    private static partial Regex HelperProgram();

    [GeneratedRegex(
        @"^[a-z]:\\(program files( \(x86\))?|games|users|users\\[^\\]+(\\(desktop|downloads|documents))?)\\$",
        RegexOptions.IgnoreCase)]
    private static partial Regex SharedFolder();
}
