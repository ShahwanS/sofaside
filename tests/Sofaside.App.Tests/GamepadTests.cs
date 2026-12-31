using System.Collections.Concurrent;
using System.IO;
using System.Runtime.InteropServices;
using SDL;
using Sofaside.App.Input;
using Sofaside.Infrastructure;
using static SDL.SDL3;

namespace Sofaside.App.Tests;

/// <summary>SDL can pretend that a controller was plugged in, so these go through the real reader.</summary>
public sealed unsafe class GamepadTests : IDisposable
{
    private const ushort Sony = 0x054c;
    private const ushort DualSense = 0x0ce6;
    private const ushort Microsoft = 0x045e;
    private const ushort XboxSeries = 0x0b12;
    private const ushort Nintendo = 0x057e;
    private const ushort SwitchPro = 0x2009;

    private readonly BlockingCollection<GamepadState> _states = [];
    private readonly GamepadReader _reader;

    public GamepadTests()
    {
        _reader = new GamepadReader(_states.Add, new LogFile(Path.Combine(Path.GetTempPath(), "sofaside-pads.log")));
        _reader.Start();

        // SDL counts who uses it, so this waits for the reader's own start.
        SpinWait.SpinUntil(() => SDL_WasInit(SDL_InitFlags.SDL_INIT_GAMEPAD) != 0, TimeSpan.FromSeconds(10));
    }

    public void Dispose()
    {
        _reader.Dispose();
        SpinWait.SpinUntil(() => SDL_WasInit(SDL_InitFlags.SDL_INIT_GAMEPAD) == 0, TimeSpan.FromSeconds(10));
        _states.Dispose();
    }

    [Theory]
    [InlineData(Sony, DualSense, 0, "PlayStation", "✕")]
    [InlineData(Microsoft, XboxSeries, 0, "Xbox", "A")]
    [InlineData(Nintendo, SwitchPro, 1, "Nintendo", "A")]
    public void A_controller_can_be_plugged_in_used_and_pulled_out(
        ushort vendor, ushort product, int selectButton, string kind, string label)
    {
        var id = PlugIn(vendor, product);
        var found = Next(state => state.Name is not null);
        Assert.Equal(kind, found.Kind.ToString());
        Assert.Equal(GamepadButtons.None, found.Held);
        var info = new ControllerInfo();
        Assert.True(info.Update(found));
        Assert.Equal(label, info.Buttons.Select);
        Assert.False(info.Update(found));

        var joystick = SDL_OpenJoystick(id);
        SDL_SetJoystickVirtualButton(joystick, selectButton, true);
        Assert.Equal(GamepadButtons.A, Next(state => state.Held != GamepadButtons.None).Held);
        SDL_SetJoystickVirtualButton(joystick, selectButton, false);
        Next(state => state.Held == GamepadButtons.None);
        SDL_CloseJoystick(joystick);

        SDL_DetachVirtualJoystick(id);
        Assert.Null(Next(state => state.Name is null).Name);
    }

    private GamepadState Next(Func<GamepadState, bool> isWanted)
    {
        while (_states.TryTake(out var state, TimeSpan.FromSeconds(5)))
        {
            if (isWanted(state))
            {
                return state;
            }
        }

        throw new TimeoutException("The controller didn't say anything.");
    }

    private static SDL_JoystickID PlugIn(ushort vendor, ushort product)
    {
        SDL_VirtualJoystickDesc description = default;
        description.version = (uint)Marshal.SizeOf<SDL_VirtualJoystickDesc>();
        description.type = (ushort)SDL_JoystickType.SDL_JOYSTICK_TYPE_GAMEPAD;
        description.vendor_id = vendor;
        description.product_id = product;
        description.nbuttons = 15;
        description.naxes = 6;
        var id = SDL_AttachVirtualJoystick(&description);
        Assert.True(id != 0, SDL_GetError());
        return id;
    }
}
