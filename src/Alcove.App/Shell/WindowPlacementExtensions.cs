using System.Windows;
using Alcove.Core;

namespace Alcove.App.Shell;

/// <summary>Remembers where a window was.</summary>
internal static class WindowPlacementExtensions
{
    public static WindowPlacement? ReadPlacement(this Window window) =>
        window.RestoreBounds is { IsEmpty: false } bounds
            ? new WindowPlacement(
                bounds.X, bounds.Y, bounds.Width, bounds.Height, window.WindowState == WindowState.Maximized)
            : null;

    public static void GoTo(this Window window, WindowPlacement? saved)
    {
        if (saved is null)
        {
            return;
        }

        // A monitor may have been unplugged since. Only go back to a place that can still be seen.
        var screens = new Rect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        var titleBar = new Rect(saved.Left + 100, saved.Top, Math.Max(1, saved.Width - 200), 40);
        if (screens.Contains(titleBar))
        {
            window.WindowStartupLocation = WindowStartupLocation.Manual;
            (window.Left, window.Top, window.Width, window.Height) = (saved.Left, saved.Top, saved.Width, saved.Height);
        }

        window.WindowState = saved.IsMaximised ? WindowState.Maximized : WindowState.Normal;
    }
}
