using Alcove.Core.Games;
using Alcove.Core.Hours;

namespace Alcove.Core.Recaps;

/// <summary>Writes the hours down each January and looks back with them.</summary>
public sealed class YearBook(IYearMarks marks, ISessionLog sessions)
{
    /// <summary>
    /// Later than January says too little about the year, so then it stays empty. Call this before the stores are
    /// read again: they may already know about hours in the new year.
    /// </summary>
    public void WriteDown(IReadOnlyList<LibraryEntry> library, DateTimeOffset now)
    {
        if (now.Month != 1 || library.Count == 0 || marks.Load(now.Year) is not null)
        {
            return;
        }

        var already = sessions.LoadSessions(StartOf(now.Year), now).ToLookup(session => session.GameId);
        marks.Save(now.Year, library.ToDictionary(
            entry => entry.Game.Id,
            entry => entry.Played - TimeSpan.FromSeconds(already[entry.Game.Id].Sum(s => s.Played.TotalSeconds))));
    }

    public YearRecap LookBack(int year, IReadOnlyList<LibraryEntry> library) => YearRecap.Build(
        year,
        library,
        marks.Load(year),
        marks.Load(year + 1),
        sessions.LoadSessions(StartOf(year), StartOf(year + 1)));

    private static DateTimeOffset StartOf(int year) => new(new DateTime(year, 1, 1, 0, 0, 0, DateTimeKind.Local));
}
