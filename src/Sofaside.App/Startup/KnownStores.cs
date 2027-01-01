using Sofaside.App.Playing;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure.Database;
using Sofaside.Stores.Amazon;
using Sofaside.Stores.BattleNet;
using Sofaside.Stores.Ea;
using Sofaside.Stores.Epic;
using Sofaside.Stores.Gog;
using Sofaside.Stores.Humble;
using Sofaside.Stores.Itch;
using Sofaside.Stores.Manual;
using Sofaside.Stores.Reading;
using Sofaside.Stores.Riot;
using Sofaside.Stores.Rockstar;
using Sofaside.Stores.Steam;
using Sofaside.Stores.Ubisoft;
using Sofaside.Stores.Xbox;

namespace Sofaside.App.Startup;

/// <summary>Every place Sofaside finds games in. A new store only has to be added here.</summary>
internal static class KnownStores
{
    /// <returns>
    /// Shops first, publishers' own launchers after them. When both report the same game, the first one keeps it.
    /// </returns>
    /// <param name="steam">Made elsewhere, because the Steam account uses it too.</param>
    /// <param name="versions">What the stores said about newer versions.</param>
    public static IReadOnlyList<IGameStore> Create(SteamStore steam, NewerVersions versions) =>
    [
        steam,
        new EpicStore(EpicStore.DefaultDataFolder, versions.For(StoreId.Epic)),
        new GogStore(GogStore.ReadRegistry, versions.For(StoreId.Gog)),
        new XboxStore(WindowsPackage.ReadAll, versions.For(StoreId.Xbox)),
        new AmazonStore(AmazonStore.DefaultDatabasePath, OtherDatabase.Read),
        new ItchStore(ItchStore.DefaultDatabasePath, OtherDatabase.Read, versions.For(StoreId.Itch)),
        new HumbleStore(HumbleStore.DefaultConfigPath),
        new UbisoftStore(
            UbisoftStore.ReadRegistry, RegistryRecord.InstalledPrograms, versions.For(StoreId.Ubisoft)),
        new EaStore(RegistryRecord.InstalledPrograms, versions.For(StoreId.Ea)),
        new BattleNetStore(RegistryRecord.InstalledPrograms, versions.For(StoreId.BattleNet)),
        new RiotStore(RegistryRecord.InstalledPrograms, RiotUpdates.OnThisPc(), versions.For(StoreId.Riot)),
        new RockstarStore(RegistryRecord.InstalledPrograms, versions.For(StoreId.Rockstar)),
        new ManualStore(),
    ];
}
