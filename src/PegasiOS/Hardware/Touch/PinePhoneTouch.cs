// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System.Diagnostics;
using PegasiOS.Hardware.A64;
using PegasiOS.Hardware.Io;

namespace PegasiOS.Hardware.Touch;

/// <summary>
/// The PinePhone's touch panel as a pointer for the shell: where the first finger is, scaled
/// to the screen, and whether a finger is on the panel. Its GT917S is on TWI0 (PH0 and PH1),
/// with INT on PH4 and RESET on PH11, as the phone's schematic (version 1.2b) and its device
/// tree in Linux wire it. The controller, its pull-ups and the panel are powered by GPIO0-LDO
/// of the AXP803, which is off when the phone powers on: something has to turn it on before
/// <see cref="Start"/>.
/// </summary>
internal sealed class PinePhoneTouch
{
    private const int TwiIndex = 0;
    private const int SclPin = 0;
    private const int SdaPin = 1;
    private const int InterruptPin = 4;
    private const int ResetPin = 11;

    /// <summary>The fastest the GT917S allows.</summary>
    private const uint BusHz = 400_000;

    /// <summary>The panel's size in the device tree (touchscreen-size-x and -y), for a controller that reports no resolution.</summary>
    private const int PanelWidth = 720;
    private const int PanelHeight = 1440;

    /// <summary>
    /// While a finger is on the panel the controller reports every scan, 5 to 20 ms apart
    /// (GT917S datasheet, section 7): a press with no report for longer lost its release.
    /// </summary>
    private const long StaleMs = 250;

    private readonly A64Clocks _clocks;
    private readonly A64Pins _pins;
    private readonly TouchFrame _frame = new();
    private readonly int _screenWidth;
    private readonly int _screenHeight;
    private long _lastReport;

    /// <summary>The TWI controller the panel is on.</summary>
    public A64Twi Bus { get; }

    /// <summary>The touch controller.</summary>
    public Gt917s Controller { get; }

    /// <summary>Where the first finger is or was last, in screen coordinates.</summary>
    public int X { get; private set; }

    /// <summary>Where the first finger is or was last, in screen coordinates.</summary>
    public int Y { get; private set; }

    /// <summary>True while a finger is on the panel.</summary>
    public bool IsDown { get; private set; }

    /// <summary>The panel, reached through the CCU, the pin controller and TWI0, for a screen of the given size.</summary>
    public PinePhoneTouch(IRegisterWindow ccu, IRegisterWindow pio, IRegisterWindow twi0, IDelay delay, int screenWidth, int screenHeight)
    {
        _clocks = new A64Clocks(ccu);
        _pins = new A64Pins(pio);
        _screenWidth = screenWidth;
        _screenHeight = screenHeight;
        Bus = new A64Twi(twi0);
        Controller = new Gt917s(
            Bus,
            new A64PinLine(_pins, A64Port.H, InterruptPin),
            new A64PinLine(_pins, A64Port.H, ResetPin),
            delay);
        X = screenWidth / 2;
        Y = screenHeight / 2;
    }

    /// <summary>
    /// Clocks TWI0 and gives it its pins, resets the touch controller and reads its
    /// identification. Takes some 80 ms.
    /// </summary>
    /// <returns>
    /// Done when the controller answered; <see cref="I2cResult.BusHeldLow"/>, before any
    /// transfer, when a line of the bus reads low, as both do with GPIO0-LDO off.
    /// </returns>
    public I2cResult Start()
    {
        _clocks.EnableTwi(TwiIndex);
        _pins.SetFunction(A64Port.H, SclPin, A64PinFunction.Function2);
        _pins.SetFunction(A64Port.H, SdaPin, A64PinFunction.Function2);
        Bus.Initialize(_clocks.ReadApb2Hz(), BusHz);
        if (!Bus.ReadLinesHigh())
        {
            return I2cResult.BusHeldLow;
        }

        Controller.Reset();
        return Controller.Identify();
    }

    /// <summary>
    /// Takes the controller's new report, if it has one: the first finger's position and
    /// whether a finger is on the panel. Call it once a pass of the shell.
    /// </summary>
    public I2cResult Update()
    {
        I2cResult result = Controller.Poll(_frame, out bool fresh);
        long now = Stopwatch.GetTimestamp();
        if (fresh)
        {
            _lastReport = now;
            IsDown = _frame.Count > 0;
            if (IsDown)
            {
                X = Scale(_frame[0].X, Controller.ResolutionX, PanelWidth, _screenWidth);
                Y = Scale(_frame[0].Y, Controller.ResolutionY, PanelHeight, _screenHeight);
            }
        }
        else if (IsDown && now - _lastReport > Stopwatch.Frequency * StaleMs / 1000)
        {
            IsDown = false;
        }

        return result;
    }

    private static int Scale(int value, int resolution, int fallback, int screen)
    {
        int range = resolution > 0 ? resolution : fallback;
        long scaled = (long)value * screen / range;
        return (int)(scaled < 0 ? 0 : scaled >= screen ? screen - 1 : scaled);
    }
}
