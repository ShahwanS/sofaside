using System.Diagnostics;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Sofaside.App.Input;

/// <summary>
/// Moves around the window with a controller or the arrow keys. The controller is read only while the window is in
/// front, and rarely when none is connected.
/// </summary>
internal sealed class DirectionalInput
{
    private static readonly TimeSpan WhileConnected = TimeSpan.FromMilliseconds(30);
    private static readonly TimeSpan WhileMissing = TimeSpan.FromSeconds(2);

    private readonly Window _window;
    private readonly Func<GamepadButtons, bool> _onCommand;
    private readonly DispatcherTimer _timer;
    private readonly ButtonRepeater _repeater = new();
    private Point _lastMouse;

    /// <param name="window">The window to move around in.</param>
    /// <param name="onCommand">Asked first about every button. Returns false to leave it to this class.</param>
    public DirectionalInput(Window window, Func<GamepadButtons, bool> onCommand)
    {
        _window = window;
        _onCommand = onCommand;
        _timer = new DispatcherTimer(DispatcherPriority.Input) { Interval = WhileMissing };
        _timer.Tick += (_, _) => Poll();
        window.Activated += (_, _) => Resume();
        window.Deactivated += (_, _) => Pause();
        window.PreviewKeyDown += OnKeyDown;
        window.PreviewMouseMove += OnMouseMove;
    }

    public bool UseController { get; set; } = true;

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

    private void Resume()
    {
        _repeater.IgnoreHeld(Gamepad.Read() ?? GamepadButtons.None);
        _timer.Start();
    }

    private void Pause()
    {
        _timer.Stop();
        ShowPointer(true);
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

    private void Poll()
    {
        var held = UseController ? Gamepad.Read() : null;
        _timer.Interval = held is null ? WhileMissing : WhileConnected;
        var pressed = _repeater.Next(held ?? GamepadButtons.None, Stopwatch.GetElapsedTime(0));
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
