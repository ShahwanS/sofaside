using Alcove.Core.Games;
using Alcove.Core.Hours;
using Alcove.Core.Recaps;

namespace Alcove.Core.Tests;

/// <summary>Storage that forgets everything when the test ends.</summary>
internal sealed class InMemoryStorage : ILibraryStorage, ISessionLog, IYearMarks
{
    private readonly Dictionary<StoreId, IReadOnlyList<Guid>> _gameOrder = [];
    private readonly Dictionary<Guid, PlaySession> _sessions = [];
    private readonly Dictionary<int, IReadOnlyDictionary<Guid, TimeSpan>> _years = [];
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

    public IReadOnlyList<PlaySession> LoadSessions(DateTimeOffset from, DateTimeOffset until) =>
        _sessions.Values.Where(s => s.StartedAt >= from && s.StartedAt < until).ToList();

    public IReadOnlyDictionary<Guid, TimeSpan>? Load(int year) => _years.GetValueOrDefault(year);

    public void Save(int year, IReadOnlyDictionary<Guid, TimeSpan> hours) => _years.Add(year, hours);
}
