using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Epic;

/// <summary>Reads the Epic launcher's install records, and the catalogue it keeps of the user's games.</summary>
/// <param name="dataFolder">The launcher's data folder. It is only there when the launcher is installed.</param>
/// <param name="versions">What Epic said about newer versions, for users who signed in.</param>
public sealed class EpicStore(string dataFolder, PublishedVersions versions) : IGameStore, IReportsInstalls
{
    public StoreId Id => StoreId.Epic;

    public string DisplayName => "Epic Games";

    private string Manifests => Path.Combine(dataFolder, "Manifests");

    public static string DefaultDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
        "Epic",
        "EpicGamesLauncher",
        "Data");

    public StoreScan? Scan(CancellationToken cancellation)
    {
        if (!Directory.Exists(Manifests))
        {
            return null;
        }

        var games = EpicCatalogue.Read(Path.Combine(dataFolder, "Catalog", "catcache.bin"))
            .ToDictionary(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase);
        foreach (var path in Directory.EnumerateFiles(Manifests, "*.item"))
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

    /// <summary>The launcher itself writes down nothing about updates, so this only compares versions.</summary>
    public IReadOnlyList<InstallProgress> FindInstalls() =>
        versions.IsEmpty || !Directory.Exists(Manifests)
            ? []
            : Directory.EnumerateFiles(Manifests, "*.item").Select(FindUpdate).OfType<InstallProgress>().ToList();

    public LaunchTarget? GetLaunchTarget(Game game) => Link(game, "launch&silent=true");

    public LaunchTarget? GetInstallTarget(Game game) => Link(game, "install");

    private static LaunchTarget Link(Game game, string action) =>
        LaunchTarget.Link("com.epicgames.launcher://apps/", game.StoreGameId, "?action=" + action);

    private InstallProgress? FindUpdate(string path)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var manifest = document.RootElement;
        return manifest.Text("AppName") is { } id && versions.IsOld(id, manifest.Text("AppVersionString"))
            ? new InstallProgress(id, null, IsPaused: false, InstallKind.UpdateNeeded)
            : null;
    }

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
