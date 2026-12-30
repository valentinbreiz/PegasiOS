// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using PegasiOS.Hardware.Io;

namespace PegasiOS.Hardware.A64;

/// <summary>
/// The parts of the A64's clock control unit (CCU, at 0x01C20000) the phone's drivers set:
/// the gate and the reset of a TWI controller, and the frequency of APB2, the clock the TWI
/// and UART controllers count from (A64 user manual, section 3.3).
/// </summary>
internal sealed class A64Clocks
{
    private const uint PllPeriph0Control = 0x028;
    private const uint Apb2Config = 0x058;
    private const uint BusClockGating3 = 0x06C;
    private const uint BusSoftReset4 = 0x2D8;

    private const uint OscillatorHz = 24_000_000;
    private const uint LowOscillatorHz = 32_768;
    private const int TwiCount = 3;

    private readonly IRegisterWindow _registers;

    /// <summary>The clock control unit behind <paramref name="registers"/>.</summary>
    /// <param name="registers">The CCU's registers (0x400 bytes from 0x01C20000).</param>
    public A64Clocks(IRegisterWindow registers)
    {
        _registers = registers;
    }

    /// <summary>Passes the bus clock to TWI controller <paramref name="index"/>, then takes it out of reset.</summary>
    /// <param name="index">0 to 2 for TWI0 to TWI2.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="index"/> names no TWI controller.</exception>
    public void EnableTwi(int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, TwiCount);

        // TWIn_GATING and TWIn_RST are bit n of the two registers.
        uint bit = 1u << index;
        _registers.Write32(BusClockGating3, _registers.Read32(BusClockGating3) | bit);
        _registers.Write32(BusSoftReset4, _registers.Read32(BusSoftReset4) | bit);
    }

    /// <summary>
    /// The frequency of APB2 as the CCU is set: its source (the 32 kHz oscillator, the 24 MHz
    /// one or PLL_PERIPH0 doubled) divided by 2^N and by M + 1.
    /// </summary>
    public uint ReadApb2Hz()
    {
        uint config = _registers.Read32(Apb2Config);
        ulong sourceHz = ((config >> 24) & 0x3) switch
        {
            0 => LowOscillatorHz,
            1 => OscillatorHz,
            _ => ReadPllPeriph0DoubleHz()
        };

        ulong divider = (1UL << (int)((config >> 16) & 0x3)) * ((config & 0x1F) + 1);
        return (uint)(sourceHz / divider);
    }

    /// <summary>PLL_PERIPH0(2X), 24 MHz times N times K, which the manual asks to keep at 1.2 GHz.</summary>
    private ulong ReadPllPeriph0DoubleHz()
    {
        uint control = _registers.Read32(PllPeriph0Control);
        ulong n = ((control >> 8) & 0x1F) + 1;
        ulong k = ((control >> 4) & 0x3) + 1;
        return OscillatorHz * n * k;
    }
}
