// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;
using PegasiOS.Hardware.Io;

namespace PegasiOS.Hardware.Touch;

/// <summary>
/// The Goodix GT917S, the PinePhone's touch controller, over I2C. Its registers have 16-bit
/// addresses, sent high byte first; it shares the register map of Goodix's GT9 family: its
/// identification from 0x8140, then at 0x814E a status byte and from 0x814F one record of
/// 8 bytes a finger (GT917S datasheet, section 6; GT911 programming guide, section 3). The
/// controller is polled: its INT line is only driven during the reset, to choose its address.
/// </summary>
internal sealed class Gt917s
{
    /// <summary>
    /// The address the reset chooses by holding INT low: 0x5D, the one the PinePhone's device
    /// tree names. Held high, INT would choose 0x14.
    /// </summary>
    public const byte Address = 0x5D;

    private const ushort InformationRegister = 0x8140;
    private const ushort StatusRegister = 0x814E;
    private const ushort ContactsRegister = 0x814F;

    /// <summary>0x8140 to 0x814A: product ID (4 ASCII bytes), firmware version, x and y resolution (16 bits each, low byte first), vendor ID.</summary>
    private const int InformationLength = 11;
    private const int ContactLength = 8;
    private const byte BufferReady = 0x80;
    private const byte ContactCountMask = 0x0F;

    /// <summary>RESET held low: at least 100 µs, and 10 ms after the power comes up (GT917S datasheet, power-on timing).</summary>
    private const uint ResetLowMs = 20;

    /// <summary>
    /// INT held low after RESET goes high: more than 5 ms, then more than 50 ms before it is
    /// released (GT911 programming guide, section 4.2, address 0xBA/0xBB).
    /// </summary>
    private const uint AddressHoldMs = 56;

    private readonly II2cBus _bus;
    private readonly IGpioLine _interrupt;
    private readonly IGpioLine _reset;
    private readonly IDelay _delay;

    /// <summary>The status byte and the first finger's record, read in one transfer.</summary>
    private readonly byte[] _head = new byte[1 + ContactLength];

    /// <summary>The records of the other fingers.</summary>
    private readonly byte[] _rest = new byte[(TouchFrame.Capacity - 1) * ContactLength];

    /// <summary>The product ID the controller answered with, "917S" on the PinePhone; empty before <see cref="Identify"/>.</summary>
    public string ProductId { get; private set; } = string.Empty;

    /// <summary>The controller's firmware version.</summary>
    public ushort FirmwareVersion { get; private set; }

    /// <summary>The horizontal resolution the controller reports positions in.</summary>
    public int ResolutionX { get; private set; }

    /// <summary>The vertical resolution the controller reports positions in.</summary>
    public int ResolutionY { get; private set; }

    /// <summary>The controller on <paramref name="bus"/>, with its INT and RESET lines.</summary>
    public Gt917s(II2cBus bus, IGpioLine interrupt, IGpioLine reset, IDelay delay)
    {
        _bus = bus;
        _interrupt = interrupt;
        _reset = reset;
        _delay = delay;
    }

    /// <summary>
    /// Resets the controller and has it take <see cref="Address"/>: RESET low with INT low,
    /// RESET high, INT kept low 56 ms, then released for the controller to drive.
    /// </summary>
    public void Reset()
    {
        _interrupt.Drive(false);
        _reset.Drive(false);
        _delay.Sleep(ResetLowMs);
        _reset.Drive(true);
        _delay.Sleep(AddressHoldMs);
        _interrupt.Release();
    }

    /// <summary>Reads the controller's product ID, firmware version and resolution.</summary>
    public I2cResult Identify()
    {
        Span<byte> information = stackalloc byte[InformationLength];
        I2cResult result = ReadRegisters(InformationRegister, information);
        if (result != I2cResult.Done)
        {
            return result;
        }

        int idLength = information[..4].IndexOf((byte)0);
        Span<char> id = stackalloc char[4];
        for (int i = 0; i < id.Length; i++)
        {
            id[i] = (char)information[i];
        }

        ProductId = new string(id[..(idLength < 0 ? 4 : idLength)]);
        FirmwareVersion = (ushort)(information[4] | (information[5] << 8));
        ResolutionX = information[6] | (information[7] << 8);
        ResolutionY = information[8] | (information[9] << 8);
        return I2cResult.Done;
    }

    /// <summary>
    /// Takes the controller's report when it has a new one: <paramref name="frame"/> then holds
    /// its fingers, and the status byte is cleared, which lets the controller write the next.
    /// </summary>
    /// <param name="frame">Filled with the report's fingers when <paramref name="fresh"/> is true; left as it was otherwise.</param>
    /// <param name="fresh">True when a new report was read.</param>
    public I2cResult Poll(TouchFrame frame, out bool fresh)
    {
        fresh = false;
        I2cResult result = ReadRegisters(StatusRegister, _head);
        if (result != I2cResult.Done || (_head[0] & BufferReady) == 0)
        {
            return result;
        }

        int count = _head[0] & ContactCountMask;
        bool valid = count <= TouchFrame.Capacity;
        if (valid && count > 1)
        {
            result = ReadRegisters((ushort)(ContactsRegister + ContactLength), _rest.AsSpan(0, (count - 1) * ContactLength));
        }

        if (valid && result == I2cResult.Done)
        {
            frame.Reset(count);
            for (int i = 0; i < count; i++)
            {
                frame.Set(i, i == 0 ? ReadContact(_head.AsSpan(1)) : ReadContact(_rest.AsSpan((i - 1) * ContactLength)));
            }

            fresh = true;
        }

        // Cleared even after a report that made no sense, or the controller never writes another.
        I2cResult cleared = WriteRegister(StatusRegister, 0);
        return result == I2cResult.Done ? cleared : result;
    }

    /// <summary>One record: track ID, x, y and size (16 bits each, low byte first), then a reserved byte.</summary>
    private static TouchContact ReadContact(ReadOnlySpan<byte> record)
    {
        return new TouchContact(
            record[0],
            record[1] | (record[2] << 8),
            record[3] | (record[4] << 8),
            record[5] | (record[6] << 8));
    }

    private I2cResult ReadRegisters(ushort register, Span<byte> into)
    {
        Span<byte> address = [(byte)(register >> 8), (byte)register];
        return _bus.WriteRead(Address, address, into);
    }

    private I2cResult WriteRegister(ushort register, byte value)
    {
        Span<byte> data = [(byte)(register >> 8), (byte)register, value];
        return _bus.Write(Address, data);
    }
}
