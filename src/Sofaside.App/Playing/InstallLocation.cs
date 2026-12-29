using System.IO;
using Sofaside.Core.Games;

namespace Sofaside.App.Playing;

/// <summary>Decides where games go that Sofaside installs itself.</summary>
internal static class InstallLocation
{
    /// <summary>Next to the games the user has from that store, or on the disk with the most space.</summary>
    public static string Suggest(StoreId store, IReadOnlyList<LibraryEntry> library) =>
        library.Select(entry => entry.Game)
            .Where(game => game.Store == store && game.IsInstalled)
            .Select(game => Path.GetDirectoryName(Path.TrimEndingDirectorySeparator(game.InstallFolder ?? "")))
            .FirstOrDefault(Directory.Exists)
        ?? Path.Combine(EmptiestDisk(), "Games");

    /// <summary>
    /// A folder with the game's name. When something else is already in there, the store's name makes it another one.
    /// </summary>
    public static string FolderFor(string root, string name, string store)
    {
        var allowed = string.Concat(name.Split(Path.GetInvalidFileNameChars())).Trim(' ', '.');
        var folder = Path.Combine(root, allowed.Length > 0 ? allowed : store);
        return Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any()
            ? $"{folder} ({store})"
            : folder;
    }

    private static string EmptiestDisk() => DriveInfo.GetDrives()
        .Where(drive => drive is { DriveType: DriveType.Fixed, IsReady: true })
        .MaxBy(drive => drive.AvailableFreeSpace)?.Name
        ?? Path.GetPathRoot(Environment.SystemDirectory)!;
}
