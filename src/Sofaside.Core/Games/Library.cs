using Sofaside.Core.Hours;
using Sofaside.Core.Ordering;
using Sofaside.Core.Stores;

namespace Sofaside.Core.Games;

/// <summary>
/// The user's games. Takes in what stores report, keeps the user's own choices, and saves every change.
/// Not thread safe: use it from one thread.
/// </summary>
public sealed class Library
{
    private readonly ILibraryStorage _storage;
    private readonly ISessionLog _sessions;
    private readonly Dictionary<Guid, Game> _games;
    private readonly Dictionary<Guid, HoursLedger> _ledgers;
    private readonly Dictionary<Guid, Game> _savedGames;
    private readonly Dictionary<Guid, HoursLedger> _savedLedgers;
    private readonly Dictionary<StoreId, IReadOnlyList<Guid>> _gameOrder;
    private IReadOnlyList<StoreId> _storeOrder;
    private IReadOnlyDictionary<Guid, CountedTime> _counted;

    public Library(ILibraryStorage storage, ISessionLog sessions)
    {
        _storage = storage;
        _sessions = sessions;
        _games = storage.LoadGames().ToDictionary(game => game.Id);
        _ledgers = new Dictionary<Guid, HoursLedger>(storage.LoadLedgers());
        _savedGames = new Dictionary<Guid, Game>(_games);
        _savedLedgers = new Dictionary<Guid, HoursLedger>(_ledgers);
        _gameOrder = new Dictionary<StoreId, IReadOnlyList<Guid>>(storage.LoadGameOrder());
        _storeOrder = storage.LoadStoreOrder();
        _counted = sessions.LoadCountedTime();
        Entries = BuildEntries();
    }

    /// <summary>Every game that isn't hidden. Replaced as a whole on each change.</summary>
    public IReadOnlyList<LibraryEntry> Entries { get; private set; }

    public IReadOnlyList<Game> HiddenGames => _games.Values.Where(game => game.IsHidden).ToList();

    public LibraryEntry? Find(Guid id) => _games.TryGetValue(id, out var game) ? ToEntry(game) : null;

    /// <summary>Takes in one store's report. Order, favourites and hidden games are never touched by it.</summary>
    public void Apply(StoreScan scan)
    {
        var known = _games.Values
            .Where(game => game.Store == scan.Store)
            .ToDictionary(game => game.StoreGameId, StringComparer.OrdinalIgnoreCase);
        var reported = new HashSet<Guid>();

        foreach (var found in scan.Games)
        {
            var game = known.TryGetValue(found.StoreGameId, out var existing)
                ? Refresh(existing, found)
                : Create(scan.Store, found);
            known[found.StoreGameId] = game;
            _games[game.Id] = game;
            reported.Add(game.Id);
            TakeInHours(game.Id, found.Played);
        }

        foreach (var (storeGameId, record) in scan.PlayRecords)
        {
            if (known.TryGetValue(storeGameId, out var game))
            {
                TakeInHours(game.Id, record.Played);
                _games[game.Id] = game with { LastPlayedInStore = Later(game.LastPlayedInStore, record.LastPlayed) };
            }
        }

        if (scan.ListsAllInstalled)
        {
            foreach (var id in known.Values.Where(game => game.IsInstalled).Select(game => game.Id).Except(reported))
            {
                _games[id] = _games[id] with { IsInstalled = false, InstallFolder = null };
            }
        }

        SaveAndRebuild();
    }

    /// <summary>Changes one game, for example to make it a favourite.</summary>
    public void Update(Guid id, Func<Game, Game> change)
    {
        _games[id] = change(_games[id]);
        SaveAndRebuild();
    }

    /// <summary>For hours from before Sofaside. What is played from now on is added.</summary>
    public void SetPlayed(Guid id, TimeSpan played)
    {
        _ledgers[id] = _ledgers.GetValueOrDefault(id, HoursLedger.Empty) with
        {
            Baseline = played,
            CountedAtBaseline = CountedFor(id),
        };
        SaveAndRebuild();
    }

    /// <summary>Picks up hours the helper counted since the last look.</summary>
    public void RefreshHours()
    {
        _counted = _sessions.LoadCountedTime();
        Entries = BuildEntries();
    }

    /// <summary>The stores that have games, in the user's order.</summary>
    public IReadOnlyList<StoreId> Stores()
    {
        var sizes = Entries.GroupBy(entry => entry.Game.Store).ToDictionary(group => group.Key, group => group.Count());
        return ManualOrder.Sort(
            sizes.Keys,
            store => store,
            _storeOrder,
            stores => stores.OrderByDescending(store => sizes[store]));
    }

    /// <summary>The user's collections, by name.</summary>
    public IReadOnlyList<string> Collections() => Entries
        .SelectMany(entry => entry.Game.Collections)
        .Distinct()
        .Order(StringComparer.CurrentCultureIgnoreCase)
        .ToList();

