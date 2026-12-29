using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Epic;

/// <summary>Reads the Epic launcher's install records, and the catalogue it keeps of the user's games.</summary>
/// <param name="dataFolder">The launcher's data folder. It is only there when the launcher is installed.</param>
public sealed class EpicStore(string dataFolder) : IGameStore
{
    public StoreId Id => StoreId.Epic;

    public string DisplayName => "Epic Games";

    public static string DefaultDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Epic",
        "EpicGamesLauncher",
        "Data");

    public StoreScan? Scan(CancellationToken cancellation)
    {
        var manifests = Path.Combine(dataFolder, "Manifests");
        if (!Directory.Exists(manifests))
        {
            return null;
        }

        var games = EpicCatalogue.Read(Path.Combine(dataFolder, "Catalog", "catcache.bin"))
            .ToDictionary(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(manifests, "*.item"))
        {
            cancellation.ThrowIfCancellationRequested();
            if (ReadManifest(path) is { } installed)
            {
                var described = games.GetValueOrDefault(installed.StoreGameId);
                games[installed.StoreGameId] = installed with
                {
                    Artwork = described?.Artwork ?? Artwork.None,
                    Details = described?.Details ?? GameDetails.Empty,
                };
            }
        }

        return new StoreScan(Id, games.Values.ToList());
    }

    public LaunchTarget? GetLaunchTarget(Game game) => Link(game, "launch&silent=true");

    public LaunchTarget? GetInstallTarget(Game game) => Link(game, "install");

    private static LaunchTarget Link(Game game, string action) =>
        LaunchTarget.Link("com.epicgames.launcher://apps/", game.StoreGameId, "?action=" + action);

    private static FoundGame? ReadManifest(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var manifest = document.RootElement;
        var id = manifest.Text("AppName");
        var isAddOn = manifest.Text("MainGameAppName") is { } mainGame && mainGame != id;
        var categories = manifest.Texts("AppCategories");
        var isSomethingElse = categories.Count > 0 && !categories.Contains("games");
        if (id is null || isAddOn || isSomethingElse || manifest.Text("DisplayName") is not { } name)
        {
            return null;
        }

        return new FoundGame
        {
            StoreGameId = id,
            Name = name,
            IsInstalled = !manifest.Flag("bIsIncompleteInstall"),
            InstallFolder = manifest.Text("InstallLocation"),
        };
    }
}
