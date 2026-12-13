// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

using System;

namespace PegasiOS.Hardware.Io;

/// <summary>An I2C master: the transfers a driver of a chip on the bus needs, each ended with a stop condition.</summary>
internal interface II2cBus
{
    /// <summary>Sends <paramref name="data"/> to the device at <paramref name="address"/>.</summary>
    /// <param name="address">The device's 7-bit address.</param>
    /// <param name="data">The bytes sent after the address; empty only probes the address.</param>
    I2cResult Write(byte address, ReadOnlySpan<byte> data);

    /// <summary>
    /// Sends <paramref name="write"/>, then reads <paramref name="read"/> after a repeated start:
    /// a register read, where <paramref name="write"/> is the register's address.
    /// </summary>
    /// <param name="address">The device's 7-bit address.</param>
    /// <param name="write">The bytes sent first.</param>
    /// <param name="read">Filled with the bytes read; the last one is not acknowledged.</param>
    I2cResult WriteRead(byte address, ReadOnlySpan<byte> write, Span<byte> read);
}
