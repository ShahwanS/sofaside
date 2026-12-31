using System.ComponentModel;
using System.IO;
using System.Security;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media.Animation;
using Sofaside.App.Controls;
using Sofaside.App.Couch;
using Sofaside.App.Input;
using Sofaside.App.Startup;
using Sofaside.Core;
using Sofaside.Infrastructure.Processes;

namespace Sofaside.App.Shell;

/// <summary>
/// What only a window can do: its size, the title bar, keys, and timers that stop when nobody is looking.
/// </summary>
internal sealed partial class ShellWindow : Window
{
    private const double BarShadeDistance = 32;

    private readonly ShellViewModel _shell;
    private readonly AppServices _services;
    private readonly Heartbeat _heartbeat;
    private bool? _countsHours;

    public ShellWindow(ShellViewModel shell, AppServices services)
    {
        _shell = shell;
        _services = services;
        DataContext = shell;
        InitializeComponent();
        this.FitOnScreen();
        this.GoTo(services.Settings.Window);

        Input = new DirectionalInput(
            this, pressed => ControllerCommands.Run(shell, pressed), services.Controller, services.Log);
        Input.ControllerFound += (_, name) => ShowMessage($"{name} is ready.");
        CouchMode = new CouchMode(this, Root, PageHost, shell);
        _heartbeat = new Heartbeat(shell, services);

        shell.MessageShown += (_, message) => ShowMessage(message);
        shell.PropertyChanged += OnShellChanged;
        services.SettingsChanged += (_, _) => ApplySettings();
        services.Launcher.GameStarted += (_, _) => GetOutOfTheWay();
        services.Launcher.NothingStarting += (_, _) => CloseForGame();
        PageHost.AddHandler(ScrollViewer.ScrollChangedEvent, new ScrollChangedEventHandler(OnPageScrolled));
        IsVisibleChanged += (_, _) => UpdateHeartbeat();
        StateChanged += (_, _) => OnStateChanged();
        ContentRendered += OnFirstShown;
        ApplySettings();
    }

    public CouchMode CouchMode { get; }

    public DirectionalInput Input { get; }

    public void BringToFront()
    {
        if (WindowState == WindowState.Minimized)
        {
            WindowState = _shell.IsCouchMode ? WindowState.Maximized : WindowState.Normal;
        }

        Activate();
    }

    /// <summary>A press beside the picture or trailer closes it.</summary>
    private void OnBesideViewer(object sender, MouseButtonEventArgs e)
    {
        if (e.OriginalSource == sender)
        {
            _shell.CloseViewerCommand.Execute(null);
        }
    }

    /// <summary>The next search can be typed right away.</summary>
    private void OnClearSearch(object sender, RoutedEventArgs e)
    {
        _shell.Search = "";
        SearchBox.Focus();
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
        _heartbeat.Dispose();
        Input.Dispose();
        if (WindowState != WindowState.Minimized && (CouchMode.Before ?? this.ReadPlacement()) is { } placement)
        {
            _services.ChangeSettings(settings => settings with { Window = placement });
        }
    }

    private void OnFirstShown(object? sender, EventArgs e)
    {
        ContentRendered -= OnFirstShown;
        _ = _heartbeat.StartAsync();
    }

    private void ApplySettings()
    {
        Input.UseController = _services.Settings.UseController;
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
        // A list that begins below the bar never slides under it.
        if (e.OriginalSource is SmoothScrollViewer { IsSideways: false } page
            && page.TranslatePoint(default, PageHost).Y < BarShadeDistance)
        {
            BarShade.Opacity = Math.Clamp(page.VerticalOffset / BarShadeDistance, 0, 1);
        }
    }

    private void GetOutOfTheWay()
    {
        _heartbeat.Wake();
        if (_services.Settings.WhenGameStarts != WhenGameStarts.Stay)
        {
            WindowState = WindowState.Minimized;
        }
    }

    /// <summary>Not before the game runs, because a store may have to be asked again after an update.</summary>
    private void CloseForGame()
    {
        if (_services.Settings.WhenGameStarts == WhenGameStarts.Close
            && WindowState == WindowState.Minimized
            && !_services.OwnInstalls.IsBusy)
        {
            Close();
        }
    }

    private void OnStateChanged()
    {
        // Windows places a maximised window without borders a few pixels outside the screen.
        const double hiddenEdge = 7;
        Root.Margin = new Thickness(
            WindowState == WindowState.Maximized && !_shell.IsCouchMode ? hiddenEdge : 0);
        UpdateHeartbeat();
    }

    private void UpdateHeartbeat() =>
        _heartbeat.Rest(!IsVisible || WindowState == WindowState.Minimized);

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
