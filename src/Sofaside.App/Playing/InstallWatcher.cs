using System.IO;
using System.Xml;
using Sofaside.Core.Games;
using Sofaside.Core.Stores;

namespace Sofaside.App.Playing;

internal enum InstallChange
{
    None,
    Progress,

    /// <summary>An update began, ended or turned up.</summary>
    Updates,

    /// <summary>An install began or ended, so the library has to be read again.</summary>
    Games,
}

/// <summary>Follows the installs and updates that stores report.</summary>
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
        catch (Exception problem) when (problem is IOException or UnauthorizedAccessException or XmlException)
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
            null => InstallChange.Updates,
            _ when !InstallsIn(now).SetEquals(InstallsIn(before)) => InstallChange.Games,
            _ when now.Count != before.Count || now.Any(install => KindBefore(install.Key) != install.Value.Kind) =>
                InstallChange.Updates,
            _ when now.Any(install => before[install.Key] != install.Value) => InstallChange.Progress,
            _ => InstallChange.None,
        };

        InstallKind? KindBefore((StoreId, string) key) => before.GetValueOrDefault(key)?.Kind;
    }

    private static HashSet<(StoreId, string)> InstallsIn(Dictionary<(StoreId, string), InstallProgress> found) =>
        found.Where(work => work.Value.Kind == InstallKind.Install).Select(work => work.Key).ToHashSet();
}
