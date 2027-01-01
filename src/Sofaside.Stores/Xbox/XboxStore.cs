using System.Xml.Linq;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Xbox;

/// <summary>
/// Finds games from the Xbox app and Game Pass. They are Windows apps, and only games bring a file that describes them
/// to the Xbox services.
/// </summary>
/// <param name="readPackages">Reads the apps of this user.</param>
/// <param name="versions">What Windows said about newer versions.</param>
public sealed class XboxStore(Func<IReadOnlyList<WindowsPackage>> readPackages, PublishedVersions versions)
    : IGameStore, IReportsInstalls
{
    private const string GameFile = "MicrosoftGame.config";

    public StoreId Id => StoreId.Xbox;

    public string DisplayName => "Xbox";

    public StoreScan? Scan(CancellationToken cancellation) => new(
        Id,
        readPackages()
            .Where(package => File.Exists(Path.Combine(package.Folder, GameFile)))
            .Select(ReadGame)
            .DistinctBy(game => game.StoreGameId)
            .ToList());

    /// <summary>Windows opens the version that is there.</summary>
    public bool UpdatesBeforeStarting => false;

    public IReadOnlyList<InstallProgress> FindInstalls() => versions.FindOld(
        () => readPackages().Select(package => (package.FamilyName, (string?)package.FullName)));

    /// <summary>What a game is called in the Microsoft Store, and its installed version.</summary>
    public (string Product, string Version)? FindProduct(Game game) =>
        readPackages().FirstOrDefault(package => package.FamilyName == game.StoreGameId) is { } package
        && FindElements(package, GameFile, "StoreId").FirstOrDefault()?.Value.Trim() is { Length: > 0 } product
            ? (product, package.FullName)
            : null;

    /// <summary>Windows only starts its own apps by name, never by their program.</summary>
    public LaunchTarget? GetLaunchTarget(Game game)
    {
        var package = readPackages().FirstOrDefault(package => package.FamilyName == game.StoreGameId);
        var app = package is null ? null : FindElements(package, "AppxManifest.xml", "Application").FirstOrDefault();
        return (string?)app?.Attribute("Id") is { } id
            ? new LaunchTarget("explorer.exe", $@"shell:AppsFolder\{game.StoreGameId}!{id}")
            : null;
    }

    public LaunchTarget? GetInstallTarget(Game game) =>
        LaunchTarget.Link("ms-windows-store://pdp/?PFN=", game.StoreGameId);

    private static FoundGame ReadGame(WindowsPackage package)
    {
        // Windows lists a link to the game. Its programs run from the real folder, and hours are counted by that.
        var folder = new DirectoryInfo(package.Folder).LinkTarget ?? package.Folder;
        var title = (string?)FindElements(package, GameFile, "ShellVisuals")
            .FirstOrDefault()?.Attribute("DefaultDisplayName");
        return new FoundGame
        {
            StoreGameId = package.FamilyName,
            Name = AsTitle(title) ?? AsTitle(package.DisplayName) ?? FolderTitle(folder),
            IsInstalled = true,
            InstallFolder = Path.TrimEndingDirectorySeparator(folder),
        };
    }

    private static IEnumerable<XElement> FindElements(WindowsPackage package, string file, string name)
    {
        var path = Path.Combine(package.Folder, file);
        return File.Exists(path)
            ? XDocument.Load(path).Descendants().Where(element => element.Name.LocalName == name)
            : [];
    }

    /// <summary>Null for a reference to a translated title, which only the app itself can read.</summary>
    private static string? AsTitle(string? text) =>
        string.IsNullOrWhiteSpace(text)
        || text.StartsWith('@')
        || text.StartsWith("ms-resource", StringComparison.OrdinalIgnoreCase)
            ? null
            : text;

    /// <summary>The Xbox app installs to <c>XboxGames\Title\Content</c>.</summary>
    private static string FolderTitle(string folder)
    {
        var own = new DirectoryInfo(folder);
        return own.Name.Equals("Content", StringComparison.OrdinalIgnoreCase) && own.Parent is { } parent
            ? parent.Name
            : own.Name.Split('_')[0];
    }
}
