using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Ubisoft;

/// <summary>Reads which games Ubisoft Connect installed, and their names from Windows' uninstall list.</summary>
/// <param name="readInstalls">Reads what is installed.</param>
/// <param name="readPrograms">Reads the uninstall list.</param>
/// <param name="versions">What was found out about updates. Here a version is the time a game last changed.</param>
public sealed class UbisoftStore(
    Func<IReadOnlyList<RegistryRecord>> readInstalls,
    Func<IReadOnlyList<RegistryRecord>> readPrograms,
    PublishedVersions versions) : IGameStore, IReportsInstalls
{
    private static readonly RegistryFolder Installs = new(@"SOFTWARE\Ubisoft\Launcher\Installs");

    public StoreId Id => StoreId.Ubisoft;

    public string DisplayName => "Ubisoft Connect";

    public static IReadOnlyList<RegistryRecord> ReadRegistry() => Installs.Read();

    public StoreScan? Scan(CancellationToken cancellation)
    {
        var names = readPrograms().ToLookup(program => program.Name, program => program["DisplayName"]);
        return new StoreScan(
            Id,
            readInstalls()
                .Where(install => Directory.Exists(install["InstallDir"]))
                .Select(install => new FoundGame
                {
                    StoreGameId = install.Name,
                    Name = names["Uplay Install " + install.Name].FirstOrDefault()
                        ?? FolderName(install["InstallDir"]!),
                    IsInstalled = true,
                    InstallFolder = Path.GetFullPath(install["InstallDir"]!),
                })
                .ToList());
    }

    /// <summary>Ubisoft Connect writes that file with every install and update.</summary>
    public IReadOnlyList<InstallProgress> FindInstalls() => versions.FindOld(() =>
        from install in readInstalls()
        let folder = install["InstallDir"]
        where folder is not null
        select (install.Name, LastChange.OfFile(Path.Combine(folder, "uplay_install.state"))));

    public LaunchTarget? GetLaunchTarget(Game game) => LaunchTarget.Link("uplay://launch/", game.StoreGameId, "/0");

    public LaunchTarget? GetInstallTarget(Game game) => LaunchTarget.Link("uplay://install/", game.StoreGameId);

    private static string FolderName(string path) => new DirectoryInfo(path).Name;
}
