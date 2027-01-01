using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>Reads the registry entries every GOG installer writes. GOG games start directly, without Galaxy.</summary>
/// <param name="readGames">Reads those entries.</param>
/// <param name="versions">What GOG said about newer versions.</param>
public sealed class GogStore(Func<IReadOnlyList<RegistryRecord>> readGames, PublishedVersions versions)
    : IGameStore, IReportsInstalls
{
    private static readonly RegistryFolder Games = new(@"SOFTWARE\GOG.com\Games");
    private static readonly RegistryFolder Galaxy = new(@"SOFTWARE\GOG.com\GalaxyClient");

    public StoreId Id => StoreId.Gog;

    public string DisplayName => "GOG";

    public static IReadOnlyList<RegistryRecord> ReadRegistry() => Games.Read();

    /// <summary>Without Galaxy nothing updates these games, so there is no use in asking for newer versions.</summary>
    public static bool HasGalaxy => Galaxy.Read().Any(record => record.Name == "paths");

    public StoreScan? Scan(CancellationToken cancellation) => new(
        Id,
        readGames()
            .Where(record => record["dependsOn"] is null && record["gameName"] is not null)
            .Where(record => Directory.Exists(record["path"]))
            .Select(record => new FoundGame
            {
                StoreGameId = record["gameID"] ?? record.Name,
                Name = record["gameName"]!,
                IsInstalled = true,
                InstallFolder = record["path"],
            })
            .ToList());

    /// <summary>GOG games start without Galaxy.</summary>
    public bool UpdatesBeforeStarting => false;

    public IReadOnlyList<InstallProgress> FindInstalls() =>
        versions.IsEmpty ? [] : readGames().Select(FindUpdate).OfType<InstallProgress>().ToList();

    public LaunchTarget? GetLaunchTarget(Game game) =>
        FindPrimaryTask(game) ?? OpenInGalaxy(game);

    public LaunchTarget? GetInstallTarget(Game game) => OpenInGalaxy(game);

    private InstallProgress? FindUpdate(RegistryRecord record)
    {
        var id = record["gameID"] ?? record.Name;
        if (record["path"] is not { } folder || OpenInfo(folder, id) is not { } document)
        {
            return null;
        }

        using (document)
        {
            return versions.IsOld(id, document.RootElement.Text("buildId"))
                ? new InstallProgress(id, null, IsPaused: false, InstallKind.UpdateNeeded)
                : null;
        }
    }

    /// <summary>GOG describes each game in a small file next to it.</summary>
    private static JsonDocument? OpenInfo(string folder, string id)
    {
        var path = Path.Combine(folder, $"goggame-{id}.info");
        return File.Exists(path) ? JsonDocument.Parse(File.ReadAllText(path)) : null;
    }

    private static LaunchTarget OpenInGalaxy(Game game) =>
        LaunchTarget.Link("goggalaxy://openGameView/", game.StoreGameId);

    private static LaunchTarget? FindPrimaryTask(Game game)
    {
        if (game.InstallFolder is not { } folder)
        {
            return null;
        }

        using var document = OpenInfo(folder, game.StoreGameId);
        if (document is null)
        {
            return null;
        }

        var task = document.RootElement.Items("playTasks").FirstOrDefault(task => task.Flag("isPrimary"));
        if (task.ValueKind != JsonValueKind.Object || task.Text("path") is not { } relative)
        {
            return null;
        }

        var program = Path.GetFullPath(Path.Combine(folder, relative));
        var workingFolder = task.Text("workingDir") is { } working
            ? Path.GetFullPath(Path.Combine(folder, working))
            : Path.GetDirectoryName(program);
        return File.Exists(program) ? new LaunchTarget(program, task.Text("arguments"), workingFolder) : null;
    }
}