    public IReadOnlyList<LibraryEntry> InOrder(StoreId store, LibrarySort sort)
    {
        var entries = Entries.Where(entry => entry.Game.Store == store);
        return sort switch
        {
            LibrarySort.MostPlayed => ThenByName(entries.OrderByDescending(entry => entry.Played)).ToList(),
            LibrarySort.Recent => ThenByName(entries.OrderByDescending(entry => entry.LastPlayed)).ToList(),
            LibrarySort.Name => ByName(entries).ToList(),
            _ => ManualOrder.Sort(entries, entry => entry.Game.Id, _gameOrder.GetValueOrDefault(store, []), ByName),
        };
    }

    public void SetStoreOrder(IReadOnlyList<StoreId> visible)
    {
        _storeOrder = ManualOrder.Merge(Stores(), visible);
        _storage.SaveStoreOrder(_storeOrder);
    }

    public void SetGameOrder(StoreId store, IReadOnlyList<Guid> visible)
    {
        var everything = InOrder(store, LibrarySort.MyOrder).Select(entry => entry.Game.Id).ToList();
        _gameOrder[store] = ManualOrder.Merge(everything, visible);
        _storage.SaveGameOrder(store, _gameOrder[store]);
    }

    /// <summary>
    /// Takes the order on the screen as the user's own, so that arranging one store doesn't shuffle the others. Stores
    /// that were arranged before keep that order.
    /// </summary>
    public void StartOwnOrder(LibrarySort shown)
    {
        foreach (var store in Stores().Where(store => _gameOrder.GetValueOrDefault(store, []).Count == 0).ToList())
        {
            SetGameOrder(store, InOrder(store, shown).Select(entry => entry.Game.Id).ToList());
        }
    }

    private static Game Create(StoreId store, FoundGame found) => new()
    {
        Id = Guid.NewGuid(),
        Store = store,
        StoreGameId = found.StoreGameId,
        Name = found.Name,
        IsInstalled = found.IsInstalled,
        InstallFolder = found.InstallFolder,
        Launch = found.Launch,
        Details = found.Details,
        Artwork = found.Artwork,
        LastPlayedInStore = found.LastPlayed,
        IsFavourite = found.IsFavourite,
        IsHidden = found.IsHidden,
    };

    private static Game Refresh(Game known, FoundGame found) => known with
    {
        IsInstalled = found.IsInstalled,
        InstallFolder = found.InstallFolder,
        Launch = known.Launch ?? found.Launch,
        Details = known.Details.FillFrom(found.Details),
        Artwork = known.Artwork.FillFrom(found.Artwork),
        LastPlayedInStore = Later(known.LastPlayedInStore, found.LastPlayed),
    };

    private static IOrderedEnumerable<LibraryEntry> ByName(IEnumerable<LibraryEntry> entries) =>
        entries.OrderBy(entry => entry.Game.Name, StringComparer.CurrentCultureIgnoreCase);

    private static IOrderedEnumerable<LibraryEntry> ThenByName(IOrderedEnumerable<LibraryEntry> entries) =>
        entries.ThenBy(entry => entry.Game.Name, StringComparer.CurrentCultureIgnoreCase);

    private static DateTimeOffset? Later(DateTimeOffset? a, DateTimeOffset? b) =>
        a is null || b > a ? b : a;

    private void TakeInHours(Guid id, TimeSpan? reported)
    {
        if (reported is { } hours)
        {
            _ledgers[id] = _ledgers.GetValueOrDefault(id, HoursLedger.Empty).Report(hours, CountedFor(id));
        }
    }

    private TimeSpan CountedFor(Guid id) => _counted.GetValueOrDefault(id)?.Played ?? TimeSpan.Zero;

    /// <summary>Most of the time a store reports what was known already, and then there is nothing to do.</summary>
    private void SaveAndRebuild()
    {
        var games = FindChanges(_games, _savedGames);
        var ledgers = FindChanges(_ledgers, _savedLedgers);
        if (games.Count == 0 && ledgers.Count == 0)
        {
            return;
        }

        _storage.Save(games.Values, ledgers);
        foreach (var (id, game) in games)
        {
            _savedGames[id] = game;
        }

        foreach (var (id, ledger) in ledgers)
        {
            _savedLedgers[id] = ledger;
        }

        Entries = BuildEntries();
    }

    private static Dictionary<Guid, T> FindChanges<T>(Dictionary<Guid, T> now, Dictionary<Guid, T> saved) =>
        now.Where(item => !saved.TryGetValue(item.Key, out var before) || !Equals(before, item.Value)).ToDictionary();

    private List<LibraryEntry> BuildEntries() =>
        _games.Values.Where(game => !game.IsHidden).Select(ToEntry).ToList();

    private LibraryEntry ToEntry(Game game) => new(
        game,
        _ledgers.GetValueOrDefault(game.Id, HoursLedger.Empty).Total(CountedFor(game.Id)),
        Later(game.LastPlayedInStore, _counted.GetValueOrDefault(game.Id)?.LastPlayed));
}
