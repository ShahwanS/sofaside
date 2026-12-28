using Alcove.Core.Stores;
using Alcove.Infrastructure.Database;
using Alcove.Stores.Amazon;
using Alcove.Stores.BattleNet;
using Alcove.Stores.Ea;
using Alcove.Stores.Epic;
using Alcove.Stores.Gog;
using Alcove.Stores.Humble;
using Alcove.Stores.Itch;
using Alcove.Stores.Manual;
using Alcove.Stores.Reading;
using Alcove.Stores.Riot;
using Alcove.Stores.Rockstar;
using Alcove.Stores.Steam;
using Alcove.Stores.Ubisoft;
using Alcove.Stores.Xbox;

namespace Alcove.App.Startup;

/// <summary>Every place Alcove finds games in. A new store only has to be added here.</summary>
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
        new RiotStore(RegistryRecord.InstalledPrograms),
        new RockstarStore(RegistryRecord.InstalledPrograms),
        new ManualStore(),
    ];
}
