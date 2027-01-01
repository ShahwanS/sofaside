using System.Globalization;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Manual;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Itch;

/// <summary>Reads the games the itch.io app installed. The app calls an installed game a cave.</summary>
/// <param name="databasePath">Where the app keeps its database.</param>
/// <param name="read">Reads it.</param>
/// <param name="versions">What itch.io said about newer versions.</param>
public sealed class ItchStore(string databasePath, DatabaseReader read, PublishedVersions versions)
    : IGameStore, IReportsInstalls
{
    private const string Query =
        """
        select games.id as id, games.title as title,
               coalesce(nullif(games.still_cover_url, ''), games.cover_url, '') as cover,
               coalesce(caves.seconds_run, 0) as seconds, coalesce(caves.last_touched_at, '') as last,
               coalesce(nullif(caves.custom_install_folder, ''),
                        install_locations.path || '\' || caves.install_folder_name, '') as folder
        from caves
        join games on games.id = caves.game_id
        left join install_locations on install_locations.id = caves.install_location_id
        where games.classification = 'game'
        """;

    private const string BuildsQuery =
        """
        select caves.game_id as game, uploads.channel_name as channel, builds.user_version as version
        from caves
        join uploads on uploads.id = caves.upload_id
        join builds on builds.id = caves.build_id
        where coalesce(caves.pinned, 0) = 0 and uploads.channel_name <> '' and builds.user_version <> ''
        """;

    public StoreId Id => StoreId.Itch;

    public string DisplayName => "itch.io";

    public static string DefaultDatabasePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "itch", "db", "butler.db");

    public StoreScan? Scan(CancellationToken cancellation) => File.Exists(databasePath)
        ? new StoreScan(
            Id,
            read(databasePath, Query)
                .Where(row => Directory.Exists(row["folder"]))
                .Select(ReadGame)
                .DistinctBy(game => game.StoreGameId)
                .ToList())
        : null;

    /// <summary>Most games start without the app, in the version that is there.</summary>
    public bool UpdatesBeforeStarting => false;

    public IReadOnlyList<InstallProgress> FindInstalls() => versions.FindOld(
        () => FindBuilds().Select(build => (build.Game, (string?)build.Version)));

    /// <summary>
    /// The versions of the games whose makers number them. The user can tell the app to leave a game as it is, which
    /// it calls pinned.
    /// </summary>
    public IReadOnlyList<ItchBuild> FindBuilds() => File.Exists(databasePath)
        ? read(databasePath, BuildsQuery)
            .Select(row => new ItchBuild(row["game"], row["channel"], row["version"]))
            .ToList()
        : [];

    /// <summary>Most of these games are one program. The others, like browser games, need the itch.io app.</summary>
    public LaunchTarget? GetLaunchTarget(Game game) =>
        FolderScanner.FindLaunchTarget(game.InstallFolder)
        ?? LaunchTarget.Link("itch://install?game_id=", game.StoreGameId, "&launch");

    public LaunchTarget? GetInstallTarget(Game game) =>
        LaunchTarget.Link("itch://install?game_id=", game.StoreGameId);

    private static FoundGame ReadGame(IReadOnlyDictionary<string, string> row) => new()
    {
        StoreGameId = row["id"],
        Name = row["title"],
        IsInstalled = true,
        InstallFolder = Path.GetFullPath(row["folder"]),
        Artwork = Artwork.None with { Cover = row["cover"] is { Length: > 0 } cover ? cover : null },
        Played = TimeSpan.FromSeconds(double.Parse(row["seconds"], CultureInfo.InvariantCulture)),
        LastPlayed = DateTimeOffset.TryParse(row["last"], CultureInfo.InvariantCulture, out var last) ? last : null,
    };
}
