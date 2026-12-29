using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Humble;

/// <summary>
/// Reads which games the Humble app installed.
/// The meaning of its file comes from Playnite's Humble extension (MIT, © Josef Němec).
/// </summary>
public sealed class HumbleStore(string configPath) : IGameStore
{
    public StoreId Id => StoreId.Humble;

    public string DisplayName => "Humble";

    public static string DefaultConfigPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Humble App", "config.json");

    public StoreScan? Scan(CancellationToken cancellation)
    {
        if (!File.Exists(configPath))
        {
            return null;
        }

        using var config = JsonDocument.Parse(File.ReadAllText(configPath));
        return new StoreScan(
            Id,
            config.RootElement.Items("game-collection-4").Select(ReadGame).OfType<FoundGame>().ToList());
    }

    public LaunchTarget? GetLaunchTarget(Game game) => LaunchTarget.Link("humble://launch/", game.StoreGameId);

    public LaunchTarget? GetInstallTarget(Game game) => null;

    private static FoundGame? ReadGame(JsonElement game)
    {
        var isInstalled = game.Text("status") is "installed" or "downloaded";
        if (!isInstalled || game.Text("machineName") is not { } id || game.Text("gameName") is not { } name)
        {
            return null;
        }

        // Older versions of the app only remember the folder around the game's.
        var folder = game.Text("filePath") ?? Path.Combine(game.Text("downloadFilePath") ?? "", id);
        return Directory.Exists(folder)
            ? new FoundGame
            {
                StoreGameId = id,
                Name = name,
                IsInstalled = true,
                InstallFolder = Path.GetFullPath(folder),
            }
            : null;
    }
}
