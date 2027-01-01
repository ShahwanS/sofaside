using Sofaside.Core.Hours;

namespace Sofaside.Core.Games;

/// <summary>Saves what the library knows. Written by the app only; the hours helper has its own part.</summary>
public interface ILibraryStorage
{
    IReadOnlyList<Game> LoadGames();
    IReadOnlyDictionary<Guid, HoursLedger> LoadLedgers();
    IReadOnlyList<StoreId> LoadStoreOrder();
    IReadOnlyDictionary<StoreId, IReadOnlyList<Guid>> LoadGameOrder();

    /// <summary>
    /// Saves games and hours that changed. Together, so a crash can't leave one without the other.
    /// </summary>
    void Save(IReadOnlyCollection<Game> games, IReadOnlyDictionary<Guid, HoursLedger> ledgers);

    void SaveStoreOrder(IReadOnlyList<StoreId> order);
    void SaveGameOrder(StoreId store, IReadOnlyList<Guid> order);
}
