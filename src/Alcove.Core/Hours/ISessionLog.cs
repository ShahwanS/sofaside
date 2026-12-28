namespace Alcove.Core.Hours;

/// <summary>Counted time per game, and when it was last played.</summary>
public sealed record CountedTime(TimeSpan Played, DateTimeOffset LastPlayed);

/// <summary>The play sessions. Written by the hours helper, read by the app.</summary>
public interface ISessionLog
{
    /// <summary>Adds sessions, or replaces the ones already stored under the same id.</summary>
    void Save(IReadOnlyCollection<PlaySession> sessions);

    /// <summary>Records which games are running. Goes stale by itself if the helper stops.</summary>
    void ReportPlaying(IReadOnlyCollection<Guid> gameIds, DateTimeOffset now);

    IReadOnlySet<Guid> LoadPlaying(DateTimeOffset now);
    IReadOnlyDictionary<Guid, CountedTime> LoadCountedTime();
    IReadOnlyList<PlaySession> LoadSessions(Guid gameId, DateTimeOffset since);

    /// <summary>Every game's sessions that started in a period.</summary>
    IReadOnlyList<PlaySession> LoadSessions(DateTimeOffset from, DateTimeOffset until);
}
