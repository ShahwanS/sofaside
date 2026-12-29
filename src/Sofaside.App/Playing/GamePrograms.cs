using System.IO;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Playing;

/// <summary>Finds the program a game's icon comes from.</summary>
internal static class GamePrograms
{
    /// <returns>Null for a game that isn't installed, or whose folder has no program or can't be read.</returns>
    public static string? Find(Game game)
    {
        try
        {
            return game.Launch is { IsLink: false } launch && File.Exists(launch.Path)
                ? launch.Path
                : GameFolders.FolderOf(game) is { } folder ? FolderScanner.FindProgram(folder) : null;
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
