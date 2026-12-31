using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Playing;

/// <summary>
/// Which games are running. A game counts from the moment a program from its own folder runs, not when its store
/// opens.
/// </summary>
internal sealed class PlayingGames(Library library, Func<IReadOnlyList<RunningProgram>> listPrograms)
{
    private Dictionary<Guid, IReadOnlyList<RunningProgram>> _programs = [];
    private IReadOnlyList<LibraryEntry> _entries = [];
    private GameFolders _folders = new([]);

    public bool Any => _programs.Count > 0;

    public bool Contains(Guid id) => _programs.ContainsKey(id);

    /// <returns>True when a game started or stopped since the last look.</returns>
    public bool Refresh()
    {
        if (_entries != library.Entries)
        {
            _entries = library.Entries;
            _folders = new GameFolders(_entries.Select(entry => entry.Game));
        }

        var before = _programs;
        _programs = listPrograms()
            .Select(program => (Game: _folders.FindGame(program.Path), Program: program))
            .Where(found => found.Game is not null)
            .GroupBy(found => found.Game!.Value, found => found.Program)
            .ToDictionary(game => game.Key, IReadOnlyList<RunningProgram> (game) => game.ToList());
        return !_programs.Keys.ToHashSet().SetEquals(before.Keys);
    }
}
