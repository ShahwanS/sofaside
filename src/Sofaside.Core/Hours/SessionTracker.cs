namespace Sofaside.Core.Hours;

/// <summary>What changed at one check: which games are running, and the sessions worth storing.</summary>
public sealed record TrackerUpdate(
    IReadOnlySet<Guid> Playing,
    IReadOnlyList<PlaySession> Sessions,
    bool StartedOrStopped);

/// <summary>
/// Turns repeated looks at the running programs into play sessions. Holds no clock and touches no files:
/// the caller supplies the time and the program list, and stores the result.
/// </summary>
public sealed class SessionTracker(GameFolders folders)
{
    /// <summary>A longer gap between checks means the PC slept, which isn't play time.</summary>
    private static readonly TimeSpan LongestGap = TimeSpan.FromSeconds(30);

    /// <summary>Time a game gets to hand over from its launcher before the session ends.</summary>
    private static readonly TimeSpan HandoverGrace = TimeSpan.FromSeconds(20);

    private static readonly TimeSpan ShortestSession = TimeSpan.FromMinutes(1);

    private readonly Dictionary<Guid, PlaySession> _running = [];
    private GameFolders _folders = folders;
    private DateTimeOffset? _lastCheck;

    public void UseFolders(GameFolders folders) => _folders = folders;

    public TrackerUpdate Check(DateTimeOffset now, IEnumerable<string> runningPrograms)
    {
        var elapsed = ElapsedSinceLastCheck(now);
        var seen = runningPrograms.Select(_folders.FindGame).OfType<Guid>().ToHashSet();

        var started = ContinueOrStart(seen, now, elapsed);
        var ended = EndSessionsNotSeenSince(now - HandoverGrace, seen);

        var worthStoring = _running.Values.Concat(ended).Where(session => session.Played >= ShortestSession).ToList();
        return new TrackerUpdate(_running.Keys.ToHashSet(), worthStoring, started || ended.Count > 0);
    }

    private TimeSpan ElapsedSinceLastCheck(DateTimeOffset now)
    {
        var elapsed = _lastCheck is { } last ? now - last : TimeSpan.Zero;
        _lastCheck = now;
        return elapsed < TimeSpan.Zero || elapsed > LongestGap ? TimeSpan.Zero : elapsed;
    }

    private bool ContinueOrStart(IEnumerable<Guid> seen, DateTimeOffset now, TimeSpan elapsed)
    {
        var anyStarted = false;
        foreach (var gameId in seen)
        {
            if (_running.TryGetValue(gameId, out var session))
            {
                _running[gameId] = session with { EndedAt = now, Played = session.Played + elapsed };
                continue;
            }

            _running[gameId] = new PlaySession(Guid.NewGuid(), gameId, now, now, TimeSpan.Zero);
            anyStarted = true;
        }

        return anyStarted;
    }

    private List<PlaySession> EndSessionsNotSeenSince(DateTimeOffset cutoff, HashSet<Guid> seen)
    {
        var ended = _running.Values
            .Where(session => !seen.Contains(session.GameId) && session.EndedAt <= cutoff)
            .ToList();
        ended.ForEach(session => _running.Remove(session.GameId));
        return ended;
    }
}
