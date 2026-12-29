using System.Runtime.InteropServices;

namespace Sofaside.App.Input;

[Flags]
internal enum GamepadButtons
{
    None = 0,
    Up = 0x0001,
    Down = 0x0002,
    Left = 0x0004,
    Right = 0x0008,
    Menu = 0x0010,
    View = 0x0020,
    LeftShoulder = 0x0100,
    RightShoulder = 0x0200,
    A = 0x1000,
    B = 0x2000,
    X = 0x4000,
    Y = 0x8000,
}

/// <summary>Reads the first connected controller through XInput, which is part of Windows.</summary>
internal static partial class Gamepad
{
    private const int MostControllers = 4;
    private const short StickThreshold = 18000;

    /// <summary>The buttons held down now; the left stick counts as arrows. Null without a controller.</summary>
    public static GamepadButtons? Read()
    {
        for (var index = 0; index < MostControllers; index++)
        {
            if (XInputGetState(index, out var state) == 0)
            {
                return (GamepadButtons)state.Buttons | StickDirection(state.LeftX, state.LeftY);
            }
        }

        return null;
    }

    private static GamepadButtons StickDirection(short x, short y) => (x, y) switch
    {
        ( > StickThreshold, _) => GamepadButtons.Right,
        ( < -StickThreshold, _) => GamepadButtons.Left,
        (_, > StickThreshold) => GamepadButtons.Up,
        (_, < -StickThreshold) => GamepadButtons.Down,
        _ => GamepadButtons.None,
    };

    [LibraryImport("xinput1_4")]
    private static partial int XInputGetState(int index, out State state);

    [StructLayout(LayoutKind.Sequential)]
    private struct State
    {
        public uint Packet;
        public ushort Buttons;
        public byte LeftTrigger;
        public byte RightTrigger;
        public short LeftX;
        public short LeftY;
        public short RightX;
        public short RightY;
    }
}
