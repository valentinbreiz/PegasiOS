// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using PegasiOS.Hardware.Io;

namespace PegasiOS.Hardware.A64;

/// <summary>
/// The A64's pin controller (PIO, at 0x01C20800): what each pin does, its pull resistor and
/// its level. Each port has 0x24 bytes of registers at its index times 0x24: four configure
/// registers of eight pins (four bits a pin), the data register, two drive registers and two
/// pull registers of sixteen pins (two bits a pin) (A64 user manual, section 3.21).
/// </summary>
internal sealed class A64Pins
{
    private const uint PortStride = 0x24;
    private const uint DataOffset = 0x10;
    private const uint PullOffset = 0x1C;
    private const int PinsPerConfigure = 8;
    private const int PinsPerPull = 16;
    private const int PinsPerPort = 32;

    private readonly IRegisterWindow _registers;

    /// <summary>The pin controller behind <paramref name="registers"/>.</summary>
    /// <param name="registers">The PIO's registers (0x400 bytes from 0x01C20800).</param>
    public A64Pins(IRegisterWindow registers)
    {
        _registers = registers;
    }

    /// <summary>Gives <paramref name="pin"/> of <paramref name="port"/> the function <paramref name="function"/>.</summary>
    public void SetFunction(A64Port port, int pin, A64PinFunction function)
    {
        CheckPin(pin);
        uint register = PortBase(port) + (uint)(pin / PinsPerConfigure * 4);
        int shift = pin % PinsPerConfigure * 4;
        Update(register, 0x7u << shift, (uint)function << shift);
    }

    /// <summary>Sets the pull resistor of <paramref name="pin"/> of <paramref name="port"/>.</summary>
    public void SetPull(A64Port port, int pin, A64PinPull pull)
    {
        CheckPin(pin);
        uint register = PortBase(port) + PullOffset + (uint)(pin / PinsPerPull * 4);
        int shift = pin % PinsPerPull * 2;
        Update(register, 0x3u << shift, (uint)pull << shift);
    }

    /// <summary>Sets the level an output pin drives.</summary>
    public void Write(A64Port port, int pin, bool high)
    {
        CheckPin(pin);
        uint bit = 1u << pin;
        Update(PortBase(port) + DataOffset, bit, high ? bit : 0);
    }

    /// <summary>The level of an input pin, or the one an output pin drives.</summary>
    public bool Read(A64Port port, int pin)
    {
        CheckPin(pin);
        return ((_registers.Read32(PortBase(port) + DataOffset) >> pin) & 1) != 0;
    }

    private static uint PortBase(A64Port port)
    {
        return (uint)port * PortStride;
    }

    private static void CheckPin(int pin)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(pin);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(pin, PinsPerPort);
    }

    /// <summary>
    /// Replaces the bits of <paramref name="mask"/> in a register shared by several pins. The
    /// read and the write are not one step: two drivers that change pins of one port at the
    /// same time have to take turns.
    /// </summary>
    private void Update(uint register, uint mask, uint value)
    {
        _registers.Write32(register, (_registers.Read32(register) & ~mask) | (value & mask));
    }
}
