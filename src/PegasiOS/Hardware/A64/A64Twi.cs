// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using System.Diagnostics;
using PegasiOS.Hardware.Io;

namespace PegasiOS.Hardware.A64;

/// <summary>
/// An I2C master on one of the A64's TWI controllers, polled: each step of a transfer writes
/// the control register, waits for the controller to raise its interrupt flag and checks the
/// state it entered, as the A64 user manual describes the controller (section 7.1). Its
/// interrupt line is not used. The flag is cleared by writing 1 to it, as on every Allwinner
/// SoC since the A31.
/// </summary>
internal sealed class A64Twi : II2cBus
{
    private const uint DataRegister = 0x08;
    private const uint ControlRegister = 0x0C;
    private const uint StatusRegister = 0x10;
    private const uint ClockRegister = 0x14;
    private const uint SoftResetRegister = 0x18;
    private const uint LineControlRegister = 0x20;

    private const uint BusEnable = 1u << 6;
    private const uint MasterStart = 1u << 5;
    private const uint MasterStop = 1u << 4;
    private const uint InterruptFlag = 1u << 3;
    private const uint AssertAck = 1u << 2;
    private const uint SoftReset = 1u;
    private const uint SclHigh = 1u << 5;
    private const uint SdaHigh = 1u << 4;

    private const byte StartSent = 0x08;
    private const byte RepeatedStartSent = 0x10;
    private const byte AddressWriteAck = 0x18;
    private const byte AddressWriteNack = 0x20;
    private const byte DataSentAck = 0x28;
    private const byte DataSentNack = 0x30;
    private const byte ArbitrationLostStatus = 0x38;
    private const byte AddressReadAck = 0x40;
    private const byte AddressReadNack = 0x48;
    private const byte DataReceivedAck = 0x50;
    private const byte DataReceivedNack = 0x58;
    private const byte Idle = 0xF8;

    /// <summary>The longest one step may take: a byte lasts 25 µs at 400 kHz, and a device may stretch the clock.</summary>
    private const long StepTimeoutMs = 10;

    /// <summary>The longest the controller's soft reset may take.</summary>
    private const long ResetTimeoutMs = 2;

    private readonly IRegisterWindow _registers;
    private uint _clockSetting;

    /// <summary>The SCL frequency the controller was set to, in Hz; 0 before <see cref="Initialize"/>.</summary>
    public uint BusHz { get; private set; }

    /// <summary>The status code the controller gave at the last step of a transfer, 0xF8 before any: what a failure is logged with.</summary>
    public byte LastStatus { get; private set; } = Idle;

    /// <summary>A master on the controller behind <paramref name="registers"/>, usable once <see cref="Initialize"/> has run.</summary>
    /// <param name="registers">The controller's registers (0x400 bytes from TWI0 at 0x01C2AC00 on the A64).</param>
    public A64Twi(IRegisterWindow registers)
    {
        _registers = registers;
    }

    /// <summary>True when SCL and SDA both read high: a bus at rest, with its pull-ups powered.</summary>
    public bool ReadLinesHigh()
    {
        return (_registers.Read32(LineControlRegister) & (SclHigh | SdaHigh)) == (SclHigh | SdaHigh);
    }

    /// <summary>
    /// Resets the controller, sets its clock to the fastest SCL frequency not above
    /// <paramref name="busHz"/> and enables it as a master.
    /// </summary>
    /// <param name="inputHz">The controller's input clock, APB2 on the A64.</param>
    /// <param name="busHz">The SCL frequency the devices on the bus allow.</param>
    public void Initialize(uint inputHz, uint busHz)
    {
        _clockSetting = ChooseClock(inputHz, busHz, out uint actualHz);
        BusHz = actualHz;
        Reset();
    }

    /// <inheritdoc/>
    public I2cResult Write(byte address, ReadOnlySpan<byte> data)
    {
        I2cResult result = Send(address, data);
        Stop(result);
        return result;
    }

    /// <inheritdoc/>
    public I2cResult WriteRead(byte address, ReadOnlySpan<byte> write, Span<byte> read)
    {
        I2cResult result = Send(address, write);
        if (result == I2cResult.Done && read.Length > 0)
        {
            result = Receive(address, read);
        }

        Stop(result);
        return result;
    }

    /// <summary>
    /// The clock register's value for the fastest SCL not above <paramref name="busHz"/>: SCL is
    /// the input divided by 2^N, by M + 1 and by 10, N from 0 to 7 in bits 2:0 and M from 0 to
    /// 15 in bits 6:3.
    /// </summary>
    internal static uint ChooseClock(uint inputHz, uint busHz, out uint actualHz)
    {
        uint best = 0;
        actualHz = 0;
        for (int n = 0; n < 8; n++)
        {
            for (uint m = 0; m < 16; m++)
            {
                uint hz = (uint)(inputHz / ((1UL << n) * (m + 1) * 10));
                if (hz <= busHz && hz > actualHz)
                {
                    actualHz = hz;
                    best = (m << 3) | (uint)n;
                }
            }
        }

        return best;
    }

