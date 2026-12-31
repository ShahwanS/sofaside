using System.Text.RegularExpressions;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Riot;

/// <summary>Finds Riot's games by their entries in Windows' uninstall list, which also say how to start them.</summary>
public sealed partial class RiotStore(Func<IReadOnlyList<RegistryRecord>> readPrograms, RiotUpdates updates)
    : IGameStore, IReportsInstalls
{
    private const string League = "league_of_legends";

    public StoreId Id => StoreId.Riot;

    public string DisplayName => "Riot Games";

    /// <summary>Its client updates a game and then forgets that it was asked to start it.</summary>
    public bool OpensGameAfterUpdate => false;

    public StoreScan? Scan(CancellationToken cancellation) => new(
        Id,
        Products()
            .Where(product => Directory.Exists(product.Record["InstallLocation"]))
            .Select(Describe)
            .ToList());

    /// <summary>Riot's games by the names that <see cref="Gog.GamesDatabase"/> has for them.</summary>
    public static string NameInDatabase(Game game) => game.StoreGameId.Split('.')[0] switch
    {
        "teamfighttactics" => "tft",
        var name => name,
    };

    public LaunchTarget? GetLaunchTarget(Game game) => Products()
        .Where(product => product.Id == game.StoreGameId)
        .Select(product => new LaunchTarget(
            product.Client,
            $"--launch-product={product.Name} --launch-patchline={product.Version}"))
        .FirstOrDefault();

    public IReadOnlyList<InstallProgress> FindInstalls() => updates.Find(Products().Select(product => product.Id));

    /// <summary>Riot's client has no link of its own, so its games are installed from there by hand.</summary>
    public LaunchTarget? GetInstallTarget(Game game) => null;

    private static FoundGame Describe(Product product)
    {
        var folder = Path.GetFullPath(product.Record["InstallLocation"]!);
        var matches = product.Name == League ? LeagueMatches.Read(folder) : null;
        return new FoundGame
        {
            StoreGameId = product.Id,
            Name = product.Record["DisplayName"] ?? product.Id,
            IsInstalled = true,
            InstallFolder = folder,
            Played = matches?.Played,
            LastPlayed = matches?.LastPlayed,
        };
    }

    private IEnumerable<Product> Products() =>
        from record in readPrograms()
        let match = UninstallCommand().Match(record["UninstallString"] ?? "")
        where match.Success
        select new Product(
            record, match.Groups["client"].Value, match.Groups["name"].Value, match.Groups["version"].Value);

    /// <summary>The client itself has an entry too, but without a version.</summary>
    [GeneratedRegex(
        @"^""(?<client>[^""]+)"" --uninstall-product=(?<name>\S+) --uninstall-patchline=(?<version>\S+)",
        RegexOptions.IgnoreCase)]
    private static partial Regex UninstallCommand();

    private sealed record Product(RegistryRecord Record, string Client, string Name, string Version)
    {
        public string Id => $"{Name}.{Version}";
    }
}
