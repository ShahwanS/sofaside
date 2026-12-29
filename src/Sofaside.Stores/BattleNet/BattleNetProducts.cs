namespace Sofaside.Stores.BattleNet;

/// <summary>
/// Battle.net gives each game two names: one in its uninstaller, one for starting it.
/// The pairs come from Playnite's Battle.net extension (MIT, © Josef Němec).
/// </summary>
internal static class BattleNetProducts
{
    private static readonly Dictionary<string, string> LaunchCodes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["wow"] = "WoW",
        ["diablo3"] = "D3",
        ["fen"] = "Fen",
        ["osi"] = "OSI",
        ["anbs"] = "ANBS",
        ["s1"] = "S1",
        ["s2"] = "S2",
        ["hs_beta"] = "WTCG",
        ["heroes"] = "Hero",
        ["prometheus"] = "Pro",
        ["w3"] = "W3",
        ["rtro"] = "RTRO",
        ["wlby"] = "WLBY",
        ["viper"] = "VIPR",
        ["odin"] = "ODIN",
        ["lazarus"] = "LAZR",
        ["zeus"] = "ZEUS",
        ["fore"] = "FORE",
        ["auks"] = "AUKS",
    };

    public static string? FindLaunchCode(string uninstallCode) => LaunchCodes.GetValueOrDefault(uninstallCode);
}
