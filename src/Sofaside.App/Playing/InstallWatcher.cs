using System.IO;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.App.Playing;

internal enum InstallChange
{
    None,
    Progress,

    /// <summary>An install began or ended, so the library has to be read again.</summary>
    Games,
}

/// <summary>Follows the installs that stores report.</summary>
internal sealed class InstallWatcher(IReadOnlyList<IReportsInstalls> stores)
{
    private Dictionary<(StoreId Store, string Id), InstallProgress>? _installs;
    private bool _isLooking;

    public InstallProgress? Find(Game game) => _installs?.GetValueOrDefault((game.Store, game.StoreGameId));

    /// <returns>What changed since the last look. Nothing while an earlier look is still going on.</returns>
    public async Task<InstallChange> RefreshAsync()
    {
        if (_isLooking)
        {
            return InstallChange.None;
        }

        _isLooking = true;
        Dictionary<(StoreId, string), InstallProgress> now;
        try
        {
            now = await Task.Run(() => stores
                .SelectMany(store => store.FindInstalls().Select(install => (store.Id, install)))
                .DistinctBy(found => (found.Id, found.install.StoreGameId))
                .ToDictionary(found => (found.Id, found.install.StoreGameId), found => found.install));
        }
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException)
        {
            // The store is writing the file at this moment. The next look is seconds away.
            return InstallChange.None;
        }
        finally
        {
            _isLooking = false;
        }

        var before = _installs;
        _installs = now;
        return before switch
        {
            null when now.Count == 0 => InstallChange.None,
            null => InstallChange.Progress,
            _ when !now.Keys.ToHashSet().SetEquals(before.Keys) => InstallChange.Games,
            _ when now.Any(install => before[install.Key] != install.Value) => InstallChange.Progress,
            _ => InstallChange.None,
        };
    }
}
