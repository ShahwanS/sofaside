using System.Windows;
using Sofaside.Core;

namespace Sofaside.App.Shell;

/// <summary>Remembers where a window was.</summary>
internal static class WindowPlacementExtensions
{
    public static WindowPlacement? ReadPlacement(this Window window) =>
        window.RestoreBounds is { IsEmpty: false } bounds
            ? new WindowPlacement(
                bounds.X, bounds.Y, bounds.Width, bounds.Height, window.WindowState == WindowState.Maximized)
            : null;

    /// <summary>Shows it only in the taskbar. From there it opens at its usual size.</summary>
    public static void ShowMinimised(this Window window)
    {
        var usual = window.WindowState;
        window.ShowActivated = false;
        window.WindowState = WindowState.Minimized;
        window.Show();
        window.StateChanged += OpenAsUsual;

        void OpenAsUsual(object? sender, EventArgs e)
        {
            window.StateChanged -= OpenAsUsual;
            window.WindowState = usual;
        }
    }

    /// <summary>The usual size is too large for a small laptop.</summary>
    public static void FitOnScreen(this Window window)
    {
        window.MinWidth = Math.Min(window.MinWidth, SystemParameters.WorkArea.Width);
        window.MinHeight = Math.Min(window.MinHeight, SystemParameters.WorkArea.Height);
        window.Width = Math.Min(window.Width, SystemParameters.WorkArea.Width);
        window.Height = Math.Min(window.Height, SystemParameters.WorkArea.Height);
    }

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
