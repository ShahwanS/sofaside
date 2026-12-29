using Sofaside.Core.Games;
using Sofaside.Core.Hours;

namespace Sofaside.Core.Tests;

/// <summary>Storage that forgets everything when the test ends.</summary>
internal sealed class InMemoryStorage : ILibraryStorage, ISessionLog
{
    private readonly Dictionary<StoreId, IReadOnlyList<Guid>> _gameOrder = [];
    private readonly Dictionary<Guid, PlaySession> _sessions = [];
    private List<Game> _games = [];
    private Dictionary<Guid, HoursLedger> _ledgers = [];
    private IReadOnlyList<StoreId> _storeOrder = [];

    public IReadOnlyList<Game> LoadGames() => _games;

    public IReadOnlyDictionary<Guid, HoursLedger> LoadLedgers() => _ledgers;

    public IReadOnlyList<StoreId> LoadStoreOrder() => _storeOrder;

    public IReadOnlyDictionary<StoreId, IReadOnlyList<Guid>> LoadGameOrder() => _gameOrder;

    public void Save(IReadOnlyCollection<Game> games, IReadOnlyDictionary<Guid, HoursLedger> ledgers)
    {
        _games = [.. games];
        _ledgers = new Dictionary<Guid, HoursLedger>(ledgers);
    }

    public void SaveStoreOrder(IReadOnlyList<StoreId> order) => _storeOrder = order;

    public void SaveGameOrder(StoreId store, IReadOnlyList<Guid> order) => _gameOrder[store] = order;

    public void Save(IReadOnlyCollection<PlaySession> sessions)
    {
        foreach (var session in sessions)
        {
            _sessions[session.Id] = session;
        }
    }

    public void ReportPlaying(IReadOnlyCollection<Guid> gameIds, DateTimeOffset now)
    {
    }

    public IReadOnlySet<Guid> LoadPlaying(DateTimeOffset now) => new HashSet<Guid>();

    public IReadOnlyDictionary<Guid, CountedTime> LoadCountedTime() => _sessions.Values
        .GroupBy(session => session.GameId)
        .ToDictionary(
            group => group.Key,
            group => new CountedTime(
                TimeSpan.FromSeconds(group.Sum(s => s.Played.TotalSeconds)),
                group.Max(s => s.EndedAt)));

    public IReadOnlyList<PlaySession> LoadSessions(Guid gameId, DateTimeOffset since) =>
        _sessions.Values.Where(s => s.GameId == gameId && s.StartedAt >= since).ToList();
}
