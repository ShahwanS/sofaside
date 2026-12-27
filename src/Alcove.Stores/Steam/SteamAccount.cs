using System.Globalization;

namespace Alcove.Stores.Steam;

/// <summary>Knows which Steam account signed in last on this PC.</summary>
internal static class SteamAccount
{
    /// <summary>The difference between a public Steam id and the account number used for folder names.</summary>
    private const long AccountIdOffset = 76561197960265728;

    /// <summary>The public Steam id, or null when nobody ever signed in.</summary>
    public static long? FindLatest(string steamFolder)
    {
        var path = Path.Combine(steamFolder, "config", "loginusers.vdf");
        var users = File.Exists(path) ? ValveData.Parse(File.ReadAllText(path)).Find("users")?.Children : null;
        var latest = users?
            .OrderByDescending(user => user.Value.Number("MostRecent"))
            .ThenByDescending(user => user.Value.Number("Timestamp"))
            .Select(user => user.Key)
            .FirstOrDefault();
        return long.TryParse(latest, out var steamId) ? steamId : null;
    }

    public static string FolderName(long steamId) =>
        (steamId - AccountIdOffset).ToString(CultureInfo.InvariantCulture);
}
