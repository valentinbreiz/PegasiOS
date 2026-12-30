// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.Io;

/// <summary>
/// A block of 32-bit device registers, reached by their offset from the block's base: what a
/// driver of the phone's chips reads and writes. In the kernel it is a window the driver kit
/// mapped; on the machine that builds, a test reaches an emulated chip through it.
/// </summary>
internal interface IRegisterWindow
{
    /// <summary>Reads the register at <paramref name="offset"/>.</summary>
    /// <param name="offset">Byte offset from the block's base, a multiple of 4.</param>
    uint Read32(uint offset);

    /// <summary>Writes the register at <paramref name="offset"/>.</summary>
    /// <param name="offset">Byte offset from the block's base, a multiple of 4.</param>
    /// <param name="value">The value written.</param>
    void Write32(uint offset, uint value);
}
