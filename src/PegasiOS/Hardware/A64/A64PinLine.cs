// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using PegasiOS.Hardware.Io;

namespace PegasiOS.Hardware.A64;

/// <summary>One pin of the A64 used as a plain line.</summary>
internal sealed class A64PinLine : IGpioLine
{
    private readonly A64Pins _pins;
    private readonly A64Port _port;
    private readonly int _pin;

    /// <summary>Pin <paramref name="pin"/> of <paramref name="port"/>, as <paramref name="pins"/> sets it.</summary>
    public A64PinLine(A64Pins pins, A64Port port, int pin)
    {
        _pins = pins;
        _port = port;
        _pin = pin;
    }

    /// <inheritdoc/>
    public void Drive(bool high)
    {
        // The level first: a pin that becomes an output drives the level it is given at once.
        _pins.Write(_port, _pin, high);
        _pins.SetFunction(_port, _pin, A64PinFunction.Output);
    }

    /// <inheritdoc/>
    public void Release()
    {
        _pins.SetPull(_port, _pin, A64PinPull.None);
        _pins.SetFunction(_port, _pin, A64PinFunction.Input);
    }

    /// <inheritdoc/>
    public bool Read()
    {
        return _pins.Read(_port, _pin);
    }
}
