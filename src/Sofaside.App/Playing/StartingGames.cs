using Sofaside.Core.Stores;

namespace Sofaside.App.Playing;

/// <summary>
/// Games between the press of Play and the moment they run. That can take long, because a store first installs an
/// update, and some stores then have to be asked again.
/// </summary>
internal sealed class StartingGames(TimeProvider clock)
{
    /// <summary>How long to wait if no game appears. Steam may have to start and sign in first.</summary>
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(90);

    /// <summary>The store knows about an update, but may want the user to sign in before it begins.</summary>
    private static readonly TimeSpan PatienceBeforeUpdate = TimeSpan.FromMinutes(10);

    /// <summary>After an update some stores open the game after all, so they get a moment to do it.</summary>
    private static readonly TimeSpan BeforeOpeningAgain = TimeSpan.FromSeconds(9);

    private readonly Dictionary<Guid, Start> _starts = [];

    public bool Any => _starts.Count > 0;

    public IReadOnlyList<Guid> Games => [.. _starts.Keys];

    public bool Contains(Guid id) => _starts.ContainsKey(id);

    /// <summary>True from the first sign of an update until the game was started again.</summary>
    public bool IsUpdating(Guid id) => _starts.TryGetValue(id, out var start) && start.IsUpdating;

    public void Begin(Guid id) => _starts[id] = new Start(clock.GetUtcNow() + Patience);

    public void Remove(Guid id) => _starts.Remove(id);

    /// <summary>Looks at how far one game is. Call it every few seconds.</summary>
    /// <param name="id">The game.</param>
    /// <param name="work">What its store is doing with its files.</param>
    /// <param name="opensAfterUpdate">Whether the store starts the game by itself after an update.</param>
    /// <returns>True when the game has to be started again now.</returns>
    public bool Follow(Guid id, InstallProgress? work, bool opensAfterUpdate)
    {
        var now = clock.GetUtcNow();
        var start = _starts[id];
        switch (work?.Kind)
        {
            case InstallKind.Update:
                _starts[id] = new Start(now + Patience, IsUpdating: true);
                return false;
            case InstallKind.UpdateNeeded when !opensAfterUpdate:
                var givesUpAt = start.IsWaiting ? start.GivesUpAt : now + PatienceBeforeUpdate;
                _starts[id] = new Start(givesUpAt, IsUpdating: true, IsWaiting: true);
                break;
            case null when start.IsUpdating && opensAfterUpdate:
                _starts[id] = new Start(now + Patience);
                break;
            case null when start is { IsUpdating: true, OpensAgainAt: null }:
                _starts[id] = new Start(now + Patience, IsUpdating: true, OpensAgainAt: now + BeforeOpeningAgain);
                break;
            case null when start.OpensAgainAt <= now:
                Begin(id);
                return true;
        }

        if (_starts[id].GivesUpAt < now)
        {
            _starts.Remove(id);
        }

        return false;
    }

    private sealed record Start(
        DateTimeOffset GivesUpAt, bool IsUpdating = false, bool IsWaiting = false, DateTimeOffset? OpensAgainAt = null);
}
