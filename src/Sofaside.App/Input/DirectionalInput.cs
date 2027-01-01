using System.Diagnostics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Sofaside.Infrastructure;

namespace Sofaside.App.Input;

/// <summary>
/// Moves around the window with a controller or the arrow keys. Controllers are read only while Sofaside is in front,
/// so a game never has to share them.
/// </summary>
internal sealed class DirectionalInput : IDisposable
{
    /// <summary>How often to look whether a held arrow has to repeat.</summary>
    private static readonly TimeSpan WhileHeld = TimeSpan.FromMilliseconds(30);

    private readonly Window _window;
    private readonly Func<GamepadButtons, bool> _onCommand;
    private readonly DispatcherTimer _timer;
    private readonly ButtonRepeater _repeater = new();
    private readonly ControllerInfo _controller;
    private readonly LogFile _log;
    private GamepadReader? _reader;
    private GamepadButtons _held;
    private Point _lastMouse;
    private bool _isInFront = Application.Current.Windows.OfType<Window>().Any(window => window.IsActive);

    /// <param name="window">The window to move around in.</param>
    /// <param name="onCommand">Asked first about every button. Returns false to leave it to this class.</param>
    /// <param name="controller">Told which controller is in use.</param>
    /// <param name="log">Takes what went wrong.</param>
    public DirectionalInput(
        Window window, Func<GamepadButtons, bool> onCommand, ControllerInfo controller, LogFile log)
    {
        (_window, _onCommand, _controller, _log) = (window, onCommand, controller, log);
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = WhileHeld };
        _timer.Tick += (_, _) => Handle(_repeater.Next(_held, Stopwatch.GetElapsedTime(0)));

        // The whole program and not only the window: a trailer that fills the screen has a window of its own.
        // Windows says so before it makes a window active, so asking the windows here would be too early.
        Application.Current.Activated += (_, _) => OnFrontChanged(true);
        Application.Current.Deactivated += (_, _) => OnFrontChanged(false);
        window.PreviewKeyDown += OnKeyDown;
        window.PreviewMouseMove += OnMouseMove;
    }

    /// <summary>Raised with the name of a controller that wasn't here before.</summary>
    public event EventHandler<string>? ControllerFound;

    public bool UseController
    {
        get;
        set
        {
            field = value;
            Listen();
        }
    }

    public void Dispose() => Rest();

    /// <summary>Moves focus one step. Starts at the first control when nothing has focus yet.</summary>
    public void Move(FocusNavigationDirection direction)
    {
        FocusRing.SetIsShown(_window, true);
        if (Keyboard.FocusedElement is UIElement focused && focused != _window)
        {
            if (FindArrowHandler(focused)?.TryMove(direction) == true)
            {
                return;
            }

            focused.MoveFocus(new TraversalRequest(direction));
        }
        else
        {
            _window.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
        }
    }

    private static IHandlesArrows? FindArrowHandler(DependencyObject? element)
    {
        while (element is not null and not IHandlesArrows)
        {
            element = VisualTreeHelper.GetParent(element);
        }

        return (IHandlesArrows?)element;
    }

    public static void Press(ButtonBase button)
    {
        // The same route screen readers use, so buttons and switches both behave.
        var peer = UIElementAutomationPeer.CreatePeerForElement(button);
        if (peer.GetPattern(PatternInterface.Invoke) is IInvokeProvider invoke)
        {
            invoke.Invoke();
        }
        else if (peer.GetPattern(PatternInterface.Toggle) is IToggleProvider toggle)
        {
            toggle.Toggle();
        }
    }

    private static FocusNavigationDirection? DirectionOf(GamepadButtons buttons) => buttons switch
    {
        _ when buttons.HasFlag(GamepadButtons.Up) => FocusNavigationDirection.Up,
        _ when buttons.HasFlag(GamepadButtons.Down) => FocusNavigationDirection.Down,
        _ when buttons.HasFlag(GamepadButtons.Left) => FocusNavigationDirection.Left,
        _ when buttons.HasFlag(GamepadButtons.Right) => FocusNavigationDirection.Right,
        _ => null,
    };

    private void OnFrontChanged(bool isInFront)
    {
        _isInFront = isInFront;
        Listen();
    }

    private void Listen()
    {
        if (!UseController)
        {
            Rest();
            _controller.Update(GamepadState.None);
        }
        else if (!_isInFront)
        {
            Rest();
        }
        else if (_reader is null)
        {
            GamepadReader? reader = null;
            reader = _reader = new GamepadReader(
                state => _window.Dispatcher.BeginInvoke(DispatcherPriority.Input, () => Take(reader!, state)), _log);
            reader.Start();
        }
    }

    private void Rest()
    {
        _reader?.Dispose();
        _reader = null;
        _held = GamepadButtons.None;
        _timer.Stop();
        _repeater.Next(_held, TimeSpan.Zero);
        ShowPointer(true);
    }

    private void Take(GamepadReader reader, GamepadState state)
    {
        // The last words of a reader that was already stopped.
        if (reader != _reader)
        {
            return;
        }

        if (_controller.Update(state))
        {
            ControllerFound?.Invoke(this, state.Name!);
        }

        _held = state.Held;
        _timer.IsEnabled = _held != GamepadButtons.None;
        Handle(_repeater.Next(_held, Stopwatch.GetElapsedTime(0)));
    }

    /// <summary>While it is hidden, nothing may light up under it either.</summary>
    private void ShowPointer(bool isShown)
    {
        Mouse.OverrideCursor = isShown ? null : Cursors.None;
        if (_window.Content is UIElement content)
        {
            content.IsHitTestVisible = isShown;
        }
    }

    private void Handle(GamepadButtons pressed)
    {
        if (pressed == GamepadButtons.None)
        {
            return;
        }

        // A pointer lying still in the middle of the screen is only in the way.
        ShowPointer(false);
        if (_onCommand(pressed))
        {
            return;
        }

        if (DirectionOf(pressed) is { } direction)
        {
            Move(direction);
        }
        else if (pressed.HasFlag(GamepadButtons.A))
        {
            if (Keyboard.FocusedElement is ButtonBase focused)
            {
                Press(focused);
            }
        }
    }

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Tab)
        {
            FocusRing.SetIsShown(_window, true);
        }

        FocusNavigationDirection? direction = e.Key switch
        {
            Key.Up => FocusNavigationDirection.Up,
            Key.Down => FocusNavigationDirection.Down,
            Key.Left => FocusNavigationDirection.Left,
            Key.Right => FocusNavigationDirection.Right,
            _ => null,
        };
        var isMovingCaret = Keyboard.FocusedElement is TextBoxBase && e.Key is Key.Left or Key.Right;
        if (direction is { } wanted && !e.Handled && !isMovingCaret && Keyboard.Modifiers == ModifierKeys.None)
        {
            Move(wanted);
            e.Handled = true;
        }
    }

    private void OnMouseMove(object sender, MouseEventArgs e)
    {
        // WPF also raises this when content moves under a mouse that is lying still.
        var position = _window.PointToScreen(e.GetPosition(_window));
        if ((position - _lastMouse).Length > 2)
        {
            FocusRing.SetIsShown(_window, false);
            ShowPointer(true);
        }

        _lastMouse = position;
    }
}
