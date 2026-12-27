using System.Globalization;
using System.Text.Json;
using Alcove.Core.Games;
using Alcove.Core.Stores;
using Alcove.Core.Text;

namespace Alcove.Stores.PlayniteImport;

/// <summary>
/// Reads the library file that the Shelf add-on for Playnite writes, plus the order and hours the first version of
/// Shelf saved next to it. Used once, to move in.
/// </summary>
public sealed class PlayniteReader(string folder)
{
    private static readonly Dictionary<string, StoreId> StoreNames = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Steam"] = StoreId.Steam,
        ["Epic"] = StoreId.Epic,
        ["GOG"] = StoreId.Gog,
        ["Ubisoft Connect"] = StoreId.Ubisoft,
        ["Battle.net"] = StoreId.BattleNet,
        ["Playnite"] = StoreId.Manual,
    };

    private string LibraryPath => Path.Combine(folder, "library.json");

    private string StatePath => Path.Combine(folder, "state.json");

    public bool Exists => File.Exists(LibraryPath);

    public PlayniteLibrary Read()
    {
        using var library = JsonDocument.Parse(File.ReadAllText(LibraryPath));
        using var state = JsonDocument.Parse(File.Exists(StatePath) ? File.ReadAllText(StatePath) : "{}");

        var scans = library.RootElement.Items("games")
            .Where(game => StoreNames.ContainsKey(game.Text("library") ?? "") && game.Text("name") is not null)
            .GroupBy(game => StoreNames[game.Text("library")!], game => ReadGame(game, state.RootElement))
            .Select(games => new StoreScan(games.Key, games.ToList(), ListsAllInstalled: false))
            .ToList();

        return new PlayniteLibrary(scans, ReadStoreOrder(state.RootElement), ReadGameOrder(state.RootElement));
    }

    private static FoundGame ReadGame(JsonElement game, JsonElement state)
    {
        var id = game.GetProperty("id").GetGuid();
        return new FoundGame
        {
            Id = id,
            StoreGameId = game.Text("gameId") ?? id.ToString(),
            Name = game.Text("name")!,
            IsInstalled = game.Flag("installed"),
            InstallFolder = game.Text("dir"),
            Launch = ReadLaunch(game),
            Played = LongestKnownTime(game, id, state),
            LastPlayed = ReadMoment(game.Text("last")),
            IsFavourite = game.Flag("favorite"),
            IsHidden = game.Flag("hidden"),
            Artwork = new Artwork(game.Text("cover"), game.Text("background")),
            Details = new GameDetails
            {
                Description = game.Text("description"),
                Released = ReadDate(game.Text("released")),
                Genres = game.Texts("genres"),
                Developers = game.Texts("developers"),
                Publishers = game.Texts("publishers"),
                Series = game.Texts("series"),
                CriticScore = (int?)game.Number("critic"),
                CommunityScore = (int?)game.Number("community"),
            },
        };
    }

    private static LaunchTarget? ReadLaunch(JsonElement game) =>
        game.TryGetProperty("run", out var run) && run.ValueKind == JsonValueKind.Object && run.Text("path") is { } path
            ? new LaunchTarget(path, run.Text("args"), run.Text("dir"))
            : null;

    /// <summary>The first Shelf counted hours too, on top of Playnite's.</summary>
    private static TimeSpan LongestKnownTime(JsonElement game, Guid id, JsonElement state)
    {
        var fromPlaynite = game.Number("playtime") ?? 0;
        var fromShelf = state.TryGetProperty("Hours", out var hours)
            && hours.TryGetProperty(id.ToString(), out var entry)
            ? (entry.Number("Base") ?? 0) + (entry.Number("Own") ?? 0)
            : 0;
        return TimeSpan.FromSeconds(Math.Max(fromPlaynite, fromShelf));
    }

    private static DateOnly? ReadDate(string? text) =>
        DateOnly.TryParse(text, CultureInfo.InvariantCulture, out var date) ? date : null;

    private static DateTimeOffset? ReadMoment(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeLocal, out var moment)
            ? moment
            : null;

    private static List<StoreId> ReadStoreOrder(JsonElement state) => state.Texts("Platforms")
        .Where(StoreNames.ContainsKey)
        .Select(name => StoreNames[name])
        .ToList();

    private static Dictionary<StoreId, IReadOnlyList<Guid>> ReadGameOrder(JsonElement state) =>
        state.TryGetProperty("Order", out var order) && order.ValueKind == JsonValueKind.Object
            ? order.EnumerateObject()
                .Where(store => StoreNames.ContainsKey(store.Name))
                .ToDictionary(
                    store => StoreNames[store.Name],
                    store => (IReadOnlyList<Guid>)store.Value.EnumerateArray().Select(id => id.GetGuid()).ToList())
            : [];
}
