using System.Text.RegularExpressions;
using Sofaside.Core.Games;

namespace Sofaside.Core.Hours;

/// <summary>Answers which game a running program belongs to, by the folder it runs from.</summary>
public sealed partial class GameFolders
{
    private readonly IReadOnlyList<(string Folder, Guid GameId)> _folders;

    public GameFolders(IEnumerable<Game> games)
    {
        // Longest first, so a game installed inside another game's folder wins.
        _folders = games
            .Where(game => game.IsInstalled && !game.IsSoftware)
            .Select(game => (Folder: FolderOf(game) ?? ProgramOf(game), game.Id))
            .Where(entry => entry.Folder is not null)
            .Select(entry => (entry.Folder!, entry.Id))
            .OrderByDescending(entry => entry.Item1.Length)
            .ToList();
    }

    public Guid? FindGame(string programPath)
    {
        var program = Path.GetFileName(programPath);
        if (HelperProgram().IsMatch(program) || StoreProgram().IsMatch(program))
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

    /// <summary>True for places like the desktop, which hold more than one game.</summary>
    public static bool IsShared(string folder)
    {
        folder = folder.TrimEnd('\\', '/') + "\\";
        const int driveRootLength = 3;
        return folder.Length <= driveRootLength
            || IsWindows(folder)
            || SharedFolder().IsMatch(folder);
    }

    /// <summary>In a shared folder only the program itself is the game. Windows' own programs run anything.</summary>
    private static string? ProgramOf(Game game) =>
        game.Launch is { IsLink: false } launch && Path.IsPathFullyQualified(launch.Path) && !IsWindows(launch.Path)
            ? launch.Path
            : null;

    private static bool IsWindows(string path) => path.StartsWith(
        Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\", StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(
        @"crash|unins|redist|dxsetup|^setup|easyanticheat|^beservice|^eac|dotnet|webhelper|cefprocess",
        RegexOptions.IgnoreCase)]
    private static partial Regex HelperProgram();

    /// <summary>The stores' own programs, for a store that lives in the same folder as its games.</summary>
    [GeneratedRegex(
        @"^(steam|steamservice|epicgameslauncher|epiconlineservices.*|galaxyclient.*|goggalaxy.*|riotclient.*"
        + @"|battle\.net.*|agent|eadesktop|ealauncher|eabackgroundservice|origin|upc|uplay.*|ubisoftconnect"
        + @"|ubisoftgamelauncher.*|rockstarservice|socialclubhelper|amazon games.*|itch|humbleapp)\.exe$",
        RegexOptions.IgnoreCase)]
    private static partial Regex StoreProgram();

    [GeneratedRegex(
        @"^[a-z]:\\(program files( \(x86\))?|games|users"
        + @"|users\\[^\\]+(\\onedrive[^\\]*)?(\\(desktop|downloads|documents))?)\\$",
        RegexOptions.IgnoreCase)]
    private static partial Regex SharedFolder();
}
