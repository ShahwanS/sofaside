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
    private HashSet<Guid> _reported = [];

    public bool Any => _programs.Count > 0;

    public bool Contains(Guid id) => _programs.ContainsKey(id);

    /// <summary>The game's own programs, which never include its store.</summary>
    public IReadOnlyList<RunningProgram> ProgramsOf(Guid id) => _programs.GetValueOrDefault(id) ?? [];

    /// <summary>When its first program that still runs was started. Null when it isn't running.</summary>
    public DateTimeOffset? Since(Guid id) =>
        _programs.TryGetValue(id, out var programs) ? programs.Min(program => program.StartedAt) : null;

    /// <returns>True when a game started or stopped since the last time this was asked.</returns>
    public bool Refresh()
    {
        Look();
        var before = _reported;
        _reported = _programs.Keys.ToHashSet();
        return !_reported.SetEquals(before);
    }

    /// <summary>Reads what is running, without counting as the last look for <see cref="Refresh"/>.</summary>
    public void Look()
    {
        if (_entries != library.Entries)
        {
            _entries = library.Entries;
            _folders = new GameFolders(_entries.Select(entry => entry.Game));
        }

        _programs = listPrograms()
            .Select(program => (Game: _folders.FindGame(program.Path), Program: program))
            .Where(found => found.Game is not null)
            .GroupBy(found => found.Game!.Value, found => found.Program)
            .ToDictionary(game => game.Key, IReadOnlyList<RunningProgram> (game) => game.ToList());
    }
}
