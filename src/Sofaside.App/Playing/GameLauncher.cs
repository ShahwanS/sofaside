using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Sofaside.Core.Games;
using Sofaside.Core.Hours;
using Sofaside.Core.Stores;
using Sofaside.Infrastructure;

namespace Sofaside.App.Playing;

/// <summary>Starts and installs games, and knows what each of them is doing.</summary>
internal sealed class GameLauncher(
    IReadOnlyList<IGameStore> stores,
    Library library,
    PlayingGames playing,
    StartingGames starting,
    GameEnder ender,
    InstallWatcher installs,
    OwnInstalls ownInstalls,
    LogFile log)
{
    /// <summary>Tests replace this, because they must not start anything.</summary>
    public Func<LaunchTarget, bool>? OpensWith { get; init; }

    /// <summary>Raised after a game was started, so the window can get out of the way.</summary>
    public event EventHandler? GameStarted;

    /// <summary>Raised when every game that was started runs, or was given up on.</summary>
    public event EventHandler? NothingStarting;

    /// <summary>True from the moment a game is started until it closes.</summary>
    public bool IsBusy => starting.Any || playing.Any;

    /// <summary>While this is true, somebody has to keep calling <see cref="Refresh"/>.</summary>
    public bool IsStarting => starting.Any;

    /// <summary>The one store of this kind, for questions only it can answer.</summary>
    public T? Store<T>()
        where T : class, IGameStore => stores.OfType<T>().FirstOrDefault();

    public string StoreName(StoreId store) => StoreFor(store)?.DisplayName ?? store.Value;

    /// <summary>Looks at which games run, and starts the ones again that waited for an update.</summary>
    /// <returns>True when a game's state changed since the last look.</returns>
    public bool Refresh()
    {
        var changed = playing.Refresh();
        if (!starting.Any)
        {
            return changed;
        }

        foreach (var id in starting.Games)
        {
            var wasUpdating = starting.IsUpdating(id);
            Follow(id);
            changed |= !starting.Contains(id) || wasUpdating != starting.IsUpdating(id);
        }

        if (!starting.Any)
        {
            NothingStarting?.Invoke(this, EventArgs.Empty);
        }

        return changed;
    }

    public PlayState StateOf(Game game) => game switch
    {
        _ when playing.Contains(game.Id) => PlayState.Playing,
        _ when starting.IsUpdating(game.Id) => PlayState.Updating,
        { IsInstalled: false } when IsInstalling(game) => PlayState.Installing,
        { IsInstalled: false } => PlayState.NotInstalled,
        _ when installs.Find(game) is { Kind: InstallKind.Update } => PlayState.Updating,
        _ when starting.Contains(game.Id) => PlayState.Starting,
        _ => PlayState.Ready,
    };

    /// <summary>Only a start that Sofaside itself still has to do can be cancelled. The update goes on.</summary>
    public bool CanCancel(Game game) => starting.IsUpdating(game.Id) && !OpensAfterUpdate(game.Store);

    public void Cancel(Game game) => starting.Remove(game.Id);

    /// <summary>How long the game has been open. Null when it isn't running.</summary>
    public TimeSpan? SessionOf(Game game) =>
        playing.Since(game.Id) is { } start ? DateTimeOffset.Now - start : null;

    public bool IsEnding(Game game) => ender.IsEnding(game.Id);

    /// <returns>What to tell the user.</returns>
    public async Task<string> EndAsync(Game game) => await ender.EndAsync(game)
        ? $"{game.Name} is closed."
        : $"Windows didn't let Sofaside end {game.Name}. Its anti-cheat may protect it. Close it in the game itself.";

    /// <summary>Its store knows of a newer version that isn't here yet. False when nobody can tell.</summary>
    public bool NeedsUpdate(Game game) =>
        game.IsInstalled && installs.Find(game) is { Kind: InstallKind.UpdateNeeded };

    /// <summary>It needs an update, and starting it gets that first.</summary>
    public bool UpdatesFirst(Game game) =>
        NeedsUpdate(game) && StoreFor(game.Store) is not IReportsInstalls { UpdatesBeforeStarting: false };

    /// <returns>What to tell the user, or null when there is nothing to say.</returns>
    public string? PlayOrInstall(Game game) => StateOf(game) switch
    {
        PlayState.Ready => Play(game),
        PlayState.Updating when !starting.Contains(game.Id) =>
            Play(game) ?? $"{game.Name} starts when {StoreName(game.Store)} has updated it.",
        PlayState.NotInstalled => Install(game),
        PlayState.Installing when ownInstalls.IsWorkingOn(game) => ownInstalls.Toggle(game),
        PlayState.Installing => $"{StoreName(game.Store)} is installing {game.Name}. You can pause it there.",
        _ => null,
    };

    /// <summary>Only a game's own program understands options. A store's launcher would misread them.</summary>
    public bool TakesOptions(Game game) => FindLaunchTarget(game) is { } target && StartsGameItself(game, target);

    public bool TryOpen(LaunchTarget target)
    {
        if (OpensWith is not null)
        {
            return OpensWith(target);
        }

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
        if (!TryStart(game))
        {
            return $"Couldn't start {game.Name}. Its files may have moved.";
        }

        starting.Begin(game.Id);
        GameStarted?.Invoke(this, EventArgs.Empty);
        return null;
    }

    private bool TryStart(Game game) => FindLaunchTarget(game) is { } target
        && TryOpen(StartsGameItself(game, target) ? target.With(game.ExtraOptions) : target);

    private void Follow(Guid id)
    {
        if (playing.Contains(id) || library.Find(id)?.Game is not { } game)
        {
            starting.Remove(id);
        }
        else if (starting.Follow(id, installs.Find(game), OpensAfterUpdate(game.Store)))
        {
            log.Write($"Starting {game.Name} again after its update");
            TryStart(game);
        }
    }

    private bool OpensAfterUpdate(StoreId store) =>
        StoreFor(store) is not IReportsInstalls { OpensGameAfterUpdate: false };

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
