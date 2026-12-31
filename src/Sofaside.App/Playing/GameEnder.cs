using Sofaside.Core.Games;
using Sofaside.Infrastructure;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Playing;

/// <summary>
/// Ends a game that is running. It is asked to close first, so it has a chance to save, and only forced when that
/// doesn't work.
/// </summary>
internal sealed class GameEnder(PlayingGames playing, LogFile log)
{
    private readonly HashSet<Guid> _ending = [];

    /// <summary>Tests replace these, because they must not close anything.</summary>
    public Func<int, bool> Ask { get; init; } = ProgramCloser.Ask;

    public Func<int, bool> Force { get; init; } = ProgramCloser.Force;

    /// <summary>How long the game may take to close by itself.</summary>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(10);

    public TimeSpan PatienceAfterForce { get; init; } = TimeSpan.FromSeconds(3);

    public bool IsEnding(Guid id) => _ending.Contains(id);

    /// <returns>False when Windows or the game's protection didn't allow it.</returns>
    public async Task<bool> EndAsync(Game game)
    {
        if (!_ending.Add(game.Id))
        {
            return true;
        }

        try
        {
            var wasAsked = false;
            foreach (var program in FindPrograms(game))
            {
                wasAsked |= Ask(program.Id);
            }

            if (wasAsked && await IsGoneAsync(game, Patience))
            {
                return true;
            }

            foreach (var program in FindPrograms(game).Where(program => !Force(program.Id)))
            {
                log.Write($"Wasn't allowed to end {program.Path}");
            }

            return await IsGoneAsync(game, PatienceAfterForce);
        }
        finally
        {
            _ending.Remove(game.Id);
        }
    }

    /// <summary>Looks anew each time: Windows gives the number of a closed program to the next one.</summary>
    private IReadOnlyList<RunningProgram> FindPrograms(Game game)
    {
        playing.Look();
        return playing.ProgramsOf(game.Id);
    }

    private async Task<bool> IsGoneAsync(Game game, TimeSpan patience)
    {
        var pause = TimeSpan.FromMilliseconds(250);
        for (var waited = TimeSpan.Zero; FindPrograms(game).Count > 0; waited += pause)
        {
            if (waited >= patience)
            {
                return false;
            }

            await Task.Delay(pause);
        }

        return true;
    }
}
