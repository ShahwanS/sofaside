using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using Sofaside.App.Controls;
using Sofaside.App.Input;

namespace Sofaside.App.Couch;

public partial class CouchHomePage : UserControl, IHandlesArrows
{
    private const int FadeMilliseconds = 260;

    public CouchHomePage() => InitializeComponent();

    /// <summary>Left and right turn the row, whether or not the next cover is on the screen yet.</summary>
    bool IHandlesArrows.TryMove(FocusNavigationDirection direction)
    {
        var step = direction switch
        {
            FocusNavigationDirection.Left => -1,
            FocusNavigationDirection.Right => 1,
            _ => 0,
        };
        if (step == 0 || !Row.IsKeyboardFocusWithin || DataContext is not CouchHomeViewModel home)
        {
            return false;
        }

        home.Move(step);
        FocusTile(home.CurrentIndex);
        return true;
    }

    private void FocusTile(int index)
    {
        if (Row.ItemContainerGenerator.ContainerFromIndex(index) is ContentPresenter container
            && VisualTreeHelper.GetChildrenCount(container) > 0)
        {
            (VisualTreeHelper.GetChild(container, 0) as UIElement)?.Focus();
        }
    }

    private void OnGameChanged(object? sender, DataTransferEventArgs e) => Words.FadeIn(FadeMilliseconds);

    /// <summary>The covers are new after a game was played or installed. The controller stays in the row.</summary>
    private void OnTilesChanged(object? sender, DataTransferEventArgs e)
    {
        Dispatcher.BeginInvoke(KeepFocus, DispatcherPriority.Input);

        void KeepFocus()
        {
            if (Keyboard.FocusedElement is not ButtonBase && DataContext is CouchHomeViewModel home)
            {
                FocusTile(home.CurrentIndex);
            }
        }
    }
}
