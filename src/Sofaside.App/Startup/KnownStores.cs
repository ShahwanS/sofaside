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
    public static IReadOnlyList<IGameStore> Create(SteamStore steam) =>
    [
        steam,
        new EpicStore(EpicStore.DefaultDataFolder),
        new GogStore(GogStore.ReadRegistry),
        new XboxStore(WindowsPackage.ReadAll),
        new AmazonStore(AmazonStore.DefaultDatabasePath, OtherDatabase.Read),
        new ItchStore(ItchStore.DefaultDatabasePath, OtherDatabase.Read),
        new HumbleStore(HumbleStore.DefaultConfigPath),
        new UbisoftStore(UbisoftStore.ReadRegistry, RegistryRecord.InstalledPrograms),
        new EaStore(RegistryRecord.InstalledPrograms),
        new BattleNetStore(RegistryRecord.InstalledPrograms),
        new RiotStore(RegistryRecord.InstalledPrograms, RiotUpdates.OnThisPc()),
        new RockstarStore(RegistryRecord.InstalledPrograms),
        new ManualStore(),
    ];
}
