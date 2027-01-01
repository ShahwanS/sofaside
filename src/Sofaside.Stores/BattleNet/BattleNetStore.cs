using System.Text.RegularExpressions;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.BattleNet;

/// <summary>Finds Battle.net games by their entries in Windows' uninstall list.</summary>
/// <param name="readPrograms">Reads that list.</param>
/// <param name="versions">What Blizzard said about newer versions.</param>
/// <param name="stateFile">Where Battle.net keeps the state of its games. The usual place when null.</param>
public sealed partial class BattleNetStore(
    Func<IReadOnlyList<RegistryRecord>> readPrograms,
    PublishedVersions versions,
    string? stateFile = null) : IGameStore, IReportsInstalls
{
    private const string LauncherCode = "battle.net";

    public StoreId Id => StoreId.BattleNet;

    public string DisplayName => "Battle.net";

    public StoreScan? Scan(CancellationToken cancellation) => new(
        Id,
        BlizzardPrograms()
            .Select(program => (program.Record, LaunchCode: BattleNetProducts.FindLaunchCode(program.Code)))
            .Where(program => program.LaunchCode is not null && Directory.Exists(program.Record["InstallLocation"]))
            .Select(program => new FoundGame
            {
                StoreGameId = program.LaunchCode!,
                Name = program.Record["DisplayName"] ?? program.LaunchCode!,
                IsInstalled = true,
                InstallFolder = program.Record["InstallLocation"],
            })
            .ToList());

    public IReadOnlyList<InstallProgress> FindInstalls() => FindOutdated()
        .Union(versions.IsEmpty ? [] : FindOlderThanPublished())
        .Select(game => new InstallProgress(game, null, IsPaused: false, InstallKind.UpdateNeeded))
        .ToList();

    private IEnumerable<string> FindOlderThanPublished() =>
        from program in BlizzardPrograms()
        let game = BattleNetProducts.FindLaunchCode(program.Code)
        let folder = program.Record["InstallLocation"]
        where game is not null && folder is not null
            && versions.IsOld(game, BattleNetBuilds.FindInstalled(folder, game))
        select game;

    private List<string> FindOutdated()
    {
        var file = stateFile ?? BattleNetStates.DefaultFile;
        try
        {
            return !File.Exists(file)
                ? []
                : BattleNetStates.FindOutdated(File.ReadAllBytes(file))
                    .Select(BattleNetProducts.FindLaunchCode)
                    .OfType<string>()
                    .ToList();
        }
        catch (InvalidDataException)
        {
            // Battle.net changed its file. Saying nothing is better than guessing.
            return [];
        }
    }

    public LaunchTarget? GetLaunchTarget(Game game) =>
        FindLauncher() is { } launcher ? new LaunchTarget(launcher, $"--exec=\"launch {game.StoreGameId}\"") : null;

    public LaunchTarget? GetInstallTarget(Game game) => new("battlenet://");

    private IEnumerable<(RegistryRecord Record, string Code)> BlizzardPrograms() =>
        from record in readPrograms()
        let match = UninstallCode().Match(record["UninstallString"] ?? "")
        where match.Success
        select (record, match.Groups["code"].Value);

    private string? FindLauncher() => BlizzardPrograms()
        .Where(program => program.Code.Equals(LauncherCode, StringComparison.OrdinalIgnoreCase))
        .Select(program => Path.Combine(program.Record["InstallLocation"] ?? "", "Battle.net.exe"))
        .FirstOrDefault(File.Exists);

    [GeneratedRegex(@"Battle\.net.*--uid=(?<code>\S+)", RegexOptions.IgnoreCase)]
    private static partial Regex UninstallCode();
}
