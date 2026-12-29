using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Amazon;

/// <summary>
/// Reads which games the Amazon Games app installed.
/// Where it keeps them comes from Playnite's Amazon extension (MIT, © Josef Němec).
/// </summary>
public sealed class AmazonStore(string databasePath, DatabaseReader read) : IGameStore
{
    private const string Query =
        "select Id, ProductTitle, InstallDirectory from DbSet where Installed = 1 and ProductTitle is not null";

    public StoreId Id => StoreId.Amazon;

    public string DisplayName => "Amazon Games";

    public static string DefaultDatabasePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Amazon Games",
        "Data",
        "Games",
        "Sql",
        "GameInstallInfo.sqlite");

    public StoreScan? Scan(CancellationToken cancellation) => File.Exists(databasePath)
        ? new StoreScan(
            Id,
            read(databasePath, Query)
                .Where(row => Directory.Exists(row["InstallDirectory"]))
                .Select(row => new FoundGame
                {
                    StoreGameId = row["Id"],
                    Name = row["ProductTitle"],
                    IsInstalled = true,
                    InstallFolder = Path.GetFullPath(row["InstallDirectory"]),
                })
                .ToList())
        : null;

    public LaunchTarget? GetLaunchTarget(Game game) => LaunchTarget.Link("amazon-games://play/", game.StoreGameId);

    public LaunchTarget? GetInstallTarget(Game game) => LaunchTarget.Link("amazon-games://install/", game.StoreGameId);
}
