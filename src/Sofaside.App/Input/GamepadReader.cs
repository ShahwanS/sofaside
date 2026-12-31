using SDL;
using Sofaside.Infrastructure;
using static SDL.SDL3;

namespace Sofaside.App.Input;

/// <summary>
/// Reads every connected controller through SDL, which knows Xbox, PlayStation, Nintendo and hundreds of others,
/// over USB and Bluetooth. It runs on its own thread, and only while started: afterwards the controllers are free for
/// games.
/// </summary>
/// <param name="report">Called on the reader's own thread each time something changed.</param>
/// <param name="log">Takes the reason when SDL can't start.</param>
internal sealed unsafe class GamepadReader(Action<GamepadState> report, LogFile log) : IDisposable
{
    private const int StickThreshold = 18000;
    private static readonly TimeSpan WhileConnected = TimeSpan.FromMilliseconds(12);
    private static readonly TimeSpan WhileMissing = TimeSpan.FromMilliseconds(500);

    /// <summary>SDL is one per program, so a new reader waits until the one before has stopped.</summary>
    private static readonly Lock OnlyOne = new();

    private readonly ManualResetEventSlim _stop = new();
    private readonly Dictionary<SDL_JoystickID, Pad> _pads = [];
    private GamepadState _last = GamepadState.None;

    public void Start() => new Thread(Run) { IsBackground = true, Name = "Controllers" }.Start();

    /// <summary>Doesn't wait for the thread, so the window never has to.</summary>
    public void Dispose() => _stop.Set();

    private void Run()
    {
        lock (OnlyOne)
        {
            // Sofaside has no SDL window, and SDL would otherwise wait for one to be in front. The other keeps SDL
            // from switching PlayStation controllers to a mode that some games don't understand.
            SDL_SetHint(SDL_HINT_JOYSTICK_ALLOW_BACKGROUND_EVENTS, "1"u8);
            SDL_SetHint(SDL_HINT_JOYSTICK_ENHANCED_REPORTS, "0"u8);
            if (_stop.IsSet)
            {
                return;
            }

            if (!SDL_Init(SDL_InitFlags.SDL_INIT_GAMEPAD))
            {
                log.Write("Couldn't look for controllers: " + SDL_GetError());
                return;
            }

            while (!_stop.Wait(_pads.Count > 0 ? WhileConnected : WhileMissing))
            {
                Look();
            }

            foreach (var pad in _pads.Values)
            {
                SDL_CloseGamepad(pad.Handle);
            }

            SDL_Quit();
        }
    }

    private void Look()
    {
        SDL_UpdateGamepads();
        SDL_FlushEvents((uint)SDL_EventType.SDL_EVENT_FIRST, (uint)SDL_EventType.SDL_EVENT_LAST);
        FindPads();
        var held = GamepadButtons.None;
        var last = _pads.Values.FirstOrDefault(pad => pad.Name == _last.Name) ?? _pads.Values.FirstOrDefault();
        foreach (var pad in _pads.Values)
        {
            var now = pad.Read();
            held |= now;
            last = now == GamepadButtons.None ? last : pad;
        }

        var state = last is null ? GamepadState.None : new GamepadState(last.Name, last.Kind, held);
        if (state != _last)
        {
            _last = state;
            report(state);
        }
    }

    private void FindPads()
    {
        using var connected = SDL_GetGamepads();
        var ids = new HashSet<SDL_JoystickID>();
        for (var index = 0; index < connected?.Count; index++)
        {
            var id = connected[index];
            ids.Add(id);
            if (!_pads.ContainsKey(id) && SDL_OpenGamepad(id) is var handle && handle != null)
            {
                _pads[id] = new Pad(handle);
            }
        }

        foreach (var (id, pad) in _pads.Where(pad => !ids.Contains(pad.Key)).ToList())
        {
            SDL_CloseGamepad(pad.Handle);
            _pads.Remove(id);
        }
    }

    private sealed class Pad
    {
        private static readonly (SDL_GamepadButton Button, GamepadButtons Meaning)[] Everywhere =
        [
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_UP, GamepadButtons.Up),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_DOWN, GamepadButtons.Down),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_LEFT, GamepadButtons.Left),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_DPAD_RIGHT, GamepadButtons.Right),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_START, GamepadButtons.Menu),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_LEFT_SHOULDER, GamepadButtons.LeftShoulder),
            (SDL_GamepadButton.SDL_GAMEPAD_BUTTON_RIGHT_SHOULDER, GamepadButtons.RightShoulder),
        ];

        /// <summary>Down when the controller was found. They don't count until they are let go.</summary>
        private GamepadButtons? _ignored;

        public Pad(SDL_Gamepad* handle)
        {
            Handle = handle;
            Name = SDL_GetGamepadName(handle) ?? "Controller";
            Kind = SDL_GetGamepadType(handle) switch
            {
                SDL_GamepadType.SDL_GAMEPAD_TYPE_PS3 or SDL_GamepadType.SDL_GAMEPAD_TYPE_PS4
                    or SDL_GamepadType.SDL_GAMEPAD_TYPE_PS5 => GamepadKind.PlayStation,
                SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_PRO
                    or SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_LEFT
                    or SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_RIGHT
                    or SDL_GamepadType.SDL_GAMEPAD_TYPE_NINTENDO_SWITCH_JOYCON_PAIR
                    or SDL_GamepadType.SDL_GAMEPAD_TYPE_GAMECUBE => GamepadKind.Nintendo,
                _ => GamepadKind.Xbox,
            };
        }

        public SDL_Gamepad* Handle { get; }

        public string Name { get; }

        public GamepadKind Kind { get; }

        public GamepadButtons Read()
        {
            var held = Face() | Stick();
            foreach (var (button, meaning) in Everywhere)
            {
                held |= Read(button, meaning);
            }

            _ignored = _ignored is { } ignored ? ignored & held : held;
            return held & ~_ignored.Value;
        }

        /// <summary>Nintendo prints A where the others have B, and X where they have Y.</summary>
        private GamepadButtons Face()
        {
            var isSwapped = Kind == GamepadKind.Nintendo;
            return Read(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_SOUTH, isSwapped ? GamepadButtons.B : GamepadButtons.A)
                | Read(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_EAST, isSwapped ? GamepadButtons.A : GamepadButtons.B)
                | Read(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_WEST, isSwapped ? GamepadButtons.Y : GamepadButtons.X)
                | Read(SDL_GamepadButton.SDL_GAMEPAD_BUTTON_NORTH, isSwapped ? GamepadButtons.X : GamepadButtons.Y);
        }

        private GamepadButtons Read(SDL_GamepadButton button, GamepadButtons meaning) =>
            SDL_GetGamepadButton(Handle, button) ? meaning : GamepadButtons.None;

        private GamepadButtons Stick()
        {
            int x = SDL_GetGamepadAxis(Handle, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTX);
            int y = SDL_GetGamepadAxis(Handle, SDL_GamepadAxis.SDL_GAMEPAD_AXIS_LEFTY);
            return (x, y) switch
            {
                _ when Math.Max(Math.Abs(x), Math.Abs(y)) < StickThreshold => GamepadButtons.None,
                _ when Math.Abs(x) > Math.Abs(y) => x > 0 ? GamepadButtons.Right : GamepadButtons.Left,
                _ => y > 0 ? GamepadButtons.Down : GamepadButtons.Up,
            };
        }
    }
}
