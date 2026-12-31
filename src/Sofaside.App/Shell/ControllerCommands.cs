using Sofaside.App.Input;

namespace Sofaside.App.Shell;

/// <summary>What the controller's buttons do, apart from moving around and pressing what has focus.</summary>
internal static class ControllerCommands
{
    /// <returns>False when the button should do what it does everywhere.</returns>
    public static bool Run(ShellViewModel shell, GamepadButtons pressed)
    {
        switch (pressed)
        {
            case GamepadButtons.B:
                shell.GoBackCommand.Execute(null);
                return true;
            case not (GamepadButtons.A or GamepadButtons.Left or GamepadButtons.Right)
                when shell.Question is not null:
                return true;
            case GamepadButtons.Menu:
                shell.ToggleCouchModeCommand.Execute(null);
                return true;
        }

        // A picture or trailer covers the page, so nothing on the page may move or be pressed.
        if (shell.Viewer is { } viewer)
        {
            var step = pressed switch
            {
                GamepadButtons.Left or GamepadButtons.LeftShoulder => viewer.PreviousCommand,
                GamepadButtons.Right or GamepadButtons.RightShoulder => viewer.NextCommand,
                _ => null,
            };
            step?.Execute(null);
            return true;
        }

        switch (pressed)
        {
            case GamepadButtons.Y:
                shell.SurpriseMeCommand.Execute(null);
                return true;
            case GamepadButtons.X when shell.IsCouchMode:
                shell.SearchLibrary();
                return true;
            case GamepadButtons.LeftShoulder:
                shell.ShowNeighbouringPage(-1);
                return true;
            case GamepadButtons.RightShoulder:
                shell.ShowNeighbouringPage(1);
                return true;
            default:
                return false;
        }
    }
}
