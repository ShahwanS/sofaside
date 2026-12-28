using System.ComponentModel;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using Alcove.App.Controls;
using Alcove.App.Couch;
using Alcove.App.Input;
using Alcove.App.Startup;
using Alcove.Core;
using Alcove.Infrastructure.Processes;
using Microsoft.Data.Sqlite;

namespace Alcove.App.Shell;

/// <summary>
/// What only a window can do: its size, the title bar, keys, and timers that stop when nobody is looking.
/// </summary>
internal sealed partial class ShellWindow : Window
{
    private const double BarShadeDistance = 32;
    private static readonly TimeSpan BetweenHourChecks = TimeSpan.FromSeconds(3);

    private readonly ShellViewModel _shell;
    private readonly AppServices _services;
    private readonly DirectionalInput _input;
    private readonly DispatcherTimer _hoursTimer;

    /// <summary>Never disposed: work that is still finishing may ask for its token after the window closed.</summary>
    private readonly CancellationTokenSource _closing = new();
    private bool? _countsHours;

    public ShellWindow(ShellViewModel shell, AppServices services)
    {
        _shell = shell;
        _services = services;
        DataContext = shell;
        InitializeComponent();
        this.FitOnScreen();
        this.GoTo(services.Settings.Window);

        _input = new DirectionalInput(this, pressed => ControllerCommands.Run(shell, pressed));
        CouchMode = new CouchMode(this, Root, PageHost, shell);
        _hoursTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = BetweenHourChecks };
        _hoursTimer.Tick += (_, _) =>
        {
            RefreshHours(wasAway: false);
            CheckInstalls();
        };

        shell.MessageShown += (_, message) => ShowMessage(message);
        shell.PropertyChanged += OnShellChanged;
        services.SettingsChanged += (_, _) => ApplySettings();
        services.Launcher.GameStarted += (_, _) => GetOutOfTheWay();
        PageHost.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnPageScrolled));
        IsVisibleChanged += (_, _) => UpdateTimer();
        StateChanged += (_, _) => OnStateChanged();
        ContentRendered += OnFirstShown;
        ApplySettings();
    }

    public CouchMode CouchMode { get; }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _shell.IsCouchMode ? WindowState.Maximized : WindowState.Normal;
        }

        Activate();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled)
        {
            return;
        }

        var isTyping = Keyboard.FocusedElement is TextBox;
        switch (e.Key)
        {
            case Key.F when Keyboard.Modifiers == ModifierKeys.Control:
                SearchBox.Focus();
                SearchBox.SelectAll();
                break;
            case Key.F11:
                _shell.ToggleCouchModeCommand.Execute(null);
                break;
            case Key.Escape when SearchBox.IsKeyboardFocused && _shell.Search.Length > 0:
                _shell.Search = "";
                break;
            case Key.Left when _shell.Viewer is { } viewer:
                viewer.PreviousCommand.Execute(null);
                break;
            case Key.Right when _shell.Viewer is { } viewer:
                viewer.NextCommand.Execute(null);
                break;
            case Key.Escape:
            case Key.Back when !isTyping:
                _shell.GoBackCommand.Execute(null);
                break;
            default:
                return;
        }

        e.Handled = true;
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        if (e.ChangedButton == MouseButton.XButton1)
        {
            _shell.GoBackCommand.Execute(null);
            e.Handled = true;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        _closing.Cancel();
        if ((CouchMode.Before ?? this.ReadPlacement()) is { } placement)
        {
            _services.ChangeSettings(settings => settings with { Window = placement });
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        _hoursTimer.Stop();
    }

    private async void OnFirstShown(object? sender, EventArgs e)
    {
        ContentRendered -= OnFirstShown;
        try
        {
            _services.Launcher.RefreshPlaying();
            await _shell.RefreshLibraryAsync(_closing.Token);
            await Task.Run(() => _services.Backups.KeepDaily(DateOnly.FromDateTime(DateTime.Now)), _closing.Token);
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

    private void ApplySettings()
    {
        _input.UseController = _services.Settings.UseController;
        var countHours = _services.Settings.CountHoursInBackground;
        if (_services.HoursHelper is null || _services.Settings.NeedsWelcome || countHours == _countsHours)
        {
            return;
        }

        _countsHours = countHours;
        try
        {
            if (countHours)
            {
                _services.HoursHelper.TurnOn();
            }
            else
            {
                HoursHelper.TurnOff();
            }
        }
        catch (Exception problem) when (problem is Win32Exception or UnauthorizedAccessException or IOException
            or SecurityException)
        {
            // Antivirus or a company policy can forbid this. Everything except counting still works.
            _services.Log.Write("Couldn't switch the hours helper on or off", problem);
        }
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.Page))
        {
            BarShade.Opacity = 0;
            PageHost.FadeIn(200);
        }
    }

    private void OnPageScrolled(object sender, ScrollChangedEventArgs e)
    {
        if (e.OriginalSource is SmoothScrollViewer { IsSideways: false } page)
        {
            BarShade.Opacity = Math.Clamp(page.VerticalOffset / BarShadeDistance, 0, 1);
        }
    }

    private void GetOutOfTheWay()
    {
        switch (_services.Settings.WhenGameStarts)
        {
            case WhenGameStarts.Minimise:
            case WhenGameStarts.Close when _services.OwnInstalls.IsBusy:
                WindowState = WindowState.Minimized;
                break;
            case WhenGameStarts.Close:
                Close();
                break;
        }
    }

    private void OnStateChanged()
    {
        // Windows places a maximised window without borders a few pixels outside the screen.
        const double hiddenEdge = 7;
        Root.Margin = new Thickness(
            WindowState == WindowState.Maximized && !_shell.IsCouchMode ? hiddenEdge : 0);
        UpdateTimer();
    }

    private void UpdateTimer()
    {
        var isLookedAt = IsVisible && WindowState != WindowState.Minimized;
        if (isLookedAt && !_hoursTimer.IsEnabled)
        {
            RefreshHours(wasAway: true);
            LookForUpdate();
        }

        _hoursTimer.IsEnabled = isLookedAt;
    }

    private void RefreshHours(bool wasAway)
    {
        try
        {
            _shell.RefreshHours(wasAway);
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
            await _shell.RefreshInstallsAsync(_closing.Token);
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

    /// <summary>Some people never close Alcove, so it also looks when they come back to it.</summary>
    private void LookForUpdate()
    {
        if (_services.UpdatesItself && _services.Settings.LookUpGamesOnline && _services.Updates.IsDue)
        {
            _ = _services.Updates.LookAsync(_closing.Token);
        }
    }

    private void ShowMessage(string message)
    {
        MessageText.Text = message;
        var show = new DoubleAnimationUsingKeyFrames { Duration = TimeSpan.FromSeconds(4.5) };
        foreach (var (opacity, seconds) in new[] { (0d, 0d), (1d, 0.15), (1d, 4.1), (0d, 4.5) })
        {
            show.KeyFrames.Add(new LinearDoubleKeyFrame(opacity, KeyTime.FromTimeSpan(TimeSpan.FromSeconds(seconds))));
        }

        Message.BeginAnimation(OpacityProperty, show);
    }

    private void OnMinimise(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void OnMaximise(object sender, RoutedEventArgs e) =>
        WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void OnClose(object sender, RoutedEventArgs e) => Close();
}
