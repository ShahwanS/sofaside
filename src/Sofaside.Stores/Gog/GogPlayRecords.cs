using System.Globalization;
using System.Text.Json;
using Sofaside.Core.Stores;
using Sofaside.Core.Text;

namespace Sofaside.Stores.Gog;

/// <summary>Reads the statistics from the user's profile on GOG's website.</summary>
internal static class GogPlayRecords
{
    public static Dictionary<string, PlayRecord> Read(IEnumerable<JsonElement> pages, string accountId)
    {
        var records = new Dictionary<string, PlayRecord>();
        foreach (var item in pages.SelectMany(Items))
        {
            // Games that were never played have an empty list here instead of an object.
            if (item.TryGetProperty("game", out var game) && game.Text("id") is { } id
                && item.TryGetProperty("stats", out var stats) && stats.ValueKind == JsonValueKind.Object
                && stats.TryGetProperty(accountId, out var own) && own.Number("playtime") is { } minutes)
            {
                records[id] = new PlayRecord(TimeSpan.FromMinutes(minutes), ReadTime(own.Text("lastSession")));
            }
        }

        return records;
    }

    private static IEnumerable<JsonElement> Items(JsonElement page) =>
        page.TryGetProperty("_embedded", out var content) ? content.Items("items") : [];

    private static DateTimeOffset? ReadTime(string? text) =>
        DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var time)
            ? time
            : null;
}
