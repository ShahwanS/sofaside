using System.Text.Json;
using System.Text.RegularExpressions;
using Sofaside.Core.Text;

namespace Sofaside.Infrastructure.Metadata;

/// <summary>
/// When a game last got an update, from what its makers write on Steam. For stores that don't tell anyone which version
/// is the newest, but sell the same game.
/// </summary>
public static partial class SteamPatchNotes
{
    private const string Address = "https://api.steampowered.com/ISteamNews/GetNewsForApp/v2/"
        + "?count=100&maxlength=1&feeds=steam_community_announcements&appid=";

    /// <param name="http">Asks Steam.</param>
    /// <param name="steamAppId">The game's number on Steam.</param>
    /// <param name="before">Leaves out newer ones. Some are written days before the update itself is out.</param>
    /// <param name="cancellation">Stops asking.</param>
    /// <returns>Null when there are none.</returns>
    public static async Task<DateTimeOffset?> FindNewestAsync(
        HttpClient http, int steamAppId, DateTimeOffset before, CancellationToken cancellation)
    {
        var json = await http.GetStringAsync($"{Address}{steamAppId}", cancellation).ConfigureAwait(false);
        using var answer = JsonDocument.Parse(json);
        return answer.RootElement.GetProperty("appnews").Items("newsitems")
            .Where(news => PatchNotes().IsMatch(news.Text("title") ?? ""))
            .Select(news => DateTimeOffset.FromUnixTimeSeconds((long)(news.Number("date") ?? 0)))
            .Where(written => written < before)
            .Select(written => (DateTimeOffset?)written)
            .Max();
    }

    /// <summary>Not Steam's own mark for them, which some put on any news.</summary>
    [GeneratedRegex(
        @"\b(patch notes|release notes|title update|game update \d|update #\d|version \d+\.\d)",
        RegexOptions.IgnoreCase)]
    private static partial Regex PatchNotes();
}
