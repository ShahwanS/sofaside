using System.Runtime.InteropServices;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using SDL;
using Sofaside.App.Shell;
using static SDL.SDL3;

namespace Sofaside.Screens;

/// <summary>Uses couch mode's settings with a made-up PlayStation controller, read the way a real one is.</summary>
internal static partial class ControllerCheck
{
    private const int Cross = 0;
    private const uint ProgramComesToFront = 0x001C;
    private static readonly TimeSpan Press = TimeSpan.FromMilliseconds(150);

    public static async Task RunAsync(ShellWindow window, ShellViewModel shell)
    {
        await Task.Delay(TimeSpan.FromSeconds(1));

        // The order Windows has: first the program hears that it is in front, and only then the window is active.
        // It is sent by hand, because Windows lets no program take the front from the one in use.
        EnumThreadWindows(GetCurrentThreadId(), (handle, _) => SendMessage(handle, ProgramComesToFront, 1, 0) >= 0, 0);
        window.Activate();
        await Task.Delay(TimeSpan.FromSeconds(2));
        Expect(SDL_WasInit(SDL_InitFlags.SDL_INIT_GAMEPAD) != 0, "look for controllers once it is in front");
        var id = PlugIn();
        await Task.Delay(TimeSpan.FromSeconds(1));
        Expect(shell.Controller.Name is not null, "find the controller");

        shell.ToggleCouchModeCommand.Execute(null);
        shell.ShowSettingsCommand.Execute(null);
        await Task.Delay(TimeSpan.FromSeconds(1));
        var buttons = Tour.FindAll<ButtonBase>(window.PageHost).Where(button => button.IsVisible).ToList();
        var jumps = new List<string>();
        foreach (var button in buttons.Where(button => button.Content is not "Use a controller"))
        {
            // Whoever uses the PC meanwhile may have clicked somewhere else.
            window.Activate();
            button.Focus();
            await PressAsync(id);
            await Task.Delay(TimeSpan.FromSeconds(1));
            if (FocusManager.GetFocusedElement(window) is var focused && focused != button)
            {
                jumps.Add($"{button.Content} to {(focused as ButtonBase)?.Content ?? "nothing"}");
            }
        }

        Expect(jumps.Count == 0, "stay on what was pressed: " + string.Join(", ", jumps));
        Console.WriteLine($"Controller: pressed {buttons.Count - 1} settings, and focus stayed on each");
    }

    private static async Task PressAsync(SDL_JoystickID id)
    {
        Hold(id, true);
        await Task.Delay(Press);
        Hold(id, false);
        await Task.Delay(Press);
    }

    private static unsafe void Hold(SDL_JoystickID id, bool isDown) =>
        SDL_SetJoystickVirtualButton(SDL_GetJoystickFromID(id), Cross, isDown);

    private static unsafe SDL_JoystickID PlugIn()
    {
        SDL_VirtualJoystickDesc description = default;
        description.version = (uint)Marshal.SizeOf<SDL_VirtualJoystickDesc>();
        description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
        description.vendor_id = 0x054c;
        description.product_id = 0x0ce6;
        description.nbuttons = 15;
        description.naxes = 6;
        return SDL_AttachVirtualJoystick(&description);
    }

    private delegate bool WindowFound(nint window, nint extra);

    [LibraryImport("kernel32.dll")]
    private static partial uint GetCurrentThreadId();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EnumThreadWindows(uint thread, WindowFound found, nint extra);

    [LibraryImport("user32.dll", EntryPoint = "SendMessageW")]
    private static partial nint SendMessage(nint window, uint message, nint first, nint second);

    private static void Expect(bool worked, string what)
    {
        if (!worked)
        {
            throw new InvalidOperationException($"Sofaside didn't {what}.");
        }
    }
}
