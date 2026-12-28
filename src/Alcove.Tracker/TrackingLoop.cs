using Alcove.Core.Games;
using Alcove.Core.Hours;
using Alcove.Infrastructure;
using Alcove.Infrastructure.Discord;
using Alcove.Infrastructure.Processes;
using Microsoft.Data.Sqlite;

namespace Alcove.Tracker;

/// <summary>Looks at the running programs every few seconds and stores the play sessions that follow from it.</summary>
internal sealed class TrackingLoop(
    ILibraryStorage library, ISessionLog sessions, PlayingStatus status, LogFile log)
{
    private static readonly TimeSpan BetweenChecks = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan BetweenSaves = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan BetweenLibraryReads = TimeSpan.FromMinutes(1);

    private readonly RunningPrograms _programs = new();
    private readonly SessionTracker _tracker = new(new GameFolders([]));
    private Dictionary<Guid, Game> _games = [];
    private DateTimeOffset _lastSave;
    private DateTimeOffset _lastLibraryRead;

    public void RunUntil(WaitHandle stop)
    {
        do
        {
            try
            {
                CheckOnce(DateTimeOffset.Now);
            }
            catch (Exception problem) when (problem is SqliteException or IOException)
            {
                // The next check tries again, and running sessions are still in memory.
                log.Write("A check failed", problem);
            }
        }
        while (!stop.WaitOne(BetweenChecks));

        sessions.ReportPlaying([], DateTimeOffset.Now);
    }

    private void CheckOnce(DateTimeOffset now)
    {
        if (now - _lastLibraryRead >= BetweenLibraryReads)
        {
            _games = library.LoadGames().ToDictionary(game => game.Id);
            _tracker.UseFolders(new GameFolders(_games.Values));
            _lastLibraryRead = now;
        }

        var update = _tracker.Check(now, _programs.List());
        var isTimeToSave = update.Playing.Count > 0 && now - _lastSave >= BetweenSaves;
        if (update.StartedOrStopped || isTimeToSave)
        {
            sessions.Save(update.Sessions);
            sessions.ReportPlaying(update.Playing, now);
            _lastSave = now;
            status.Update(update.Playing, _games, now);
        }
    }
}
