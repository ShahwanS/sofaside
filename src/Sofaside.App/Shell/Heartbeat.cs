using System.IO;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;
using Sofaside.App.Playing;
using Sofaside.App.Startup;

namespace Sofaside.App.Shell;

/// <summary>
/// Keeps the window up to date while someone looks at it: which games run, how far installs are, and whether there
/// is a new Sofaside. It rests while the window is hidden, unless a game still has to be started.
/// </summary>
internal sealed class Heartbeat : IDisposable
{
    private static readonly TimeSpan BetweenBeats = TimeSpan.FromSeconds(3);

    private readonly ShellViewModel _shell;
    private readonly AppServices _services;
    private readonly DispatcherTimer _timer;

    private readonly CancellationTokenSource _closing = new();
    private IReadOnlySet<Guid> _counting = new HashSet<Guid>();
    private bool _isResting;

    /// <summary>Kept apart, because work that is still finishing may ask for it after the window closed.</summary>
    private readonly CancellationToken _untilClosed;

    public Heartbeat(ShellViewModel shell, AppServices services)
    {
        (_shell, _services) = (shell, services);
        _untilClosed = _closing.Token;
        _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = BetweenBeats };
        _timer.Tick += (_, _) =>
        {
            RefreshGames(wasAway: false);
            CheckInstalls();
            _shell.Page.PlayButton?.Refresh();
            _timer.IsEnabled = IsNeeded;
        };
    }

    /// <summary>Reads everything for the first time.</summary>
    public async Task StartAsync()
    {
        try
        {
            _services.Launcher.Refresh();
            await _shell.RefreshLibraryAsync(_untilClosed);
            await Task.Run(() => _services.Backups.KeepDaily(DateOnly.FromDateTime(DateTime.Now)), _untilClosed);
            await Task.Run(() => _services.SmallPictures.TidyUp(), _untilClosed);
            await _services.Versions.LookAsync(_services, _untilClosed);
        }
        catch (OperationCanceledException)
        {
            // The window was closed before everything was read. Nothing to do.
        }
        catch (Exception problem) when (problem is IOException or SqliteException)
        {
            _services.Log.Write("Couldn't finish starting up", problem);
        }
    }

    /// <summary>Some people never close Sofaside, so it also looks for a new version when they return.</summary>
    public void Rest(bool isResting)
    {
        var wasAway = _isResting && !isResting;
        _isResting = isResting;
        if (wasAway || !_timer.IsEnabled)
        {
            RefreshGames(wasAway);
        }

        if (wasAway)
        {
            LookForUpdate();
            _ = _services.Versions.LookAsync(_services, _untilClosed);
        }

        _timer.IsEnabled = IsNeeded;
    }

    /// <summary>A game was started, which may have to be repeated after an update.</summary>
    public void Wake() => _timer.IsEnabled = true;

    private bool IsNeeded => !_isResting || _services.Launcher.IsStarting;

    /// <summary>The window closes.</summary>
    public void Dispose()
    {
        _timer.Stop();
        _closing.Cancel();
        _closing.Dispose();
    }

    /// <param name="wasAway">True after a break, when a game may have come and gone unnoticed.</param>
    private void RefreshGames(bool wasAway)
    {
        try
        {
            // The helper stores a game's last hours a little after the game closed, and then stops counting it.
            var counting = _services.Sessions.LoadPlaying(DateTimeOffset.Now);
            var hasNewHours = !counting.SetEquals(_counting);
            _counting = counting;
            var hasChanged = _services.Launcher.Refresh();
            if (hasChanged && _services.Launcher.IsBusy)
            {
                _services.Pictures.FreeMemory();
            }

            if (hasChanged || hasNewHours || wasAway)
            {
                _services.Library.RefreshHours();
                _shell.Page.Refresh();
                _shell.UpdateShortcuts();
            }
        }
        catch (SqliteException problem)
        {
            // The helper was writing for too long. The next check is seconds away.
            _services.Log.Write("Couldn't read the hours", problem);
        }
    }

    private async void CheckInstalls()
    {
        try
        {
            switch (await _services.Installs.RefreshAsync())
            {
                case InstallChange.Games:
                    await _shell.RefreshLibraryAsync(_untilClosed);
                    break;
                case InstallChange.Updates:
                    _shell.Page.Refresh();
                    break;
                case InstallChange.Progress:
                    _shell.Page.PlayButton?.Refresh();
                    break;
            }
        }
        catch (OperationCanceledException)
        {
            // The window was closed. Nothing to do.
        }
        catch (SqliteException problem)
        {
            _services.Log.Write("Couldn't save what the stores reported", problem);
        }
    }

    private void LookForUpdate()
    {
        var mayLook = _services.Settings.LookUpGamesOnline || _services.Update.IsAutomatic;
        if (_services.UpdatesItself && mayLook && _services.Updates.IsDue)
        {
            _ = _services.Updates.LookAsync(_services.Update.IsAutomatic, _untilClosed);
        }
    }
}
