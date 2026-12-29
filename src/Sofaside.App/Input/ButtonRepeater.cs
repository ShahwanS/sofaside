namespace Sofaside.App.Input;

/// <summary>Turns held buttons into presses: one at once, then repeats for the arrows after a short wait.</summary>
internal sealed class ButtonRepeater
{
    private const GamepadButtons Arrows =
        GamepadButtons.Up | GamepadButtons.Down | GamepadButtons.Left | GamepadButtons.Right;

    private static readonly TimeSpan BeforeRepeating = TimeSpan.FromMilliseconds(400);
    private static readonly TimeSpan BetweenRepeats = TimeSpan.FromMilliseconds(110);

    private GamepadButtons _held;
    private TimeSpan _nextRepeat;

    /// <summary>Buttons already down when Sofaside comes to the front don't count until they are let go.</summary>
    public void IgnoreHeld(GamepadButtons held) => (_held, _nextRepeat) = (held, TimeSpan.MaxValue);

    public GamepadButtons Next(GamepadButtons held, TimeSpan now)
    {
        var pressed = held & ~_held;
        _held = held;
        if (pressed != GamepadButtons.None)
        {
            _nextRepeat = now + BeforeRepeating;
            return pressed;
        }

        if ((held & Arrows) == GamepadButtons.None || now < _nextRepeat)
        {
            return GamepadButtons.None;
        }

        _nextRepeat = now + BetweenRepeats;
        return held & Arrows;
    }
}
