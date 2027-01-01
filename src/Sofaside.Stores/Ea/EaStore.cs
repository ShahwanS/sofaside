using System.Text.RegularExpressions;
using System.Xml.Linq;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Manual;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Ea;

/// <summary>
/// Finds games from the EA app. The app's own list is encrypted, but each game leaves an entry in Windows' uninstall
/// list and a description of itself in its folder.
/// </summary>
/// <param name="readPrograms">Reads the uninstall list.</param>
/// <param name="versions">What was found out about updates. Here a version is the time a game last changed.</param>
public sealed partial class EaStore(Func<IReadOnlyList<RegistryRecord>> readPrograms, PublishedVersions versions)
    : IGameStore, IReportsInstalls
{
    public StoreId Id => StoreId.Ea;

    public string DisplayName => "EA app";

    public StoreScan? Scan(CancellationToken cancellation) => new(Id, ReadGames().ToList());

    public IReadOnlyList<InstallProgress> FindInstalls() => versions.FindOld(
        () => ReadGames().Select(game => (game.StoreGameId, LastChange.OfFolder(game.InstallFolder))));

    /// <summary>The game's own program opens the EA app by itself when it needs it.</summary>
    public LaunchTarget? GetLaunchTarget(Game game)
    {
        if (game.InstallFolder is not { } folder)
        {
            return null;
        }

        var program = ReadDescription(folder)?.Descendants("launcher")
            .Where(launcher => (string?)launcher.Element("trial") != "1")
            .Select(launcher => RegistryPart().Replace((string?)launcher.Element("filePath") ?? "", ""))
            .Where(path => path.Length > 0)
            .Select(path => Path.Combine(folder, path))
            .FirstOrDefault(File.Exists);
        return program is null
            ? FolderScanner.FindLaunchTarget(folder)
            : new LaunchTarget(program, WorkingFolder: Path.GetDirectoryName(program));
    }

    public LaunchTarget? GetInstallTarget(Game game) => new("origin2://library/open");

    private IEnumerable<FoundGame> ReadGames() =>
        readPrograms().Select(ReadGame).OfType<FoundGame>().DistinctBy(game => game.StoreGameId);

    private static FoundGame? ReadGame(RegistryRecord program)
    {
        var folder = program["InstallLocation"];
        var id = folder is null ? null : ReadDescription(folder)?.Descendants("contentID").FirstOrDefault()?.Value;
        if (folder is null || string.IsNullOrWhiteSpace(id))
        {
            return null;
        }

        return new FoundGame
        {
            StoreGameId = id.Trim(),
            Name = program["DisplayName"] ?? new DirectoryInfo(folder).Name,
            IsInstalled = true,
            InstallFolder = Path.GetFullPath(folder),
        };
    }

    private static XDocument? ReadDescription(string folder)
    {
        var path = Path.Combine(folder, "__Installer", "installerdata.xml");
        return File.Exists(path) ? XDocument.Load(path) : null;
    }

    /// <summary>Paths start with the registry key that holds the game's folder, which is already known here.</summary>
    [GeneratedRegex(@"^\[[^\]]*\]")]
    private static partial Regex RegistryPart();
}
