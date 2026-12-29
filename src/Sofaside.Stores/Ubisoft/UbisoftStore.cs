using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Ubisoft;

/// <summary>Reads which games Ubisoft Connect installed, and their names from Windows' uninstall list.</summary>
public sealed class UbisoftStore(
    Func<IReadOnlyList<RegistryRecord>> readInstalls,
    Func<IReadOnlyList<RegistryRecord>> readPrograms) : IGameStore
{
    public StoreId Id => StoreId.Ubisoft;

    public string DisplayName => "Ubisoft Connect";

    public static IReadOnlyList<RegistryRecord> ReadRegistry() =>
        RegistryRecord.ReadChildren(@"SOFTWARE\Ubisoft\Launcher\Installs");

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

    public LaunchTarget? GetLaunchTarget(Game game) => LaunchTarget.Link("uplay://launch/", game.StoreGameId, "/0");

    public LaunchTarget? GetInstallTarget(Game game) => LaunchTarget.Link("uplay://install/", game.StoreGameId);

    private static string FolderName(string path) => new DirectoryInfo(path).Name;
}