    private void Reset()
    {
        _registers.Write32(SoftResetRegister, SoftReset);
        long deadline = Deadline(ResetTimeoutMs);
        for (long now = Stopwatch.GetTimestamp(); now < deadline; now = Stopwatch.GetTimestamp())
        {
            if ((_registers.Read32(SoftResetRegister) & SoftReset) == 0)
            {
                break;
            }
        }

        // The A64 clears the bit itself once the reset is done. QEMU's model of the controller
        // resets when 0 is written to it, which does nothing more on the chip.
        _registers.Write32(SoftResetRegister, 0);
        _registers.Write32(ClockRegister, _clockSetting);
        _registers.Write32(ControlRegister, BusEnable);
    }

    /// <summary>A start, the address with the write bit, then <paramref name="data"/>.</summary>
    private I2cResult Send(byte address, ReadOnlySpan<byte> data)
    {
        I2cResult result = Start(StartSent);
        if (result == I2cResult.Done)
        {
            result = SendByte((byte)(address << 1), AddressWriteAck, AddressWriteNack, I2cResult.AddressNotAcknowledged);
        }

        for (int i = 0; i < data.Length && result == I2cResult.Done; i++)
        {
            result = SendByte(data[i], DataSentAck, DataSentNack, I2cResult.DataNotAcknowledged);
        }

        return result;
    }

    /// <summary>A repeated start, the address with the read bit, then one step a byte, the last one not acknowledged.</summary>
    private I2cResult Receive(byte address, Span<byte> read)
    {
        I2cResult result = Start(RepeatedStartSent);
        if (result == I2cResult.Done)
        {
            result = SendByte((byte)((address << 1) | 1), AddressReadAck, AddressReadNack, I2cResult.AddressNotAcknowledged);
        }

        for (int i = 0; i < read.Length && result == I2cResult.Done; i++)
        {
            bool last = i == read.Length - 1;
            result = Step(last ? 0 : AssertAck);
            if (result != I2cResult.Done)
            {
                break;
            }

            if (LastStatus != (last ? DataReceivedNack : DataReceivedAck))
            {
                result = Unexpected();
                break;
            }

            read[i] = (byte)_registers.Read32(DataRegister);
        }

        return result;
    }

    private I2cResult Start(byte expected)
    {
        I2cResult result = Step(MasterStart);
        if (result == I2cResult.Done && LastStatus != expected)
        {
            result = Unexpected();
        }

        return result;
    }

    /// <summary>Loads <paramref name="value"/>, lets the controller send it and reads the acknowledge out of the state it entered.</summary>
    private I2cResult SendByte(byte value, byte acknowledged, byte refused, I2cResult refusal)
    {
        _registers.Write32(DataRegister, value);
        I2cResult result = Step(0);
        if (result != I2cResult.Done || LastStatus == acknowledged)
        {
            return result;
        }

        // QEMU's model reports a read address nobody acknowledged as 0x20, the code of a
        // refused write address; the A64 reports 0x48.
        if (LastStatus == refused || (refused == AddressReadNack && LastStatus == AddressWriteNack))
        {
            return refusal;
        }

        return Unexpected();
    }

    /// <summary>
    /// Clears the interrupt flag with <paramref name="command"/>, which lets the controller run
    /// its next step, then waits until it raises the flag again and records the state it entered.
    /// </summary>
    private I2cResult Step(uint command)
    {
        _registers.Write32(ControlRegister, BusEnable | InterruptFlag | command);
        long deadline = Deadline(StepTimeoutMs);
        for (long now = Stopwatch.GetTimestamp(); now < deadline; now = Stopwatch.GetTimestamp())
        {
            if ((_registers.Read32(ControlRegister) & InterruptFlag) != 0)
            {
                LastStatus = (byte)_registers.Read32(StatusRegister);
                return I2cResult.Done;
            }
        }

        LastStatus = (byte)_registers.Read32(StatusRegister);
        return I2cResult.Timeout;
    }

    private I2cResult Unexpected()
    {
        return LastStatus == ArbitrationLostStatus ? I2cResult.ArbitrationLost : I2cResult.UnexpectedStatus;
    }

    /// <summary>
    /// Sends the stop condition, which also ends a transfer a device refused. A controller that
    /// does not go back to idle, or a transfer that ended in a state nothing expects, resets
    /// the controller, so the next transfer starts from idle.
    /// </summary>
    private void Stop(I2cResult result)
    {
        _registers.Write32(ControlRegister, BusEnable | InterruptFlag | MasterStop);
        bool stopped = false;
        long deadline = Deadline(StepTimeoutMs);
        for (long now = Stopwatch.GetTimestamp(); now < deadline; now = Stopwatch.GetTimestamp())
        {
            if ((_registers.Read32(ControlRegister) & MasterStop) == 0)
            {
                stopped = true;
                break;
            }
        }

        if (!stopped || result is I2cResult.Timeout or I2cResult.UnexpectedStatus or I2cResult.ArbitrationLost)
        {
            Reset();
        }
    }

    private static long Deadline(long milliseconds)
    {
        return Stopwatch.GetTimestamp() + (Stopwatch.Frequency * milliseconds / 1000);
    }
}
