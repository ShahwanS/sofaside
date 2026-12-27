using System.Globalization;
using Alcove.Core.Stores;

namespace Alcove.Stores.Steam;

/// <summary>
/// Steam's own play time for the account that signed in last. The Steam client keeps a copy on this PC and updates it,
/// so no sign-in or web request is needed.
/// </summary>
internal sealed class SteamPlayRecords(string steamFolder)
{
    /// <summary>The difference between a public Steam id and the account number used for folder names.</summary>
    private const long AccountIdOffset = 76561197960265728;

    public IReadOnlyDictionary<string, PlayRecord> Read()
    {
        if (CurrentAccount() is not { } account)
        {
            return new Dictionary<string, PlayRecord>();
        }

        var path = Path.Combine(steamFolder, "userdata", account, "config", "localconfig.vdf");
        if (!File.Exists(path))
        {
            return new Dictionary<string, PlayRecord>();
        }

        var apps = ValveData.Parse(File.ReadAllText(path))
            .Find("UserLocalConfigStore", "Software", "Valve", "Steam", "apps");
        return (apps?.Children ?? new Dictionary<string, ValveData>())
            .Where(app => app.Value.Number("Playtime") > 0 || app.Value.Number("LastPlayed") > 0)
            .ToDictionary(app => app.Key, app => ToRecord(app.Value));
    }

    private static PlayRecord ToRecord(ValveData app)
    {
        var lastPlayed = app.Number("LastPlayed");
        return new PlayRecord(
            TimeSpan.FromMinutes(app.Number("Playtime")),
            lastPlayed > 0 ? DateTimeOffset.FromUnixTimeSeconds(lastPlayed) : null);
    }

    private string? CurrentAccount()
    {
        var path = Path.Combine(steamFolder, "config", "loginusers.vdf");
        var users = File.Exists(path) ? ValveData.Parse(File.ReadAllText(path)).Find("users")?.Children : null;
        var latest = users?
            .OrderByDescending(user => user.Value.Number("MostRecent"))
            .ThenByDescending(user => user.Value.Number("Timestamp"))
            .Select(user => user.Key)
            .FirstOrDefault();
        return long.TryParse(latest, out var steamId)
            ? (steamId - AccountIdOffset).ToString(CultureInfo.InvariantCulture)
            : null;
    }
}
