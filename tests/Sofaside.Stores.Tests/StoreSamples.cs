using Sofaside.Core.Games;
using Sofaside.Core.Stores;
using Sofaside.Stores.Reading;

namespace Sofaside.Stores.Tests;

/// <summary>Short ways to write what the tests of all stores need.</summary>
internal static class StoreSamples
{
    public static RegistryRecord Record(string name, params (string Key, string Value)[] values) =>
        new(name, values.ToDictionary(value => value.Key, value => value.Value, StringComparer.OrdinalIgnoreCase));

    public static StoreScan Scan(IGameStore store) => store.Scan(CancellationToken.None)!;

    public static Game InstalledIn(string folder, StoreId store, string id) => new()
    {
        Id = Guid.NewGuid(),
        Store = store,
        StoreGameId = id,
        Name = "Game",
        IsInstalled = true,
        InstallFolder = folder,
    };
}
