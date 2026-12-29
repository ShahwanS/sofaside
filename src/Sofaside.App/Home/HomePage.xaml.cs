using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using Sofaside.App.Controls;

namespace Sofaside.App.Home;

/// <summary>Turns the banner to the next game now and then, unless a game is on or someone is busy with it.</summary>
public partial class HomePage : UserControl
{
    private static readonly TimeSpan BetweenGames = TimeSpan.FromSeconds(8);
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Background) { Interval = BetweenGames };

    public HomePage()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => ShowNext();
        Loaded += (_, _) => _timer.Start();
        Unloaded += (_, _) => _timer.Stop();
    }

    private bool IsBannerInUse => Banner.IsMouseOver || Banner.IsKeyboardFocusWithin;

    private bool IsBannerInView =>
        Window.GetWindow(this) is { IsVisible: true, WindowState: not WindowState.Minimized }
        && DataContext is HomeViewModel home
        && home.ScrollPosition < Banner.ActualHeight / 2;

    private void ShowNext()
    {
        // Someone who switched off animations in Windows doesn't want a page that moves by itself.
        if (Motion.IsOn && IsBannerInView && !IsBannerInUse
            && DataContext is HomeViewModel { MayTurnByItself: true } home)
        {
            home.NextCommand.Execute(null);
        }
    }

    private void OnSpotlightChanged(object? sender, DataTransferEventArgs e)
    {
        Words.FadeIn(500);

        // Every game gets its full time, also after someone pressed an arrow.
        if (_timer.IsEnabled)
        {
            _timer.Stop();
            _timer.Start();
        }
    }
}
