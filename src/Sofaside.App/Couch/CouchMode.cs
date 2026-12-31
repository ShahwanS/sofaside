using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Sofaside.App.GamePages;
using Sofaside.App.Home;
using Sofaside.App.Input;
using Sofaside.App.Shell;
using Sofaside.Core;

namespace Sofaside.App.Couch;

/// <summary>
/// The window's side of couch mode: it covers the screen, draws everything larger, and always keeps something in
/// focus, because a controller has no pointer.
/// </summary>
internal sealed class CouchMode
{
    /// <summary>The page is laid out as if the screen had this size, and then enlarged.</summary>
    private static readonly Size Layout = new(1440, 810);

    private static readonly Uri Pages = new("/Sofaside;component/Couch/CouchPages.xaml", UriKind.Relative);

    private readonly Window _window;
    private readonly FrameworkElement _root;
    private readonly ContentControl _pageHost;
    private readonly ShellViewModel _shell;
    private WindowChrome? _chrome;

    public CouchMode(Window window, FrameworkElement root, ContentControl pageHost, ShellViewModel shell)
    {
        (_window, _root, _pageHost, _shell) = (window, root, pageHost, shell);
        window.SizeChanged += (_, _) => Enlarge();
        window.GotKeyboardFocus += OnFocusMoved;
        shell.PropertyChanging += OnShellChanging;
        shell.PropertyChanged += OnShellChanged;
        window.Loaded += (_, _) =>
        {
            if (shell.IsCouchMode)
            {
                Switch();
            }
        };
    }

    /// <summary>Off for pictures of the app, which are taken outside the visible screen.</summary>
    public bool CoversScreen { get; set; } = true;

    /// <summary>Where the window was before, or null outside couch mode.</summary>
    public WindowPlacement? Before { get; private set; }

    /// <summary>
    /// The window itself gets focus when the button that had it is gone, for example after a game ended or the covers
    /// were built again. Then the page looks for the best button.
    /// </summary>
    private void OnFocusMoved(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (!_shell.IsCouchMode || _shell.Question is not null)
        {
            return;
        }

        if (e.NewFocus == _window)
        {
            FocusWhenReady();
        }
        else if (e.NewFocus is ButtonBase button && GameOf(button) is { } game)
        {
            _shell.Page.FocusedGame = game;
        }
    }

    private void OnShellChanging(object? sender, PropertyChangingEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.Page) && _shell.IsCouchMode)
        {
            var buttons = Buttons().ToList();
            var focused = buttons.FindIndex(button => button.IsKeyboardFocused);
            _shell.Page.FocusedButton = focused < 0 ? null : focused;
            _shell.Page.FocusedGame = focused < 0 ? null : GameOf(buttons[focused]);
        }
    }

    private void OnShellChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(ShellViewModel.IsCouchMode) && _window.IsLoaded)
        {
            Switch();
        }
        else if (e.PropertyName == nameof(ShellViewModel.Page) && _shell.IsCouchMode)
        {
            FocusWhenReady();
        }
    }

    private void Switch()
    {
        if (_shell.IsCouchMode)
        {
            Before = _window.ReadPlacement();
            CoverScreen();
        }
        else if (Before is { } before)
        {
            Before = null;
            LeaveScreen(before);
        }

        Enlarge();

        // Some pages look different in couch mode. The page also starts over because pictures are read at the size
        // they were first shown.
        _pageHost.Resources = _shell.IsCouchMode ? new ResourceDictionary { Source = Pages } : [];
        _pageHost.SetCurrentValue(ContentControl.ContentProperty, null);
        _pageHost.GetBindingExpression(ContentControl.ContentProperty)?.UpdateTarget();
        if (_shell.IsCouchMode)
        {
            FocusWhenReady();
        }
    }

    private void CoverScreen()
    {
        if (!CoversScreen)
        {
            return;
        }

        // Only a window that is maximised without a frame also covers the taskbar.
        _chrome = WindowChrome.GetWindowChrome(_window);
        _window.WindowState = WindowState.Normal;
        WindowChrome.SetWindowChrome(_window, null);
        _window.WindowStyle = WindowStyle.None;
        _window.ResizeMode = ResizeMode.NoResize;
        _window.WindowState = WindowState.Maximized;
    }

    private void LeaveScreen(WindowPlacement before)
    {
        if (!CoversScreen)
        {
            return;
        }

        _window.WindowState = WindowState.Normal;
        _window.WindowStyle = WindowStyle.SingleBorderWindow;
        _window.ResizeMode = ResizeMode.CanResize;
        WindowChrome.SetWindowChrome(_window, _chrome);
        _window.GoTo(before);
    }

    private void Enlarge()
    {
        var scale = Math.Clamp(
            Math.Min(_window.ActualWidth / Layout.Width, _window.ActualHeight / Layout.Height), 1, 4);
        _root.LayoutTransform = _shell.IsCouchMode ? new ScaleTransform(scale, scale) : Transform.Identity;
    }

    private void FocusWhenReady()
    {
        FocusRing.SetIsShown(_window, true);
        _window.Dispatcher.BeginInvoke(Focus, DispatcherPriority.Input);
    }

    /// <summary>Coming back to a page puts focus where it was, so the next game is one press away.</summary>
    private void Focus()
    {
        var buttons = Buttons().ToList();
        if (_shell.IsCouchMode && buttons.Count > 0)
        {
            var index = _shell.Page.FocusedButton ?? Math.Max(0, buttons.FindIndex(IsAboutGame));
            var same = _shell.Page.FocusedGame is { } game ? buttons.Find(button => GameOf(button) == game) : null;
            (same ?? buttons[Math.Min(index, buttons.Count - 1)]).Focus();
        }
    }

    private static Guid? GameOf(ButtonBase button) => (button.DataContext as GameCardViewModel)?.Game.Id;

    /// <summary>A new page starts at its first game, not at the sorting and filters above it.</summary>
    private static bool IsAboutGame(ButtonBase button) =>
        button.DataContext is CouchTileViewModel or CardViewModel or SpotlightViewModel or GameViewModel;

    private IEnumerable<ButtonBase> Buttons() => FindButtons(_pageHost)
        .Where(button => button is { IsVisible: true, IsEnabled: true, Focusable: true });

    private static IEnumerable<ButtonBase> FindButtons(DependencyObject parent) =>
        Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(parent))
            .Select(index => VisualTreeHelper.GetChild(parent, index))
            .SelectMany(child => child is ButtonBase button ? [button] : FindButtons(child));
}
