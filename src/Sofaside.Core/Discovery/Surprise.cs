using Sofaside.Core.Games;

namespace Sofaside.Core.Discovery;

/// <summary>Picks a random game, rather one that hasn't had its chance yet.</summary>
public static class Surprise
{
    private static readonly TimeSpan Explored = TimeSpan.FromHours(1);

    /// <returns>Null for an empty library.</returns>
    public static Game? Choose(IReadOnlyList<LibraryEntry> library, Random random)
    {
        var games = library.Where(entry => !entry.Game.IsSoftware).ToList();
        var unexplored = games.Where(entry => entry.Played < Explored).ToList();
        var pool = unexplored.Count > 0 ? unexplored : games;
        return pool.Count > 0 ? pool[random.Next(pool.Count)].Game : null;
    }
}
