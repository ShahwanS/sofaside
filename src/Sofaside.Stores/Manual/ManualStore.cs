using System.Diagnostics;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Manual;

/// <summary>Games the user added by hand. There is nothing to scan: they stay until the user removes them.</summary>
public sealed class ManualStore : IGameStore
{
    public StoreId Id => StoreId.Manual;

    public string DisplayName => "Added by you";

    public StoreScan? Scan(CancellationToken cancellation) => null;

    public LaunchTarget? GetLaunchTarget(Game game) => game.Launch;

    public LaunchTarget? GetInstallTarget(Game game) => null;

    /// <summary>Describes a program the user picked.</summary>
    public static FoundGame FromProgram(string path) =>
        Describe(new LaunchTarget(path, WorkingFolder: Path.GetDirectoryName(path)), NameOf(path));

    /// <summary>A shortcut has the name the user knows, and may start its program in a special way.</summary>
    public static FoundGame FromShortcut(string file, LaunchTarget target) =>
        Describe(target, Path.GetFileNameWithoutExtension(file));

    /// <summary>Older versions called a program on the desktop "Desktop". A name the user typed stays.</summary>
    /// <returns>Null when the name is fine.</returns>
    public static string? CorrectName(Game game) =>
        game.Store == StoreId.Manual
        && game.Launch is { IsLink: false } launch
        && Path.GetDirectoryName(launch.Path) is { } folder
        && GameFolders.IsShared(folder)
        && game.Name == new DirectoryInfo(folder).Name
            ? NameOf(launch.Path)
            : null;

    private static FoundGame Describe(LaunchTarget target, string name)
    {
        var folder = Path.GetDirectoryName(target.Path)!;
        return new FoundGame
        {
            StoreGameId = $"{target.Path} {target.Arguments}".Trim().ToLowerInvariant(),
            Name = name,
            IsInstalled = true,
            InstallFolder = GameFolders.IsShared(folder) ? null : folder,
            Launch = target,
        };
    }

    /// <summary>
    /// A folder name is usually a better title than a file name, but not for a program on the desktop. Programs often
    /// keep the name of their engine inside, so that only counts when it is the file's name in nicer letters.
    /// </summary>
    private static string NameOf(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        if (!GameFolders.IsShared(folder))
        {
            return new DirectoryInfo(folder).Name;
        }

        var file = Path.GetFileNameWithoutExtension(path);
        var inside = File.Exists(path) ? FileVersionInfo.GetVersionInfo(path).ProductName?.Trim() : null;
        return inside is not null && Compact(inside) == Compact(file) ? inside : FolderTitle.Tidy(file);
    }

    private static string Compact(string title) => TitleMatcher.Simplify(title).Replace(" ", "");
}
