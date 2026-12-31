using System.IO;
using Sofaside.App.Startup;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Infrastructure;
using Sofaside.Stores.Manual;

namespace Sofaside.App.Adding;

/// <summary>Games that no store knows, and that aren't in the library yet.</summary>
internal sealed class NewGames(AppServices services, LogFile log)
{
    /// <summary>Steam's spelling of a title, so each folder is looked up only once.</summary>
    private readonly Dictionary<string, string?> _titles = [];

    public IReadOnlyList<FolderGame> Found { get; private set; } = [];

    /// <summary>Only what is surely a game: other programs shouldn't ask for attention.</summary>
    public int Count => Found.Count(game => game.LooksLikeGame);

    /// <returns>True when there are games that weren't there at the last look.</returns>
    public async Task<bool> RefreshAsync(CancellationToken cancellation)
    {
        var before = Found.Select(game => game.Folder).ToHashSet();
        var roots = services.Settings.GameFolders;
        var known = services.Library.Entries.Select(entry => entry.Game)
            .Concat(services.Library.HiddenGames)
            .Select(GameFolders.FolderOf)
            .OfType<string>()
            .Concat(services.Settings.IgnoredFolders)
            .ToList();
        try
        {
            var found = await Task.Run(() => Find(roots, known, cancellation), cancellation);
            Found = await NameLikeSteamAsync(found, cancellation);
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            log.Write("Couldn't look for new games", problem);
        }

        return Found.Any(game => game.LooksLikeGame && !before.Contains(game.Folder));
    }

    /// <summary>In the folders the user chose, and among the programs Windows says are installed.</summary>
    private List<FolderGame> Find(
        IReadOnlyList<string> roots,
        IReadOnlyCollection<string> known,
        CancellationToken cancellation)
    {
        var inFolders = FolderScanner.Find(roots, known, cancellation);
        var seen = known.Concat(inFolders.Select(game => game.Folder)).ToList();
        return [.. inFolders, .. InstalledGames.Find(services.InstalledPrograms(), seen, cancellation)];
    }

    private async Task<IReadOnlyList<FolderGame>> NameLikeSteamAsync(
        IReadOnlyList<FolderGame> found,
        CancellationToken cancellation)
    {
        var named = new List<FolderGame>();
        foreach (var game in found)
        {
            if (game.LooksLikeGame && services.Settings.LookUpGamesOnline && !_titles.ContainsKey(game.Name))
            {
                _titles[game.Name] = await services.Facts.FindTitleAsync(game.Name, cancellation);
            }

            named.Add(game with { Name = _titles.GetValueOrDefault(game.Name) ?? game.Name });
        }

        return named;
    }
}
