using System.Text;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Epic;

/// <summary>
/// The launcher's cached catalogue: JSON wrapped in Base64. It isn't documented, so anything unexpected means
/// "no catalogue" and never an error. Installed games don't depend on it.
/// </summary>
internal static class EpicCatalogue
{
    public static IReadOnlyList<FoundGame> Read(string path)
    {
        if (!File.Exists(path))
        {
            return [];
        }

        try
        {
            var json = Encoding.UTF8.GetString(Convert.FromBase64String(File.ReadAllText(path)));
            using var document = JsonDocument.Parse(json);
            return document.RootElement.EnumerateArray()
                .Select(ReadGame)
                .OfType<FoundGame>()
                .DistinctBy(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }
        catch (Exception problem) when (problem is FormatException or JsonException or InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>One game, or null for add-ons, engines and other things Epic sells.</summary>
    public static FoundGame? ReadGame(JsonElement item) => IsGame(item) ? ToGame(item) : null;

    private static bool IsGame(JsonElement item)
    {
        var categories = item.Items("categories").Select(category => category.Text("path")).ToHashSet();
        var isAddOn = item.TryGetProperty("mainGameItem", out var mainGame) && mainGame.Text("id") is not null;
        return categories.Contains("games") && categories.Contains("applications") && !isAddOn;
    }

    private static FoundGame? ToGame(JsonElement item)
    {
        var id = item.Items("releaseInfo").Select(release => release.Text("appId")).OfType<string>().FirstOrDefault();
        if (id is null || item.Text("title") is not { } title)
        {
            return null;
        }

        var pictures = item.Items("keyImages").ToLookup(image => image.Text("type"), image => image.Text("url"));
        return new FoundGame
        {
            StoreGameId = id,
            Name = title,
            Artwork = new Artwork(
                Cover: pictures["DieselGameBoxTall"].FirstOrDefault(),
                Background: pictures["DieselGameBox"].FirstOrDefault(),
                Logo: pictures["DieselGameBoxLogo"].FirstOrDefault()),
            Details = new GameDetails { Developers = item.Text("developer") is { } developer ? [developer] : [] },
        };
    }
}
