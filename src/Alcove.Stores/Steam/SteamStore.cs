using Alcove.Core.Games;
using Alcove.Core.Stores;
using Microsoft.Win32;

namespace Alcove.Stores.Steam;

/// <summary>Reads Steam's own files: install manifests, play time and the artwork it already downloaded.</summary>
/// <param name="folder">Where Steam is installed, or null when it isn't.</param>
public sealed class SteamStore(string? folder) : IGameStore
{
    private const int FullyInstalled = 4;
    private const string SharedRedistributables = "228980";

    public StoreId Id => StoreId.Steam;

    public string DisplayName => "Steam";

    public static string? Locate()
    {
        using var key = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
        return key?.GetValue("SteamPath") is string path && Directory.Exists(path) ? Path.GetFullPath(path) : null;
    }

    public StoreScan? Scan(CancellationToken cancellation)
    {
        if (folder is null)
        {
            return null;
        }

        var records = new SteamPlayRecords(folder).Read();
        var artwork = new SteamArtwork(folder);
        var games = new List<FoundGame>();
        foreach (var manifest in LibraryFolders().SelectMany(FindManifests))
        {
            cancellation.ThrowIfCancellationRequested();
            if (ReadManifest(manifest) is { } game)
            {
                records.TryGetValue(game.StoreGameId, out var record);
                games.Add(game with
                {
                    Artwork = artwork.Find(game.StoreGameId),
                    Played = record?.Played,
                    LastPlayed = record?.LastPlayed,
                });
            }
        }

        return new StoreScan(Id, games) { PlayRecords = records };
    }

    public LaunchTarget? GetLaunchTarget(Game game) => LaunchTarget.Link("steam://rungameid/", game.StoreGameId);

    public LaunchTarget? GetInstallTarget(Game game) => LaunchTarget.Link("steam://install/", game.StoreGameId);

    private static IEnumerable<string> FindManifests(string library)
    {
        var folder = Path.Combine(library, "steamapps");
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "appmanifest_*.acf") : [];
    }

    private static FoundGame? ReadManifest(string path)
    {
        ValveData? app;
        try
        {
            app = ValveData.Parse(File.ReadAllText(path)).Find("AppState");
        }
        catch (InvalidDataException)
        {
            // Steam itself sometimes leaves one damaged manifest behind. The other games are still fine.
            return null;
        }

        if (app?.Text("appid") is not { } id || id == SharedRedistributables || app.Text("name") is not { } name)
        {
            return null;
        }

        var installFolder = Path.Combine(Path.GetDirectoryName(path)!, "common", app.Text("installdir") ?? "");
        return new FoundGame
        {
            StoreGameId = id,
            Name = name,
            IsInstalled = (app.Number("StateFlags") & FullyInstalled) != 0,
            InstallFolder = installFolder,
        };
    }

    private IEnumerable<string> LibraryFolders()
    {
        var list = Path.Combine(folder!, "steamapps", "libraryfolders.vdf");
        var listed = File.Exists(list)
            ? ValveData.Parse(File.ReadAllText(list)).Find("libraryfolders")?.Children.Values
            : null;
        return (listed ?? [])
            .Select(entry => entry.Text("path"))
            .OfType<string>()
            .Append(folder!)
            .Select(path => Path.GetFullPath(path).TrimEnd('\\'))
            .Distinct(StringComparer.OrdinalIgnoreCase);
    }
}
