using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;

namespace Sofaside.App.Playing;

/// <summary>Starts and installs games, and knows which ones are running.</summary>
internal sealed class GameLauncher(
    IReadOnlyList<IGameStore> stores,
    ISessionLog sessions,
    InstallWatcher installs,
    OwnInstalls ownInstalls,
    LogFile log)
{
    /// <summary>How long "Starting…" shows if no game appears. Steam may have to start and sign in first.</summary>
    private static readonly TimeSpan PatienceWhileStarting = TimeSpan.FromSeconds(90);

    private readonly Dictionary<Guid, DateTimeOffset> _starting = [];
    private IReadOnlySet<Guid> _playing = new HashSet<Guid>();

    /// <summary>Raised after a game was started, so the window can get out of the way.</summary>
    public event EventHandler? GameStarted;

    /// <summary>True from the moment a game is started until it closes.</summary>
    public bool IsBusy => _starting.Count > 0 || _playing.Count > 0;

    public string StoreName(StoreId store) => StoreFor(store)?.DisplayName ?? store.Value;

    /// <returns>True when a game started or stopped since the last look.</returns>
    public bool RefreshPlaying()
    {
        var now = DateTimeOffset.Now;
        var playing = sessions.LoadPlaying(now);
        var changed = !playing.SetEquals(_playing);
        foreach (var id in _starting.Where(start => start.Value < now || playing.Contains(start.Key)).ToList())
        {
            changed |= _starting.Remove(id.Key);
        }

        _playing = playing;
        return changed;
    }

    public PlayState StateOf(Game game) => game switch
    {
        _ when _playing.Contains(game.Id) => PlayState.Playing,
        _ when _starting.ContainsKey(game.Id) => PlayState.Starting,
        { IsInstalled: false } when IsInstalling(game) => PlayState.Installing,
        { IsInstalled: false } => PlayState.NotInstalled,
        _ => PlayState.Ready,
    };

    /// <returns>What to tell the user, or null when there is nothing to say.</returns>
    public string? PlayOrInstall(Game game) => StateOf(game) switch
    {
        PlayState.Ready => Play(game),
        PlayState.NotInstalled => Install(game),
        PlayState.Installing when ownInstalls.IsWorkingOn(game) => ownInstalls.Toggle(game),
        PlayState.Installing => $"{StoreName(game.Store)} is installing {game.Name}. You can pause it there.",
        _ => null,
    };

    /// <summary>Only a game's own program understands options. A store's launcher would misread them.</summary>
    public bool TakesOptions(Game game) => FindLaunchTarget(game) is { } target && StartsGameItself(game, target);

    public bool TryOpen(LaunchTarget target)
    {
        try
        {
            Process.Start(ToStartInfo(target))?.Dispose();
            return true;
        }
        catch (Exception problem) when (problem is Win32Exception or IOException or InvalidOperationException)
        {
            log.Write($"Couldn't open {target.Path}", problem);
            return false;
        }
    }

    private static bool StartsGameItself(Game game, LaunchTarget target) =>
        !target.IsLink
        && (target == game.Launch
            || (GameFolders.FolderOf(game) is { } folder
                && target.Path.StartsWith(folder, StringComparison.OrdinalIgnoreCase)));

    private static ProcessStartInfo ToStartInfo(LaunchTarget target)
    {
        var start = new ProcessStartInfo(target.Path) { UseShellExecute = true, Arguments = target.Arguments ?? "" };
        if (!target.IsLink)
        {
            start.WorkingDirectory = Directory.Exists(target.WorkingFolder)
                ? target.WorkingFolder
                : Path.GetDirectoryName(target.Path) ?? "";
        }

        return start;
    }

    private string? Play(Game game)
    {
        if (FindLaunchTarget(game) is not { } target
            || !TryOpen(StartsGameItself(game, target) ? target.With(game.ExtraOptions) : target))
        {
            return $"Couldn't start {game.Name}. Its files may have moved.";
        }

        _starting[game.Id] = DateTimeOffset.Now + PatienceWhileStarting;
        GameStarted?.Invoke(this, EventArgs.Empty);
        return null;
    }

    private bool IsInstalling(Game game) => ownInstalls.IsWorkingOn(game) || installs.Find(game) is not null;

    private string Install(Game game)
    {
        if (ownInstalls.CanInstall(game))
        {
            return ownInstalls.Toggle(game);
        }

        var store = StoreName(game.Store);
        if (StoreFor(game.Store)?.GetInstallTarget(game) is not { } target)
        {
            return $"{game.Name} has to be installed by hand.";
        }

        return TryOpen(target)
            ? $"Opening {store} to install {game.Name}."
            : $"Couldn't open {store}. Check that it's installed.";
    }

    private LaunchTarget? FindLaunchTarget(Game game)
    {
        try
        {
            return game.Launch ?? StoreFor(game.Store)?.GetLaunchTarget(game);
        }
        catch (Exception problem) when (problem is IOException or JsonException or UnauthorizedAccessException)
        {
            log.Write($"Couldn't work out how to start {game.Name}", problem);
            return null;
        }
    }

    private IGameStore? StoreFor(StoreId id) => stores.FirstOrDefault(store => store.Id == id);
}
