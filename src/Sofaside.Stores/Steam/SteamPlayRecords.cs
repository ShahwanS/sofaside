using Sofaside.Core.Stores;

namespace Sofaside.Stores.Steam;

/// <summary>
/// Steam's own play time for the account that signed in last. The Steam client keeps a copy on this PC and updates it,
/// so no sign-in or web request is needed.
/// </summary>
internal sealed class SteamPlayRecords(string steamFolder)
{
    public IReadOnlyDictionary<string, PlayRecord> Read()
    {
        if (SteamUsers.FindLatest(steamFolder) is not { } account)
        {
            return new Dictionary<string, PlayRecord>();
        }

        var path = Path.Combine(steamFolder, "userdata", SteamUsers.FolderName(account), "config", "localconfig.vdf");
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
}
