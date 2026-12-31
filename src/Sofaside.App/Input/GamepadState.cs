namespace Sofaside.App.Input;

/// <summary>The buttons by what they do. A is the one that says yes, wherever a controller has it.</summary>
[Flags]
internal enum GamepadButtons
{
    None = 0,
    Up = 0x0001,
    Down = 0x0002,
    Left = 0x0004,
    Right = 0x0008,
    Menu = 0x0010,
    LeftShoulder = 0x0100,
    RightShoulder = 0x0200,
    A = 0x1000,
    B = 0x2000,
    X = 0x4000,
    Y = 0x8000,
}

/// <summary>What is printed on a controller's buttons.</summary>
internal enum GamepadKind
{
    Xbox,
    PlayStation,
    Nintendo,
}

/// <summary>What the controllers are doing.</summary>
/// <param name="Name">The one that was used last, or null when none is connected.</param>
/// <param name="Kind">What is printed on it.</param>
/// <param name="Held">The buttons held down. The left stick counts as arrows.</param>
internal sealed record GamepadState(string? Name, GamepadKind Kind, GamepadButtons Held)
{
    public static readonly GamepadState None = new(null, GamepadKind.Xbox, GamepadButtons.None);
}
