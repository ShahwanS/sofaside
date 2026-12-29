using System.Globalization;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Manual;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Itch;

/// <summary>Reads the games the itch.io app installed. The app calls an installed game a cave.</summary>
public sealed class ItchStore(string databasePath, DatabaseReader read) : IGameStore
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
