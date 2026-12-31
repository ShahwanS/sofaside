using Microsoft.Win32;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.Stores.Steam;

/// <summary>Reads Steam's own files: install manifests, play time and the artwork it already downloaded.</summary>
/// <param name="folder">Where Steam is installed, or null when it isn't.</param>
public sealed class SteamStore(string? folder) : IGameStore, IReportsInstalls
{
    private const int UpdateRequired = 2;
    private const int FullyInstalled = 4;
    private const int Paused = 512;
    private const int Started = 1024;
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

    /// <summary>The account that signed in last, or null when there is none.</summary>
    public long? FindAccount() => folder is null ? null : SteamUsers.FindLatest(folder);

    /// <summary>The name of someone who signed in to Steam on this PC.</summary>
    public string? FindUserName(string steamId) => folder is null ? null : SteamUsers.FindName(folder, steamId);

    public IReadOnlyList<InstallProgress> FindInstalls() =>
        folder is null
            ? []
            : LibraryFolders().SelectMany(FindManifests).Select(ReadInstall).OfType<InstallProgress>().ToList();

    /// <summary>Starts Steam first if it has to, but without its window, so only the game appears.</summary>
    public LaunchTarget? GetLaunchTarget(Game game)
    {
        var link = LaunchTarget.Link("steam://rungameid/", game.StoreGameId);
        return FindProgram()?.With(link.Path) ?? link;
    }

    /// <summary>Steam itself, without its window. Null when it isn't on this PC.</summary>
    private LaunchTarget? FindProgram()
    {
        var program = Path.Combine(folder ?? "", "steam.exe");
        return File.Exists(program) ? new LaunchTarget(program, "-silent", folder) : null;
    }

    public LaunchTarget? GetInstallTarget(Game game) => LaunchTarget.Link("steam://install/", game.StoreGameId);

    private static IEnumerable<string> FindManifests(string library)
    {
        var folder = Path.Combine(library, "steamapps");
        return Directory.Exists(folder) ? Directory.EnumerateFiles(folder, "appmanifest_*.acf") : [];
    }

    private static ValveData? ReadAppState(string path)
    {
        try
        {
            return ValveData.Parse(File.ReadAllText(path)).Find("AppState");
        }
        catch (InvalidDataException)
        {
            // Steam itself sometimes leaves one damaged manifest behind. The other games are still fine.
            return null;
        }
    }

    private static InstallProgress? ReadInstall(string path)
    {
        if (ReadAppState(path) is not { } app || app.Text("appid") is not { } id)
        {
            return null;
        }

        var state = app.Number("StateFlags");
        var isInstalled = (state & FullyInstalled) != 0;
        var isPaused = (state & Paused) != 0;
        if ((state & (Started | Paused)) == 0 || (isInstalled && isPaused))
        {
            return isInstalled && (state & (UpdateRequired | Paused)) != 0
                ? new InstallProgress(id, null, IsPaused: false, InstallKind.UpdateNeeded)
                : null;
        }

        // Steam first downloads, then unpacks. Together they are the whole job.
        var total = app.Number("BytesToDownload") + app.Number("BytesToStage");
        var done = app.Number("BytesDownloaded") + app.Number("BytesStaged");
        return new InstallProgress(
            id,
            total > 0 ? Math.Clamp((double)done / total, 0, 1) : null,
            isPaused,
            isInstalled ? InstallKind.Update : InstallKind.Install);
    }

    private static FoundGame? ReadManifest(string path)
    {
        var app = ReadAppState(path);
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
