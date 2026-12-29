using System.Text.RegularExpressions;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Rockstar;

/// <summary>
/// Finds games from the Rockstar Games Launcher by their entries in Windows' uninstall list.
/// How to recognise and start them comes from Playnite's Rockstar extension (MIT, © Josef Němec).
/// </summary>
public sealed partial class RockstarStore(Func<IReadOnlyList<RegistryRecord>> readPrograms) : IGameStore
{
    private const string LauncherTitle = "launcher";

    public StoreId Id => StoreId.Rockstar;

    public string DisplayName => "Rockstar Games";

    public StoreScan? Scan(CancellationToken cancellation) => new(
        Id,
        Titles()
            .Where(title => title.Id != LauncherTitle && Directory.Exists(title.Record["InstallLocation"]))
            .Select(title => new FoundGame
            {
                StoreGameId = title.Id,
                Name = title.Record["DisplayName"] ?? title.Id,
                IsInstalled = true,
                InstallFolder = Path.GetFullPath(title.Record["InstallLocation"]!),
            })
            .ToList());

    public LaunchTarget? GetLaunchTarget(Game game) =>
        game.InstallFolder is { } folder && FindLauncher() is { } launcher
            ? new LaunchTarget(launcher, $"-launchTitleInFolder \"{Path.TrimEndingDirectorySeparator(folder)}\"")
            : null;

    public LaunchTarget? GetInstallTarget(Game game) =>
        FindLauncher() is { } launcher ? new LaunchTarget(launcher) : null;

    private string? FindLauncher() => Titles()
        .Where(title => title.Id == LauncherTitle)
        .Select(title => Path.Combine(title.Record["InstallLocation"] ?? "", "Launcher.exe"))
        .FirstOrDefault(File.Exists);

    private IEnumerable<(RegistryRecord Record, string Id)> Titles() =>
        from record in readPrograms()
        let match = UninstallCommand().Match(record["UninstallString"] ?? "")
        where match.Success
        select (record, match.Groups["title"].Value);

    [GeneratedRegex(@"(Launcher|uninstall)\.exe.+[^-]-uninstall=(?<title>\w+)", RegexOptions.IgnoreCase)]
    private static partial Regex UninstallCommand();
}
