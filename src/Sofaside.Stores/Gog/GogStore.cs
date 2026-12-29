using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Gog;

/// <summary>Reads the registry entries every GOG installer writes. GOG games start directly, without Galaxy.</summary>
public sealed class GogStore(Func<IReadOnlyList<RegistryRecord>> readGames) : IGameStore
{
    public StoreId Id => StoreId.Gog;

    public string DisplayName => "GOG";

    public static IReadOnlyList<RegistryRecord> ReadRegistry() =>
        RegistryRecord.ReadChildren(@"SOFTWARE\GOG.com\Games");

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

    public LaunchTarget? GetLaunchTarget(Game game) =>
        FindPrimaryTask(game) ?? OpenInGalaxy(game);

    public LaunchTarget? GetInstallTarget(Game game) => OpenInGalaxy(game);

    private static LaunchTarget OpenInGalaxy(Game game) =>
        LaunchTarget.Link("goggalaxy://openGameView/", game.StoreGameId);

    /// <summary>GOG describes how to start each game in a small file next to it.</summary>
    private static LaunchTarget? FindPrimaryTask(Game game)
    {
        if (game.InstallFolder is not { } folder)
        {
            return null;
        }

        var path = Path.Combine(folder, $"goggame-{game.StoreGameId}.info");
        if (!File.Exists(path))
        {
            return null;
        }

        using var document = JsonDocument.Parse(File.ReadAllText(path));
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
