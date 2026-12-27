using Alcove.Core.Games;
using Alcove.Core.Stores;

namespace Alcove.Stores.Manual;

/// <summary>Games the user added by hand. There is nothing to scan: they stay until the user removes them.</summary>
public sealed class ManualStore : IGameStore
{
    public StoreId Id => StoreId.Manual;

    public string DisplayName => "Added by you";

    public StoreScan? Scan(CancellationToken cancellation) => null;

    public LaunchTarget? GetLaunchTarget(Game game) => game.Launch;

    public LaunchTarget? GetInstallTarget(Game game) => null;

    /// <summary>
    /// Describes a program the user picked.
    /// A folder name is usually a better title than a file name.
    /// </summary>
    public static FoundGame FromProgram(string path)
    {
        var folder = Path.GetDirectoryName(path)!;
        return new FoundGame
        {
            StoreGameId = path.ToLowerInvariant(),
            Name = new DirectoryInfo(folder).Name,
            IsInstalled = true,
            InstallFolder = folder,
            Launch = new LaunchTarget(path, WorkingFolder: folder),
        };
    }
}
