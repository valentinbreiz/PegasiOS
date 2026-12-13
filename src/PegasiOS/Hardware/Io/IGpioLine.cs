// This code is licensed under the BSD 3-Clause license (see LICENSE for details)

namespace PegasiOS.Hardware.Io;

/// <summary>One pin of the SoC used as a plain line: driven high or low, or left to the chip on the other end and read.</summary>
internal interface IGpioLine
{
    /// <summary>Drives the line at <paramref name="high"/>.</summary>
    /// <param name="high">True for the high level, false for the low one.</param>
    void Drive(bool high);

    /// <summary>Stops driving the line: an input with no pull, floating unless the other end drives it.</summary>
    void Release();

    /// <summary>The level on the line: true when high.</summary>
    bool Read();
}
